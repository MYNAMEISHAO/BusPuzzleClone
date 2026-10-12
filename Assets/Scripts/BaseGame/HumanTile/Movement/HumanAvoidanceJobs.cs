using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanAvoidanceJobs : MonoBehaviour
    {
        internal struct Request
        {
            public HumanOrcaMath.Agent Agent;
            public float2 Preferred;
            public float Horizon, DeltaTime, MaxSpeed, MinSpeed;
            public float LateralSpacing, LateralStrength;
            public float MergeScale;
            public bool MergeYielding;
            public bool AllowQueue;
            public bool NarrowPassage;
            public bool LaneMotion;
            public float OverlapRecoveryTime, MaxOverlapRecoverySpeed;
            public int Start, Count;
            public FixedList4096Bytes<HumanOrcaMath.Line> Walls;
        }

        private struct Pending
        {
            public HumanLocalMovement Movement;
            public HumanMovementContext Context;
            public int Version;
            public Vector3 Preferred;
            public float DeltaTime;
        }

        private struct MergeLease
        {
            public int Leader;
            public float Until;
        }

        private static HumanAvoidanceJobs instance;

        private readonly List<Pending> pending = new List<Pending>(128);

        private readonly List<HumanNeighbourGrid.Neighbour> neighbours =
            new List<HumanNeighbourGrid.Neighbour>(64);

        private readonly Dictionary<int, int> snapshotIndices =
            new Dictionary<int, int>(128);

        private readonly Dictionary<ulong, MergeLease> mergeLeases =
            new Dictionary<ulong, MergeLease>(128);

        private readonly List<ulong> expiredLeases = new List<ulong>(128);

        private readonly List<HumanOrcaMath.Agent> trafficSnapshot =
            new List<HumanOrcaMath.Agent>(128);

        private readonly List<HumanCongestionRoute.Reservation> routeReservations =
            new List<HumanCongestionRoute.Reservation>(128);

        private int routeCursor;
        private int routeBudgetFrame = -1;
        private int routeBudget;

        private NativeArray<Request> requests;
        private NativeArray<HumanOrcaMath.Agent> points;
        private NativeArray<float2> results;

        // Cùng chỉ số với points: mỗi quan hệ hàng xóm có một trọng số.
        private NativeArray<float> pairWeights;

        private static readonly ProfilerMarker Marker =
            new ProfilerMarker("Human.ORCA.Batch");

        private static readonly ProfilerMarker RouteMarker =
            new ProfilerMarker("Human.Path.CongestionRoutes");

        private static readonly ProfilerMarker PairMarker =
            new ProfilerMarker("Human.ORCA.GridPairWeights");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        public static void EnsureCreated()
        {
            if (instance == null)
            {
                instance = new GameObject("Human ORCA Jobs")
                    .AddComponent<HumanAvoidanceJobs>();
            }
        }

        internal static void Enqueue(
            HumanLocalMovement movement,
            int version,
            HumanMovementContext context,
            Vector3 preferred,
            float dt)
        {
            EnsureCreated();

            instance.pending.Add(new Pending
            {
                Movement = movement,
                Version = version,
                Context = context,
                Preferred = preferred,
                DeltaTime = dt
            });
        }

        internal static void ProcessPending()
        {
            if (instance != null && instance.isActiveAndEnabled)
                instance.Process();
        }

        private static float2 Flat(Vector3 p) => new float2(p.x, p.z);

        private static void Ensure<T>(ref NativeArray<T> array, int count)
            where T : struct
        {
            if (array.IsCreated && array.Length >= count)
                return;

            if (array.IsCreated)
                array.Dispose();

            array = new NativeArray<T>(
                Mathf.NextPowerOfTwo(Mathf.Max(16, count)),
                Allocator.Persistent);
        }

        private void Process()
        {
            if (pending.Count == 0)
                return;

            using var marker = Marker.Auto();
            JobHandle handle = default;

            try
            {
                Ensure(ref requests, pending.Count);
                Ensure(ref results, pending.Count);
                Ensure(ref points, pending.Count * 32);
                Ensure(ref pairWeights, pending.Count * 32);

                // Sensor hiện vẫn dùng Physics cho bước an toàn với Wall.
                Physics.SyncTransforms();

                snapshotIndices.Clear();

                // 1. Chốt vị trí, vận tốc và ràng buộc Wall.
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i];
                    var c = item.Context;
                    var walls = c.Sensor.CollectWallConstraints(item.DeltaTime);

                    for (int j = 0; j < walls.Length; j++)
                    {
                        if (HumanOrcaMath.Det(
                                walls[j].Direction,
                                walls[j].Point - Flat(item.Preferred)) <= .0001f)
                        {
                            continue;
                        }

                        c.PathGuide.ReportBlockedStep();
                        break;
                    }

                    requests[i] = new Request
                    {
                        Agent = new HumanOrcaMath.Agent
                        {
                            Position = Flat(c.Transform.position),
                            Velocity = Flat(c.Motor.Velocity),
                            Radius = c.Sensor.AgentRadius,
                            Id = c.HumanId,
                            SnapshotIndex = i
                        },
                        Preferred = Flat(item.Preferred),
                        Horizon = Mathf.Max(.05f, c.Steering.timeHorizon),
                        LateralSpacing = c.Steering.lateralSpacing,
                        NarrowPassage = c.PathGuide.IsNarrowPassage(item.Preferred),
                        MergeScale = 1f,
                        LateralStrength =
                            c.Steering.lateralSpreadStrength * BoardingSpreadFade(c),
                        DeltaTime = item.DeltaTime,
                        MaxSpeed = Mathf.Max(.1f, c.Motor.maxSpeed),
                        Start = i * 32,
                        MinSpeed = Mathf.Min(
                            Mathf.Clamp(c.Motor.minSpeed, 0, c.Motor.maxSpeed),
                            item.Preferred.magnitude),
                        OverlapRecoveryTime =
                            Mathf.Max(.01f, c.Steering.overlapRecoveryTime),
                        MaxOverlapRecoverySpeed = c.Steering.maxOverlapRecoverySpeed,
                        Walls = walls
                    };

                    snapshotIndices[c.HumanId] = i;
                }

                HumanNeighbourGrid.InvalidateSnapshot();

                // 2. Chọn hàng xóm từ cùng snapshot.
                for (int i = 0; i < pending.Count; i++)
                {
                    var c = pending[i].Context;
                    var request = requests[i];
                    int mask = c.Sensor.humanMask.value;

                    HumanNeighbourGrid.Collect(
                        c.Transform.position,
                        c.Sensor.NeighbourDistance,
                        mask == 0 ? ~0 : mask,
                        neighbours);

                    int start = request.Start;
                    int count = 0;
                    int limit = Mathf.Clamp(c.Steering.maxNeighbours, 1, 32);

                    foreach (var other in neighbours)
                    {
                        if (other.Id == c.HumanId ||
                            !snapshotIndices.TryGetValue(other.Id, out int otherIndex))
                        {
                            continue;
                        }

                        var agent = requests[otherIndex].Agent;
                        float distance =
                            math.distancesq(agent.Position, request.Agent.Position);

                        int at = count;

                        while (at > 0)
                        {
                            var previous = points[start + at - 1];
                            float previousDistance =
                                math.distancesq(previous.Position, request.Agent.Position);

                            if (previousDistance < distance ||
                                (previousDistance == distance && previous.Id < agent.Id))
                            {
                                break;
                            }

                            at--;
                        }

                        if (at >= limit)
                            continue;

                        for (int j = Mathf.Min(count, limit - 1); j > at; j--)
                            points[start + j] = points[start + j - 1];

                        points[start + at] = agent;
                        count = Mathf.Min(count + 1, limit);
                    }

                    request.Count = count;
                    requests[i] = request;
                }

                PrepareRoutes();
                PrepareMerges();
                PrepareLaneModes();

                // 3. Chia trách nhiệm theo ô dự kiến trước khi chạy ORCA.
                PrepareGridPairWeights();

                handle = new OrcaJob
                {
                    Requests = requests,
                    Neighbours = points,
                    PairWeights = pairWeights,
                    Results = results
                }.Schedule(pending.Count, 16);

                handle.Complete();

                // 4. Motor kiểm tra bước tiến cuối rồi mới gửi sang Motion.
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i];
                    var request = requests[i];

                    Vector3 velocity = new Vector3(
                        results[i].x,
                        0f,
                        results[i].y);

                    if (HumanMovementDebug.IsEnabled(item.Context))
                    {
                        float inputSpeed = item.Preferred.magnitude;
                        float routeSpeed = math.length(request.Preferred);
                        float outputSpeed = velocity.magnitude;

                        string reason;

                        if (inputSpeed <= .000001f)
                        {
                            reason = "ĐẦU VÀO ĐÃ BẰNG 0: kiểm tra desired, PreferredSpeed hoặc giới hạn khoảng cách.";
                        }
                        else if (routeSpeed <= .000001f)
                        {
                            reason = "SAU CHỌN ĐƯỜNG BẰNG 0: PrepareRoutes/ResolveCongestion đã đổi preferred.";
                        }
                        else if (outputSpeed <= .000001f)
                        {
                            reason = request.LaneMotion
                                ? "LANE MOTION trả tốc độ 0."
                                : "ORCA trả tốc độ 0; cần xem ràng buộc Wall và hàng xóm.";
                        }
                        else
                        {
                            reason = "ORCA có vận tốc; nếu đứng yên hãy xem SENSOR và COMMIT.";
                        }

                        Debug.Log(
                            $"[{item.Context.Human.name}] ORCA | " +
                            $"Frame={Time.frameCount}, FixedTime={Time.fixedTime:F4}, " +
                            $"InputSpeed={inputSpeed:F6}, " +
                            $"AfterRouteSpeed={routeSpeed:F6}, " +
                            $"OutputSpeed={outputSpeed:F6}, " +
                            $"Velocity={velocity.ToString("F6")}, " +
                            $"Walls={request.Walls.Length}, Neighbours={request.Count}, " +
                            $"LaneMotion={request.LaneMotion}, " +
                            $"AllowQueue={request.AllowQueue}, " +
                            $"MergeYielding={request.MergeYielding}, " +
                            $"MergeScale={request.MergeScale:F4} | {reason}",
                            item.Context.Human);
                    }

                    if (item.Movement != null)
                        item.Movement.ApplyOrca(item.Version, velocity, item.DeltaTime);
                }
            }
            finally
            {
                handle.Complete();
                pending.Clear();
                snapshotIndices.Clear();
            }
        }

        private void PrepareGridPairWeights()
        {
            using var marker = PairMarker.Auto();

            // Mặc định 100% nếu chỉ một bên xét bên còn lại.
            // Không giả định bên kia sẽ né nếu nó không có quan hệ ngược.
            for (int i = 0; i < pending.Count; i++)
            {
                var request = requests[i];

                for (int n = 0; n < request.Count; n++)
                    pairWeights[request.Start + n] = 1f;
            }

            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];

                if (a.LaneMotion)
                    continue;

                for (int n = 0; n < a.Count; n++)
                {
                    int slotA = a.Start + n;
                    int otherIndex = points[slotA].SnapshotIndex;

                    // Cặp hai chiều chỉ được tính một lần.
                    if (otherIndex <= i)
                        continue;

                    var b = requests[otherIndex];

                    // Human đang tắt ORCA không nhận trách nhiệm né.
                    if (b.LaneMotion)
                        continue;

                    int slotB = FindNeighbourSlot(b, a.Agent.Id);
                    if (slotB < 0)
                        continue;

                    float weightA = CalculateGridWeight(i, otherIndex, a, b);

                    pairWeights[slotA] = weightA;
                    pairWeights[slotB] = 1f - weightA;
                }
            }
        }

        private int FindNeighbourSlot(Request request, int humanId)
        {
            for (int n = 0; n < request.Count; n++)
            {
                int slot = request.Start + n;

                if (points[slot].Id == humanId)
                    return slot;
            }

            return -1;
        }

        private float CalculateGridWeight(
            int indexA,
            int indexB,
            Request a,
            Request b)
        {
            var contextA = pending[indexA].Context;
            var contextB = pending[indexB].Context;

            // Thiếu dữ liệu thì không chuyển toàn bộ trách nhiệm theo grid.
            if (contextA.Human?.Owner?.NavigationGrid == null ||
                contextB.Human?.Owner?.NavigationGrid == null)
            {
                return .5f;
            }

            var fullLine = BuildPairConstraint(a, b);
            float2 correction = fullLine.Point - a.Agent.Velocity;
            float dt = math.max(0f, math.max(a.DeltaTime, b.DeltaTime));

            // Hai bên nhận phần hiệu chỉnh ngược dấu.
            float2 predictedA =
                a.Agent.Position + (a.Agent.Velocity + correction * .5f) * dt;

            float2 predictedB =
                b.Agent.Position + (b.Agent.Velocity - correction * .5f) * dt;

            bool blockedA = IsWallCell(contextA, predictedA);
            bool blockedB = IsWallCell(contextB, predictedB);

            // Cùng trống: đúng quy tắc 50/50.
            // Cùng bị chặn: không ép một bên chịu toàn bộ.
            if (blockedA == blockedB)
                return .5f;

            if (blockedA)
            {
                // A nhận 0%; B nhận 100%.
                float2 zeroA =
                    a.Agent.Position + a.Agent.Velocity * dt;

                float2 fullB =
                    b.Agent.Position + (b.Agent.Velocity - correction) * dt;

                if (!IsWallCell(contextA, zeroA) &&
                    !IsWallCell(contextB, fullB))
                {
                    return 0f;
                }
            }
            else
            {
                // A nhận 100%; B nhận 0%.
                float2 fullA =
                    a.Agent.Position + (a.Agent.Velocity + correction) * dt;

                float2 zeroB =
                    b.Agent.Position + b.Agent.Velocity * dt;

                if (!IsWallCell(contextA, fullA) &&
                    !IsWallCell(contextB, zeroB))
                {
                    return 1f;
                }
            }

            // Phương án 100% cũng không hợp lệ.
            // ORCA và ràng buộc Wall vẫn quyết định vận tốc an toàn.
            return .5f;
        }

        private static bool IsWallCell(
            HumanMovementContext context,
            float2 position)
        {
            var grid = context.Human.Owner.NavigationGrid;

            Vector3 world = new Vector3(
                position.x,
                context.Motor.Position.y,
                position.y);

            Vector2Int cell = grid.WorldToCell(world);

            // Ngoài vùng grid không đồng nghĩa có một Human Wall.
            // Sensor vẫn chịu trách nhiệm kiểm tra vật cản ngoài grid.
            return grid.Bounds.Contains(cell) &&
                   !grid.IsWalkable(cell, context.Human);
        }

        // Dùng chung công thức và tham số cho dự đoán và ORCA Job.
        private static HumanOrcaMath.Line BuildPairConstraint(Request a, Request b)
        {
            float horizon = math.max(a.Horizon, b.Horizon);
            float recovery =
                math.max(a.OverlapRecoveryTime, b.OverlapRecoveryTime);

            float capA = a.MaxOverlapRecoverySpeed;
            float capB = b.MaxOverlapRecoverySpeed;

            float cap = capA <= 0f
                ? capB
                : capB <= 0f
                    ? capA
                    : math.min(capA, capB);

            return HumanOrcaMath.Constraint(
                a.Agent,
                b.Agent,
                horizon,
                math.max(a.DeltaTime, b.DeltaTime),
                recovery,
                cap,
                1f);
        }

        private void PrepareRoutes()
        {
            using var marker = RouteMarker.Auto();

            if (routeBudgetFrame != Time.frameCount)
            {
                routeBudgetFrame = Time.frameCount;
                routeBudget = 256;
            }

            trafficSnapshot.Clear();
            routeReservations.Clear();

            for (int i = 0; i < pending.Count; i++)
                trafficSnapshot.Add(requests[i].Agent);

            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].Context.PathGuide.PublishReservation(
                    routeReservations);
            }

            int first = routeCursor % pending.Count;

            for (int n = 0; n < pending.Count; n++)
            {
                int i = (first + n) % pending.Count;
                var request = requests[i];

                Vector3 preferred = new Vector3(
                    request.Preferred.x, 0, request.Preferred.y);

                pending[i].Context.PathGuide.ResolveCongestion(
                    trafficSnapshot,
                    routeReservations,
                    ref routeBudget,
                    ref preferred,
                    out request.AllowQueue);

                request.Preferred = Flat(preferred);
                request.MinSpeed = 0;
                requests[i] = request;
            }

            routeCursor = (first + 16) % pending.Count;
        }

        private void PrepareMerges()
        {
            float now = GameSpeed.Time;
            expiredLeases.Clear();

            foreach (var pair in mergeLeases)
            {
                if (pair.Value.Until <= now)
                    expiredLeases.Add(pair.Key);
            }

            foreach (ulong key in expiredLeases)
                mergeLeases.Remove(key);

            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];

                if (!a.AllowQueue)
                    continue;

                for (int n = 0; n < a.Count; n++)
                {
                    var b = requests[points[a.Start + n].SnapshotIndex];

                    if (a.Walls.Length == 0 && b.Walls.Length == 0)
                        continue;

                    int low = Mathf.Min(a.Agent.Id, b.Agent.Id);
                    int high = Mathf.Max(a.Agent.Id, b.Agent.Id);
                    ulong key = ((ulong)(uint)low << 32) | (uint)high;
                    float horizon = Mathf.Max(a.Horizon, b.Horizon);

                    if (!mergeLeases.TryGetValue(key, out var lease))
                    {
                        if (!HumanOrcaMath.MergeConflict(
                                a.Agent, b.Agent,
                                a.Preferred, b.Preferred, horizon))
                        {
                            continue;
                        }

                        lease = new MergeLease
                        {
                            Leader = HumanOrcaMath.MergeLeader(
                                a.Agent, b.Agent, a.Preferred, b.Preferred),
                            Until = now + Mathf.Max(.3f, horizon)
                        };

                        mergeLeases[key] = lease;
                    }

                    if (lease.Leader == a.Agent.Id)
                        continue;

                    float2 forward = math.normalizesafe(a.Preferred);
                    float2 offset = b.Agent.Position - a.Agent.Position;
                    float radii = a.Agent.Radius + b.Agent.Radius;

                    if (math.dot(offset, forward) < -radii ||
                        math.abs(HumanOrcaMath.Det(forward, offset)) > radii * 2f)
                    {
                        continue;
                    }

                    a.MergeYielding = true;
                    a.MergeScale = math.min(
                        a.MergeScale,
                        HumanOrcaMath.MergeYieldScale(
                            a.Agent, b.Agent, a.Preferred, horizon));
                }

                requests[i] = a;
            }
        }

        private void PrepareLaneModes()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];

                a.NarrowPassage =
                    pending[i].Context.PathGuide.IsNarrowPassage(
                        new Vector3(a.Preferred.x, 0, a.Preferred.y));

                bool stuck =
                    pending[i].Movement != null &&
                    pending[i].Movement.BypassOrcaWhileStuck;

                a.LaneMotion = a.NarrowPassage || stuck;

                pending[i].Movement?.LogNavigationState(
                    a.NarrowPassage, stuck);

                requests[i] = a;
            }
        }

        private static float BoardingSpreadFade(HumanMovementContext context)
        {
            var magnet = context.Target != null
                ? context.Target.magnet
                : null;

            if (magnet == null)
                return 0f;

            float distance = math.distance(
                Flat(context.Transform.position),
                Flat(magnet.transform.position));

            return Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(
                    magnet.CaptureRadius,
                    magnet.CaptureRadius + context.Sensor.AgentRadius * 4f,
                    distance));
        }

        private void OnDisable()
        {
            pending.Clear();
            snapshotIndices.Clear();
            mergeLeases.Clear();
            expiredLeases.Clear();
            trafficSnapshot.Clear();
            routeReservations.Clear();

            routeBudgetFrame = -1;
            routeCursor = 0;

            if (requests.IsCreated) requests.Dispose();
            if (points.IsCreated) points.Dispose();
            if (results.IsCreated) results.Dispose();
            if (pairWeights.IsCreated) pairWeights.Dispose();

            if (instance == this)
                instance = null;
        }

        [BurstCompile]
        internal struct OrcaJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Request> Requests;
            [ReadOnly] public NativeArray<HumanOrcaMath.Agent> Neighbours;
            [ReadOnly] public NativeArray<float> PairWeights;
            [WriteOnly] public NativeArray<float2> Results;

            public void Execute(int index)
            {
                var request = Requests[index];

                if (request.LaneMotion)
                {
                    float speed = math.min(
                        math.length(request.Preferred),
                        request.MaxSpeed);

                    Results[index] =
                        math.normalizesafe(request.Preferred) * speed;

                    return;
                }

                var lines = request.Walls;
                int wallCount = lines.Length;
                float2 adjustedPreferred = request.Preferred;

                if (request.LateralStrength > 0 && !request.NarrowPassage)
                {
                    var spreadNeighbours =
                        new FixedList4096Bytes<HumanOrcaMath.Agent>();

                    for (int i = 0; i < request.Count; i++)
                        spreadNeighbours.Add(Neighbours[request.Start + i]);

                    adjustedPreferred = HumanOrcaMath.SpreadPreference(
                        request.Agent,
                        adjustedPreferred,
                        ref spreadNeighbours,
                        ref lines,
                        request.LateralSpacing,
                        request.LateralStrength * (wallCount > 0 ? .2f : 1f),
                        request.DeltaTime);
                }

                float currentMinSpeed =
                    wallCount > 0 ? 0f : request.MinSpeed;

                float preferredSpeed = math.length(adjustedPreferred);
                float speedLimit = preferredSpeed;

                if (request.MergeYielding)
                {
                    speedLimit *= request.MergeScale;
                    currentMinSpeed = 0;
                }

                bool overlapping = false;

                for (int i = 0; i < request.Count; i++)
                {
                    int slot = request.Start + i;
                    var other = Neighbours[slot];

                    if (request.AllowQueue)
                    {
                        speedLimit = math.min(
                            speedLimit,
                            HumanOrcaMath.FollowingSpeed(
                                request.Agent,
                                other,
                                adjustedPreferred,
                                request.Horizon));
                    }

                    float combined = request.Agent.Radius + other.Radius;

                    overlapping |=
                        math.distancesq(
                            request.Agent.Position,
                            other.Position) <= combined * combined;

                    var otherRequest = Requests[other.SnapshotIndex];

                    // Dựng từ cùng thứ tự cặp để hai bên dùng chính xác
                    // cùng correction, ngược dấu, kể cả khi trùng vị trí.
                    bool first = index < other.SnapshotIndex;
                    var a = first ? request : otherRequest;
                    var b = first ? otherRequest : request;

                    var canonicalLine = BuildPairConstraint(a, b);
                    float2 canonicalCorrection =
                        canonicalLine.Point - a.Agent.Velocity;

                    float2 correction = first
                        ? canonicalCorrection
                        : -canonicalCorrection;

                    var line = new HumanOrcaMath.Line
                    {
                        Direction = first
                            ? canonicalLine.Direction
                            : -canonicalLine.Direction,
                        Point = request.Agent.Velocity +
                                correction * PairWeights[slot]
                    };

                    lines.Add(line);
                }

                if (speedLimit < preferredSpeed && preferredSpeed > .000001f)
                {
                    adjustedPreferred *= speedLimit / preferredSpeed;
                    currentMinSpeed = 0;
                }

                if (overlapping)
                    currentMinSpeed = 0;

                Results[index] = HumanOrcaMath.Solve(
                    ref lines,
                    adjustedPreferred,
                    request.MaxSpeed,
                    wallCount,
                    currentMinSpeed);
            }
        }
    }
}