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
        private const int NeighbourCapacity = 32;

        internal struct Request
        {
            public HumanOrcaMath.Agent Agent;
            public float2 Preferred;
            public float Horizon, DeltaTime, MaxSpeed, MinSpeed;
            public float LateralSpacing, LateralStrength;
            public float OverlapRecoveryTime, MaxOverlapRecoverySpeed;
            public bool AllowQueue, NarrowPassage, LaneMotion;
            public int Start, Count;
            public float Acceleration, SpeedBasis;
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

        private static HumanAvoidanceJobs instance;
        private static readonly ProfilerMarker Marker = new ProfilerMarker("Human.ORCA.Batch");
        private static readonly ProfilerMarker RouteMarker = new ProfilerMarker("Human.Path.CongestionRoutes");
        private static readonly ProfilerMarker PairMarker = new ProfilerMarker("Human.ORCA.GridPairWeights");
        private static readonly ProfilerMarker BuffersMarker = new ProfilerMarker("Human.ORCA.PrepareBuffers");
        private static readonly ProfilerMarker CaptureMarker = new ProfilerMarker("Human.ORCA.CaptureRequests");
        private static readonly ProfilerMarker NeighboursMarker = new ProfilerMarker("Human.ORCA.CollectNeighbours");
        private static readonly ProfilerMarker ScheduleMarker = new ProfilerMarker("Human.ORCA.Schedule");
        private static readonly ProfilerMarker CompleteMarker = new ProfilerMarker("Human.ORCA.Complete");
        private static readonly ProfilerMarker ApplyMarker = new ProfilerMarker("Human.ORCA.ApplyResults");

        private readonly List<Pending> pending = new List<Pending>(128);
        private readonly List<HumanNeighbourGrid.Neighbour> neighbours = new List<HumanNeighbourGrid.Neighbour>(64);
        private readonly Dictionary<int, int> snapshotIndices = new Dictionary<int, int>(128);
        private readonly List<HumanOrcaMath.Agent> trafficSnapshot = new List<HumanOrcaMath.Agent>(128);
        private readonly List<HumanCongestionRoute.Reservation> routeReservations = new List<HumanCongestionRoute.Reservation>(128);
        private readonly HumanCrowdDensity crowdDensity = new HumanCrowdDensity();

        private NativeArray<Request> requests;
        private NativeArray<HumanOrcaMath.Agent> points;
        private NativeArray<float2> results;
        private NativeArray<float> pairWeights;

        private int routeCursor;
        private int routeBudget;
        private int routeBudgetFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        public static void EnsureCreated()
        {
            if (instance == null) instance = new GameObject("Human ORCA Jobs").AddComponent<HumanAvoidanceJobs>();
        }

        internal static void Enqueue(HumanLocalMovement movement, int version, HumanMovementContext context, Vector3 preferred, float dt)
        {
            EnsureCreated();
            instance.pending.Add(new Pending { Movement = movement, Version = version, Context = context, Preferred = preferred, DeltaTime = dt });
        }

        internal static void ProcessPending()
        {
            if (instance != null && instance.isActiveAndEnabled) instance.Process();
        }

        private static float2 Flat(Vector3 value) => new float2(value.x, value.z);

        private static void Ensure<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }

        private void Process()
        {
            if (pending.Count == 0) return;
            using var marker = Marker.Auto();
            JobHandle handle = default;

            try
            {
                using (BuffersMarker.Auto())
                {
                    Ensure(ref requests, pending.Count);
                    Ensure(ref results, pending.Count);
                    Ensure(ref points, pending.Count * NeighbourCapacity);
                    Ensure(ref pairWeights, pending.Count * NeighbourCapacity);
                }

                using (CaptureMarker.Auto())
                {
                    CaptureRequests();
                }

                using (NeighboursMarker.Auto())
                {
                    CollectNeighbours();
                }

                // Hai hàm này đã có marker bên trong.
                PrepareRoutes();
                PrepareGridPairWeights();

                using (ScheduleMarker.Auto())
                {
                    handle = new OrcaJob { Requests = requests, Neighbours = points, PairWeights = pairWeights, Results = results }.Schedule(pending.Count, 16);
                }

                using (CompleteMarker.Auto())
                {
                    handle.Complete();
                }

                using (ApplyMarker.Auto())
                {
                    for (int i = 0; i < pending.Count; i++)
                    {
                        var item = pending[i];
                        Vector3 velocity = new Vector3(results[i].x, 0f, results[i].y);
                        if (item.Movement != null) item.Movement.ApplyOrca(item.Version, velocity, item.DeltaTime);
                    }
                }
            }
            finally
            {
                handle.Complete();
                pending.Clear();
                snapshotIndices.Clear();
            }
        }

        private void CaptureRequests()
        {
            snapshotIndices.Clear();

            for (int i = 0; i < pending.Count; i++)
            {
                var item = pending[i];
                var c = item.Context;
                float2 preferred = Flat(item.Preferred);

                bool narrow = c.PathGuide.IsNarrowPassage(item.Preferred);
                bool stuck = item.Movement != null && item.Movement.BypassOrcaWhileStuck;
                bool bypassOrca = narrow || stuck;

                FixedList4096Bytes<HumanOrcaMath.Line> walls = default;

                // Chỉ dựng ràng buộc Wall khi Human thực sự dùng ORCA.
                if (!bypassOrca)
                {
                    walls = c.Sensor.CollectWallConstraints(item.DeltaTime);

                    for (int j = 0; j < walls.Length; j++)
                    {
                        if (HumanOrcaMath.Det(walls[j].Direction, walls[j].Point - preferred) <= .0001f) continue;
                        c.PathGuide.ReportBlockedStep();
                        break;
                    }
                }

                var agent = new HumanOrcaMath.Agent { Position = Flat(c.Transform.position), Velocity = Flat(c.Motor.Velocity), Radius = c.Sensor.AgentRadius, Id = c.HumanId, SnapshotIndex = i };
                requests[i] = new Request
                {
                    Agent = agent,
                    Preferred = preferred,
                    Horizon = Mathf.Max(.05f, c.Steering.timeHorizon),
                    DeltaTime = item.DeltaTime,
                    MaxSpeed = c.Motor.EffectiveMaxSpeed,
                    MinSpeed = 0f,
                    LateralSpacing = c.Steering.lateralSpacing,
                    LateralStrength = bypassOrca ? 0f : c.Steering.lateralSpreadStrength * BoardingSpreadFade(c),
                    NarrowPassage = narrow,
                    LaneMotion = bypassOrca,
                    OverlapRecoveryTime = Mathf.Max(.01f, c.Steering.overlapRecoveryTime),
                    MaxOverlapRecoverySpeed = c.Steering.maxOverlapRecoverySpeed,
                    Start = i * NeighbourCapacity,
                    Acceleration = Mathf.Max(.1f, c.Motor.acceleration),
                    SpeedBasis = c.Motor.SpeedBasis,
                    Walls = walls
                };
                snapshotIndices[c.HumanId] = i;

            }
        }

        private void CollectNeighbours()
        {
            HumanNeighbourGrid.InvalidateSnapshot();
            for (int i = 0; i < pending.Count; i++)
            {
                var c = pending[i].Context;
                var request = requests[i];
                if (request.LaneMotion)
                {
                    request.Count = 0;
                    requests[i] = request;
                    continue;
                }
                int count = 0;
                int limit = Mathf.Clamp(c.Steering.maxNeighbours, 1, NeighbourCapacity);
                int mask = c.Sensor.humanMask.value;
                HumanNeighbourGrid.Collect(c.Transform.position, c.Sensor.NeighbourDistance, mask == 0 ? ~0 : mask, neighbours);
                foreach (var other in neighbours)
                {
                    if (other.Id == c.HumanId || !snapshotIndices.TryGetValue(other.Id, out int otherIndex)) continue;
                    InsertNeighbour(request, requests[otherIndex].Agent, limit, ref count);
                }
                request.Count = count;
                requests[i] = request;
            }
        }
        private void InsertNeighbour(Request request, HumanOrcaMath.Agent agent, int limit, ref int count)
        {
            float distance = math.distancesq(agent.Position, request.Agent.Position);
            int at = count;
            while (at > 0)
            {
                var previous = points[request.Start + at - 1];
                float previousDistance = math.distancesq(previous.Position, request.Agent.Position);
                if (previousDistance < distance || (previousDistance == distance && previous.Id < agent.Id)) break;
                at--;
            }
            if (at >= limit) return;
            for (int j = Mathf.Min(count, limit - 1); j > at; j--) points[request.Start + j] = points[request.Start + j - 1];
            points[request.Start + at] = agent;
            count = Mathf.Min(count + 1, limit);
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
            crowdDensity.Clear();

            for (int i = 0; i < pending.Count; i++)
            {
                var agent = requests[i].Agent;
                trafficSnapshot.Add(agent);
                crowdDensity.Add(pending[i].Context.Human.Owner.NavigationGrid, agent);
            }
            for (int i = 0; i < pending.Count; i++) pending[i].Context.PathGuide.PublishReservation(routeReservations);
            int first = routeCursor % pending.Count;

            for (int n = 0; n < pending.Count; n++)
            {
                int i = (first + n) % pending.Count;
                var request = requests[i];
                if (request.LaneMotion) continue;
                Vector3 preferred = new Vector3(request.Preferred.x, 0f, request.Preferred.y);
                pending[i].Context.PathGuide.ResolveCongestion(trafficSnapshot, routeReservations, crowdDensity, ref routeBudget, ref preferred, out request.AllowQueue);
                request.Preferred = Flat(preferred);
                requests[i] = request;
            }

            routeCursor = (first + 16) % pending.Count;
        }

        private void PrepareGridPairWeights()
        {
            using var marker = PairMarker.Auto();

            for (int i = 0; i < pending.Count; i++)
            {
                var request = requests[i];
                for (int n = 0; n < request.Count; n++) pairWeights[request.Start + n] = 1f;
            }

            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];
                if (a.LaneMotion) continue;

                for (int n = 0; n < a.Count; n++)
                {
                    int slotA = a.Start + n;
                    int otherIndex = points[slotA].SnapshotIndex;
                    if (otherIndex <= i) continue;
                    var b = requests[otherIndex];
                    if (b.LaneMotion) continue;
                    int slotB = FindNeighbourSlot(b, a.Agent.Id);
                    if (slotB < 0) continue;
                    float weight = CalculateGridWeight(i, otherIndex, a, b);
                    pairWeights[slotA] = weight;
                    pairWeights[slotB] = 1f - weight;
                }
            }
        }

        private int FindNeighbourSlot(Request request, int humanId)
        {
            for (int n = 0; n < request.Count; n++)
            {
                int slot = request.Start + n;
                if (points[slot].Id == humanId) return slot;
            }

            return -1;
        }

        private float CalculateGridWeight(int indexA, int indexB, Request a, Request b)
        {
            var contextA = pending[indexA].Context;
            var contextB = pending[indexB].Context;
            if (contextA.Human?.Owner?.NavigationGrid == null || contextB.Human?.Owner?.NavigationGrid == null) return .5f;
            var line = BuildPairConstraint(a, b);
            float2 correction = line.Point - a.Agent.Velocity;
            float dt = math.max(0f, math.max(a.DeltaTime, b.DeltaTime));
            float2 predictedA = a.Agent.Position + (a.Agent.Velocity + correction * .5f) * dt;
            float2 predictedB = b.Agent.Position + (b.Agent.Velocity - correction * .5f) * dt;
            bool blockedA = IsWallCell(contextA, predictedA);
            bool blockedB = IsWallCell(contextB, predictedB);
            if (blockedA == blockedB) return .5f;

            if (blockedA)
            {
                float2 zeroA = a.Agent.Position + a.Agent.Velocity * dt;
                float2 fullB = b.Agent.Position + (b.Agent.Velocity - correction) * dt;
                if (!IsWallCell(contextA, zeroA) && !IsWallCell(contextB, fullB)) return 0f;
            }
            else
            {
                float2 fullA = a.Agent.Position + (a.Agent.Velocity + correction) * dt;
                float2 zeroB = b.Agent.Position + b.Agent.Velocity * dt;
                if (!IsWallCell(contextA, fullA) && !IsWallCell(contextB, zeroB)) return 1f;
            }

            return .5f;
        }

        private static bool IsWallCell(HumanMovementContext context, float2 position)
        {
            var grid = context.Human.Owner.NavigationGrid;
            Vector2Int cell = grid.WorldToCell(new Vector3(position.x, context.Motor.Position.y, position.y));
            return grid.Bounds.Contains(cell) && !grid.IsWalkable(cell, context.Human);
        }

        private static HumanOrcaMath.Line BuildPairConstraint(Request a, Request b)
        {
            float horizon = math.max(a.Horizon, b.Horizon);
            float recovery = math.max(a.OverlapRecoveryTime, b.OverlapRecoveryTime);
            float capA = a.MaxOverlapRecoverySpeed;
            float capB = b.MaxOverlapRecoverySpeed;
            float cap = capA <= 0f ? capB : capB <= 0f ? capA : math.min(capA, capB);
            return HumanOrcaMath.Constraint(a.Agent, b.Agent, horizon, math.max(a.DeltaTime, b.DeltaTime), recovery, cap, 1f);
        }

        private static float BoardingSpreadFade(HumanMovementContext context)
        {
            var magnet = context.Target != null ? context.Target.magnet : null;
            if (magnet == null) return 0f;
            float distance = math.distance(Flat(context.Transform.position), Flat(magnet.transform.position));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(magnet.CaptureRadius, magnet.CaptureRadius + context.Sensor.AgentRadius * 4f, distance));
        }

        private void OnDisable()
        {
            crowdDensity.Clear();
            snapshotIndices.Clear();
            pending.Clear();
            trafficSnapshot.Clear();
            routeReservations.Clear();
            routeBudgetFrame = -1;
            routeCursor = 0;
            if (requests.IsCreated) requests.Dispose();
            if (points.IsCreated) points.Dispose();
            if (results.IsCreated) results.Dispose();
            if (pairWeights.IsCreated) pairWeights.Dispose();
            if (instance == this) instance = null;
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
                    Results[index] = math.normalizesafe(request.Preferred) * math.min(math.length(request.Preferred), request.MaxSpeed);
                    return;
                }

                var lines = request.Walls;
                int wallCount = lines.Length;
                float2 preferred = request.Preferred;

                if (request.LateralStrength > 0f)
                {
                    var spreadNeighbours = new FixedList4096Bytes<HumanOrcaMath.Agent>();
                    for (int i = 0; i < request.Count; i++) spreadNeighbours.Add(Neighbours[request.Start + i]);
                    preferred = HumanOrcaMath.SpreadPreference(request.Agent, preferred, ref spreadNeighbours, ref lines, request.LateralSpacing, request.LateralStrength * (wallCount > 0 ? .2f : 1f), request.DeltaTime);
                }

                float minSpeed = wallCount > 0 ? 0f : request.MinSpeed;
                float preferredSpeed = math.length(preferred);
                float speedLimit = preferredSpeed;

                for (int i = 0; i < request.Count; i++)
                {
                    int slot = request.Start + i;
                    var other = Neighbours[slot];
                    speedLimit = math.min(speedLimit, HumanOrcaMath.FollowingSpeed(request.Agent, other, preferred, request.Horizon));                    float combinedRadius = request.Agent.Radius + other.Radius;
                    if (math.distancesq(request.Agent.Position, other.Position) <= combinedRadius * combinedRadius) minSpeed = 0f;
                    var otherRequest = Requests[other.SnapshotIndex];
                    bool first = index < other.SnapshotIndex;
                    var a = first ? request : otherRequest;
                    var b = first ? otherRequest : request;
                    var canonical = BuildPairConstraint(a, b);
                    float2 correction = canonical.Point - a.Agent.Velocity;
                    if (!first) correction = -correction;
                    lines.Add(new HumanOrcaMath.Line { Direction = first ? canonical.Direction : -canonical.Direction, Point = request.Agent.Velocity + correction * PairWeights[slot] });
                }

                if (preferredSpeed > .000001f)
                {
                    float targetSpeed = math.clamp(speedLimit, 0f, preferredSpeed);
                    float maxChange = request.Acceleration * math.max(0f, request.DeltaTime);

                    // Tăng và giảm tốc đều bắt đầu từ tốc độ thực tế của bước trước.
                    float smoothedSpeed = request.SpeedBasis + math.clamp(targetSpeed - request.SpeedBasis, -maxChange, maxChange);

                    // Không vượt tốc độ mà đường đi/waypoint đang cho phép.
                    smoothedSpeed = math.clamp(smoothedSpeed, 0f, preferredSpeed);

                    preferred *= smoothedSpeed / preferredSpeed;
                    minSpeed = 0f;
                }

                Results[index] = HumanOrcaMath.Solve(ref lines, preferred, request.MaxSpeed, wallCount, minSpeed);
            }
        }
    }
}
