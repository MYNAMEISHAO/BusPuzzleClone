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
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i]; var c = item.Context;
                    var origin = c.Transform.position;
                    int mask = c.Sensor.humanMask.value;
                    if (mask == 0) mask = ~0;
                    HumanNeighbourGrid.Collect(origin, c.Sensor.NeighbourDistance, mask, neighbours);
                    // Partial insertion selection: bounded nearest set, deterministic ties.
                    int start = i * 32, count = 0, limit = Mathf.Clamp(c.Steering.maxNeighbours, 1, 32);
                    foreach (var other in neighbours)
                    {
                        if (other.Id == c.HumanId) continue;
                        var agent = new HumanOrcaMath.Agent { Position = Flat(other.Position), Velocity = Flat(other.Velocity),
                            Radius = other.Radius, Id = other.Id };
                        float distance = math.distancesq(agent.Position, Flat(origin));
                        int at = count;
                        while (at > 0)
                        {
                            var previous = points[start + at - 1];
                            float previousDistance = math.distancesq(previous.Position, Flat(origin));
                            if (previousDistance < distance || (previousDistance == distance && previous.Id < agent.Id)) break;
                            at--;
                        }
                        if (at >= limit) continue;
                        for (int j = Mathf.Min(count, limit - 1); j > at; j--) points[start + j] = points[start + j - 1];
                        points[start + at] = agent;
                        count = Mathf.Min(count + 1, limit);
                    }
                    var walls = c.Sensor.CollectWallConstraints(item.DeltaTime);
                    for (int j = 0; j < walls.Length; j++)
                    {
                        if (HumanOrcaMath.Det(walls[j].Direction, walls[j].Point - Flat(item.Preferred)) <= .0001f) continue;
                        c.PathGuide.ReportBlockedStep();
                        break;
                    }
                    requests[i] = new Request
                    {
                        Agent = new HumanOrcaMath.Agent
                        {
                            Position = Flat(origin),
                            Velocity = Flat(c.Motor.Velocity),
                            Radius = c.Sensor.AgentRadius,
                            Id = c.HumanId,
                            IsNearWall = walls.Length > 0
                        },
                        Preferred = Flat(item.Preferred),
                        Horizon = Mathf.Max(.05f, c.Steering.timeHorizon),
                        DeltaTime = item.DeltaTime,
                        MaxSpeed = Mathf.Max(.1f, c.Motor.maxSpeed),
                        Start = start,
                        Count = count,
                        MinSpeed = Mathf.Min(Mathf.Clamp(c.Motor.minSpeed, 0f, c.Motor.maxSpeed), item.Preferred.magnitude),
                        OverlapRecoveryTime = Mathf.Max(.01f, c.Steering.overlapRecoveryTime), // <--- Gán giá trị mới
                        MaxOverlapRecoverySpeed = c.Steering.maxOverlapRecoverySpeed,          // <--- Gán giá trị mới
                        Walls = walls
                    };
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
            finally { handle.Complete(); pending.Clear(); }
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
                float currentMinSpeed = request.MinSpeed;
                float prefSpeedSq = math.lengthsq(adjustedPreferred);

                // [BÁM ĐUÔI - FIX ĐẨY NHAU]: Giảm tốc độ thay vì tìm cách vượt ngang
                if (prefSpeedSq > 0.0001f)
                {
                    float prefSpeed = math.sqrt(prefSpeedSq);
                    float2 prefDir = adjustedPreferred / prefSpeed;
                    float speedLimit = request.MaxSpeed;

                    for (int i = 0; i < request.Count; i++)
                    {
                        var other = Neighbours[request.Start + i];
                        float2 toOther = other.Position - request.Agent.Position;
                        float distSq = math.lengthsq(toOther);
                        float combinedRadius = request.Agent.Radius + other.Radius;

                        // Chỉ quét người đi phía trước trong khoảng cách gần
                        float lookAhead = combinedRadius * 3.0f;
                        if (distSq > lookAhead * lookAhead || distSq <= 0.00001f) continue;

                        float dist = math.sqrt(distSq);
                        float2 dirToOther = toOther / dist;

                        // Nằm trong góc nón phía trước mặt
                        if (math.dot(prefDir, dirToOther) > 0.707f)
                        {
                            float otherSpeed = math.length(other.Velocity);
                            float gap = math.max(0f, dist - combinedRadius);
                            float allowed = otherSpeed + (gap / (request.Horizon * 1.2f));
                            speedLimit = math.min(speedLimit, allowed);
                        }
                    }

                    // Áp dụng giới hạn tốc độ và giảm minSpeed
                    if (prefSpeed > speedLimit)
                    {
                        adjustedPreferred = prefDir * math.max(0f, speedLimit);
                        currentMinSpeed = math.min(currentMinSpeed, speedLimit);
                    }
                }

                // Chạy ORCA
                for (int i = 0; i < request.Count; i++)
                    lines.Add(HumanOrcaMath.Constraint(request.Agent, Neighbours[request.Start + i], request.Horizon, request.DeltaTime, request.OverlapRecoveryTime, request.MaxOverlapRecoverySpeed));

                Results[index] = HumanOrcaMath.Solve(ref lines, adjustedPreferred, request.MaxSpeed, wallCount, currentMinSpeed);
            }
        }
    }
}
