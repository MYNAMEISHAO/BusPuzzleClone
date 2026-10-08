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
            if (requests.IsCreated) requests.Dispose();
            if (points.IsCreated) points.Dispose();
            if (results.IsCreated) results.Dispose();
            if (instance == this) instance = null;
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
                var lines = request.Walls;
                int wallCount = lines.Length;

                float2 adjustedPreferred = request.Preferred;
                float currentMinSpeed = wallCount > 0 ? 0f : request.MinSpeed;
                float preferredSpeed = math.length(adjustedPreferred);
                float speedLimit = preferredSpeed;
                bool overlapping = false;
                for (int i = 0; i < request.Count; i++)
                {
                    var other = Neighbours[request.Start + i];
                    speedLimit = math.min(speedLimit, HumanOrcaMath.FollowingSpeed(request.Agent, other, request.Preferred, request.Horizon));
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
                    float weight = reciprocal ? HumanOrcaMath.Responsibility(request.Agent, other, correction,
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
