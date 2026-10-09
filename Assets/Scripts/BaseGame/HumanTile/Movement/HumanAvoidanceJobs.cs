using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
namespace BusPuzzle3D
{
    // One snapshot and solve per physics step; no old angular/crowd/push solver.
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
            public float OverlapRecoveryTime, MaxOverlapRecoverySpeed; // <--- Thêm mới
            public int Start, Count;
            public Unity.Collections.FixedList4096Bytes<HumanOrcaMath.Line> Walls;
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
        private readonly List<Pending> pending = new List<Pending>(128);
        private readonly List<HumanNeighbourGrid.Neighbour> neighbours = new List<HumanNeighbourGrid.Neighbour>(64);
        private readonly Dictionary<int, int> snapshotIndices = new Dictionary<int, int>(128);
        private struct MergeLease { public int Leader; public float Until; }
        private readonly Dictionary<ulong, MergeLease> mergeLeases = new Dictionary<ulong, MergeLease>(128);
        private readonly List<ulong> expiredLeases = new List<ulong>(128);
        private readonly List<HumanOrcaMath.Agent> trafficSnapshot = new List<HumanOrcaMath.Agent>(128);
        private readonly List<HumanCongestionRoute.Reservation> routeReservations = new List<HumanCongestionRoute.Reservation>(128);
        private int routeCursor, routeBudgetFrame = -1, routeBudget;
        private static readonly ProfilerMarker RouteMarker = new ProfilerMarker("Human.Path.CongestionRoutes");
        private NativeArray<Request> requests;
        private NativeArray<HumanOrcaMath.Agent> points;
        private NativeArray<float2> results;
        private static readonly ProfilerMarker Marker = new ProfilerMarker("Human.ORCA.Batch");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;
        public static void EnsureCreated()
        {
            if (instance == null) instance = new GameObject("Human ORCA Jobs").AddComponent<HumanAvoidanceJobs>();
        }
        internal static void Enqueue(HumanLocalMovement movement, int version, HumanMovementContext context, Vector3 preferred, float dt)
        {
            EnsureCreated();
            instance.pending.Add(new Pending { Movement = movement, Version = version, Context = context,
                Preferred = preferred, DeltaTime = dt });
        }
        internal static void ProcessPending() { if (instance != null && instance.isActiveAndEnabled) instance.Process(); }
        private static float2 Flat(Vector3 p) => new float2(p.x, p.z);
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
                Ensure(ref requests, pending.Count); Ensure(ref results, pending.Count);
                Ensure(ref points, pending.Count * 32);
                Physics.SyncTransforms();
                snapshotIndices.Clear();
                // Phase 1: every agent and static constraint is frozen before pair selection.
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i]; var c = item.Context;
                    var walls = c.Sensor.CollectWallConstraints(item.DeltaTime);
                    for (int j = 0; j < walls.Length; j++)
                    {
                        if (HumanOrcaMath.Det(walls[j].Direction, walls[j].Point - Flat(item.Preferred)) <= .0001f) continue;
                        c.PathGuide.ReportBlockedStep();
                        break;
                    }
                    requests[i] = new Request {
                        Agent = new HumanOrcaMath.Agent { Position = Flat(c.Transform.position), Velocity = Flat(c.Motor.Velocity),
                            Radius = c.Sensor.AgentRadius, Id = c.HumanId, SnapshotIndex = i },
                        Preferred = Flat(item.Preferred), Horizon = Mathf.Max(.05f, c.Steering.timeHorizon),
                        LateralSpacing = c.Steering.lateralSpacing,
                        NarrowPassage = c.PathGuide.IsNarrowPassage(item.Preferred),
                        MergeScale = 1f,
                        LateralStrength = c.Steering.lateralSpreadStrength * BoardingSpreadFade(c),
                        DeltaTime = item.DeltaTime, MaxSpeed = Mathf.Max(.1f, c.Motor.maxSpeed), Start = i * 32,
                        MinSpeed = Mathf.Min(Mathf.Clamp(c.Motor.minSpeed, 0, c.Motor.maxSpeed), item.Preferred.magnitude),
                        OverlapRecoveryTime = Mathf.Max(.01f, c.Steering.overlapRecoveryTime),
                        MaxOverlapRecoverySpeed = c.Steering.maxOverlapRecoverySpeed, Walls = walls };
                    snapshotIndices[c.HumanId] = i;
                }
                HumanNeighbourGrid.InvalidateSnapshot();
                // Phase 2: nearest selection references the same frozen agent data at both ends.
                for (int i = 0; i < pending.Count; i++)
                {
                    var c = pending[i].Context;
                    var request = requests[i];
                    int mask = c.Sensor.humanMask.value;
                    HumanNeighbourGrid.Collect(c.Transform.position, c.Sensor.NeighbourDistance, mask == 0 ? ~0 : mask, neighbours);
                    int start = request.Start, count = 0, limit = Mathf.Clamp(c.Steering.maxNeighbours, 1, 32);
                    foreach (var other in neighbours)
                    {
                        if (other.Id == c.HumanId || !snapshotIndices.TryGetValue(other.Id, out int otherIndex)) continue;
                        var agent = requests[otherIndex].Agent;
                        float distance = math.distancesq(agent.Position, request.Agent.Position);
                        int at = count;
                        while (at > 0)
                        {
                            var previous = points[start + at - 1];
                            float previousDistance = math.distancesq(previous.Position, request.Agent.Position);
                            if (previousDistance < distance || (previousDistance == distance && previous.Id < agent.Id)) break;
                            at--;
                        }
                        if (at >= limit) continue;
                        for (int j = Mathf.Min(count, limit - 1); j > at; j--) points[start + j] = points[start + j - 1];
                        points[start + at] = agent;
                        count = Mathf.Min(count + 1, limit);
                    }
                    request.Count = count;
                    requests[i] = request;
                }
                PrepareRoutes();
                PrepareMerges();
                PrepareLaneModes();
                handle = new OrcaJob { Requests = requests, Neighbours = points, Results = results }.Schedule(pending.Count, 16);
                handle.Complete();
                // All solves see the same snapshot. No root is written until motion.Process.
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i];
                    if (item.Movement != null) item.Movement.ApplyOrca(item.Version, new Vector3(results[i].x, 0, results[i].y), item.DeltaTime);
                }
            }
            finally { handle.Complete(); pending.Clear(); snapshotIndices.Clear(); }
        }
        private void OnDisable()
        {
            pending.Clear();
            mergeLeases.Clear();
            expiredLeases.Clear();
            trafficSnapshot.Clear(); routeReservations.Clear();
            routeBudgetFrame = -1; routeCursor = 0;
            if (requests.IsCreated) requests.Dispose();
            if (points.IsCreated) points.Dispose();
            if (results.IsCreated) results.Dispose();
            if (instance == this) instance = null;
        }
        private void PrepareRoutes()
        {
            using var marker = RouteMarker.Auto();
            // Budget is shared across all humans AND repeated FixedUpdates in a render frame.
            if (routeBudgetFrame != Time.frameCount) { routeBudgetFrame = Time.frameCount; routeBudget = 256; }
            trafficSnapshot.Clear(); routeReservations.Clear();
            for (int i = 0; i < pending.Count; i++) trafficSnapshot.Add(requests[i].Agent);
            for (int i = 0; i < pending.Count; i++) pending[i].Context.PathGuide.PublishReservation(routeReservations);
            int first = routeCursor % pending.Count;
            for (int n = 0; n < pending.Count; n++)
            {
                int i = (first + n) % pending.Count;
                var request = requests[i];
                Vector3 preferred = new Vector3(request.Preferred.x, 0, request.Preferred.y);
                pending[i].Context.PathGuide.ResolveCongestion(trafficSnapshot, routeReservations,
                    ref routeBudget, ref preferred, out request.AllowQueue);
                request.Preferred = Flat(preferred);
                // Route selection must not be followed by a minimum-speed boost.
                request.MinSpeed = 0;
                requests[i] = request;
            }
            // A rotating first slice prevents a large early search monopolizing the frame budget.
            routeCursor = (first + 16) % pending.Count;
        }
        private void PrepareMerges()
        {
            float now = GameSpeed.Time;
            expiredLeases.Clear();
            foreach (var pair in mergeLeases)
                if (pair.Value.Until <= now) expiredLeases.Add(pair.Key);
            foreach (ulong key in expiredLeases) mergeLeases.Remove(key);

            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];
                if (!a.AllowQueue) continue;
                for (int n = 0; n < a.Count; n++)
                {
                    var b = requests[points[a.Start + n].SnapshotIndex];
                    if (a.Walls.Length == 0 && b.Walls.Length == 0) continue;
                    int low = Mathf.Min(a.Agent.Id, b.Agent.Id), high = Mathf.Max(a.Agent.Id, b.Agent.Id);
                    ulong key = ((ulong)(uint)low << 32) | (uint)high;
                    float horizon = Mathf.Max(a.Horizon, b.Horizon);
                    if (!mergeLeases.TryGetValue(key, out var lease))
                    {
                        if (!HumanOrcaMath.MergeConflict(a.Agent, b.Agent, a.Preferred, b.Preferred, horizon)) continue;
                        lease = new MergeLease {
                            Leader = HumanOrcaMath.MergeLeader(a.Agent, b.Agent, a.Preferred, b.Preferred),
                            Until = now + Mathf.Max(.3f, horizon) };
                        mergeLeases[key] = lease;
                    }
                    if (lease.Leader == a.Agent.Id) continue;
                    // Release as soon as the winner has passed beyond the follower's route.
                    float2 forward = math.normalizesafe(a.Preferred);
                    float2 offset = b.Agent.Position - a.Agent.Position;
                    float radii = a.Agent.Radius + b.Agent.Radius;
                    if (math.dot(offset, forward) < -radii ||
                        math.abs(HumanOrcaMath.Det(forward, offset)) > radii * 2f) continue;
                    a.MergeYielding = true;
                    a.MergeScale = math.min(a.MergeScale,
                        HumanOrcaMath.MergeYieldScale(a.Agent, b.Agent, a.Preferred, horizon));
                }
                requests[i] = a;
            }
        }
        private void PrepareLaneModes()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                var a = requests[i];
                a.NarrowPassage = pending[i].Context.PathGuide.IsNarrowPassage(new Vector3(a.Preferred.x, 0, a.Preferred.y));
                bool stuck = pending[i].Movement != null && pending[i].Movement.BypassOrcaWhileStuck;
                a.LaneMotion = a.NarrowPassage || stuck;
                pending[i].Movement?.LogNavigationState(a.NarrowPassage, stuck);
                requests[i] = a;
            }
        }
        private static float BoardingSpreadFade(HumanMovementContext context)
        {
            var magnet = context.Target != null ? context.Target.magnet : null;
            if (magnet == null) return 0f;
            float distance = math.distance(Flat(context.Transform.position), Flat(magnet.transform.position));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(magnet.CaptureRadius,
                magnet.CaptureRadius + context.Sensor.AgentRadius * 4f, distance));
        }
        [BurstCompile]
        internal struct OrcaJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Request> Requests;
            [ReadOnly] public NativeArray<HumanOrcaMath.Agent> Neighbours;
            [WriteOnly] public NativeArray<float2> Results;
            public void Execute(int index)
            {
                var request = Requests[index];
                if (request.LaneMotion)
                {
                    float speed = math.min(
                        math.length(request.Preferred),
                        request.MaxSpeed);

                    float2 heading = math.normalizesafe(request.Preferred);

                    // Không ORCA, không giãn ngang, không giới hạn bởi Human đang chạy.
                    Results[index] = heading * speed;
                    return;
                }
                var lines = request.Walls;
                int wallCount = lines.Length;

                float2 adjustedPreferred = request.Preferred;
                if (request.LateralStrength > 0 && !request.NarrowPassage)
                {
                    var spreadNeighbours = new FixedList4096Bytes<HumanOrcaMath.Agent>();
                    for (int i = 0; i < request.Count; i++) spreadNeighbours.Add(Neighbours[request.Start + i]);
                    adjustedPreferred = HumanOrcaMath.SpreadPreference(request.Agent, adjustedPreferred,
                        ref spreadNeighbours, ref lines, request.LateralSpacing,
                        request.LateralStrength * (wallCount > 0 ? .2f : 1f), request.DeltaTime);
                }
                float currentMinSpeed = wallCount > 0 ? 0f : request.MinSpeed;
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
                    var other = Neighbours[request.Start + i];
                    if (request.NarrowPassage)
                        speedLimit = math.min(speedLimit, HumanOrcaMath.NarrowFollowingSpeed(request.Agent, other, adjustedPreferred, request.Horizon));
                    else if (request.AllowQueue)
                        speedLimit = math.min(speedLimit, HumanOrcaMath.FollowingSpeed(request.Agent, other, adjustedPreferred, request.Horizon));
                    float combined = request.Agent.Radius + other.Radius;
                    overlapping |= math.distancesq(request.Agent.Position, other.Position) <= combined * combined;
                    var otherRequest = Requests[other.SnapshotIndex];
                    // Shared pair parameters prevent differing component settings from
                    // producing two incompatible corrections for the same pair.
                    float horizon = math.max(request.Horizon, otherRequest.Horizon);
                    float recovery = math.max(request.OverlapRecoveryTime, otherRequest.OverlapRecoveryTime);
                    float capA = request.MaxOverlapRecoverySpeed, capB = otherRequest.MaxOverlapRecoverySpeed;
                    float cap = capA <= 0 ? capB : capB <= 0 ? capA : math.min(capA, capB);
                    var line = HumanOrcaMath.Constraint(request.Agent, other, horizon, request.DeltaTime, recovery, cap, 1f);
                    float2 correction = line.Point - request.Agent.Velocity;
                    bool reciprocal = false;
                    for (int j = 0; j < otherRequest.Count; j++)
                        if (Neighbours[otherRequest.Start + j].Id == request.Agent.Id) { reciprocal = true; break; }
                    var ownWalls = request.Walls;
                    var otherWalls = otherRequest.Walls;
                    float weight = reciprocal && !otherRequest.LaneMotion ? HumanOrcaMath.Responsibility(request.Agent, other, correction,
                        ref ownWalls, ref otherWalls, request.MaxSpeed, otherRequest.MaxSpeed) : 1f;
                    line.Point = request.Agent.Velocity + correction * weight;
                    lines.Add(line);
                }
                if (speedLimit < preferredSpeed && preferredSpeed > .000001f)
                {
                    adjustedPreferred *= speedLimit / preferredSpeed;
                    currentMinSpeed = 0;
                }
                if (overlapping) currentMinSpeed = 0;

                Results[index] = HumanOrcaMath.Solve(ref lines, adjustedPreferred, request.MaxSpeed, wallCount, currentMinSpeed);
            }
        }
    }
}
