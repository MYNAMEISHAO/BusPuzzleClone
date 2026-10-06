using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    // Runs after TileHuman.FixedUpdate has submitted all scans for this physics step.
    [DefaultExecutionOrder(50)]
    public sealed class HumanAvoidanceJobs : MonoBehaviour
    {
        internal struct Neighbour { public float3 Position; public int Id; }
        internal struct Request
        {
            public float3 Origin, Heading, Desired;
            public float SeparationRadius, CrowdDistance, CrowdRadius, MaxAngle;
            public int Id, Start, Count, SampleStart, SampleCount;
        }
        internal struct Result { public float3 Separation, Side; }
        private struct Pending { public HumanLocalMovement Movement; public int Version; }

        private static HumanAvoidanceJobs instance;
        private readonly List<Request> requests = new List<Request>(128);
        private readonly List<Neighbour> neighbours = new List<Neighbour>(1024);
        private readonly List<Pending> pending = new List<Pending>(128);
        private NativeArray<Request> input;
        private NativeArray<Neighbour> points;
        private NativeArray<Result> output;
        private NativeArray<float> crowd;
        private int sampleCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        internal static void EnsureCreated()
        {
            if (instance == null)
                instance = new GameObject("Human Avoidance Jobs").AddComponent<HumanAvoidanceJobs>();
        }

        internal static void Enqueue(HumanLocalMovement movement, int version,
            HumanMovementContext context, Vector3 desired, Vector3 heading, bool searchDirections,
            List<HumanNeighbourGrid.Neighbour> nearby)
        {
            EnsureCreated();
            var batch = instance;
            int start = batch.neighbours.Count;
            foreach (var entry in nearby)
            {
                var human = entry.Human;
                if (human == null || human == context.Human || !human.isActiveAndEnabled
                    || human.HasBoarded || human.IsBoarding || human.CurrentState != human.RunState) continue;
                batch.neighbours.Add(new Neighbour { Position = entry.Position, Id = human.GetInstanceID() });
            }
            int samples = searchDirections ? Mathf.Max(5, context.Steering.sampleCount) : 0;
            batch.requests.Add(new Request
            {
                Origin = context.Transform.position, Heading = heading, Desired = desired,
                Id = context.Human.GetInstanceID(), Start = start, Count = batch.neighbours.Count - start,
                SampleStart = batch.sampleCount, SampleCount = samples,
                SeparationRadius = Mathf.Max(.01f, context.Sensor.separationRadius),
                CrowdDistance = context.Sensor.crowdProbeDistance, CrowdRadius = context.Sensor.crowdProbeRadius,
                MaxAngle = context.Steering.maxAngle
            });
            batch.sampleCount += samples;
            batch.pending.Add(new Pending { Movement = movement, Version = version });
        }

        private static void EnsureCapacity<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }

        private void FixedUpdate()
        {
            if (requests.Count == 0) return;
            EnsureCapacity(ref input, requests.Count);
            EnsureCapacity(ref output, requests.Count);
            EnsureCapacity(ref points, neighbours.Count);
            EnsureCapacity(ref crowd, sampleCount);
            for (int i = 0; i < requests.Count; i++) input[i] = requests[i];
            for (int i = 0; i < neighbours.Count; i++) points[i] = neighbours[i];
            try
            {
                // One schedule/complete pair for the entire batch, never one per Human.
                new CrowdJob { Requests = input, Neighbours = points, Results = output, Crowd = crowd }
                    .Schedule(requests.Count, 8).Complete();
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i];
                    if (item.Movement == null) continue;
                    item.Movement.FinishAvoidanceScan(item.Version, output[i], crowd,
                        requests[i].SampleStart, requests[i].SampleCount);
                }
            }
            finally
            {
                foreach (var item in pending)
                    if (item.Movement != null) item.Movement.CancelPendingScan(item.Version);
                ClearBatch();
            }
        }

        private void ClearBatch()
        {
            requests.Clear(); neighbours.Clear(); pending.Clear(); sampleCount = 0;
        }

        private void OnDisable()
        {
            foreach (var item in pending)
                if (item.Movement != null) item.Movement.CancelPendingScan(item.Version);
            ClearBatch();
            if (input.IsCreated) input.Dispose();
            if (points.IsCreated) points.Dispose();
            if (output.IsCreated) output.Dispose();
            if (crowd.IsCreated) crowd.Dispose();
            if (instance == this) instance = null;
        }

        [BurstCompile]
        internal struct CrowdJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Request> Requests;
            [ReadOnly] public NativeArray<Neighbour> Neighbours;
            [WriteOnly] public NativeArray<Result> Results;
            // Each request owns a disjoint [SampleStart, SampleStart + SampleCount) range.
            [NativeDisableParallelForRestriction] public NativeArray<float> Crowd;

            public void Execute(int index)
            {
                Request request = Requests[index];
                float3 right = math.normalizesafe(math.cross(new float3(0, 1, 0), request.Heading));
                float3 separation = float3.zero;
                float force = 0;
                for (int j = 0; j < request.Count; j++)
                {
                    Neighbour other = Neighbours[request.Start + j];
                    float3 away = request.Origin - other.Position;
                    away.y = 0;
                    float distance = math.length(away);
                    if (distance >= request.SeparationRadius) continue;
                    float weight = 1f - distance / request.SeparationRadius;
                    if (distance > .001f) separation += away / distance * weight;
                    float side = math.dot(away, right);
                    if (math.abs(side) < .001f)
                    {
                        float canonical = right.x < 0 || (math.abs(right.x) < .001f && right.z < 0) ? -1f : 1f;
                        side = (request.Id < other.Id ? -1f : 1f) * canonical;
                    }
                    force += math.sign(side) * weight;
                }
                float length = math.length(separation);
                Results[index] = new Result
                {
                    Separation = length > 1 ? separation / length : separation,
                    Side = right * math.clamp(force, -1f, 1f)
                };
                for (int i = 0; i < request.SampleCount; i++)
                {
                    float angle = i == 0 ? 0 : ((i + 1) / 2) * request.MaxAngle / (request.SampleCount / 2)
                        * (i % 2 == 1 ? 1f : -1f);
                    float3 direction = math.mul(quaternion.RotateY(math.radians(angle)), request.Desired);
                    float3 center = request.Origin + direction * request.CrowdDistance;
                    int count = 0;
                    for (int j = 0; j < request.Count; j++)
                    {
                        float3 delta = Neighbours[request.Start + j].Position - center;
                        delta.y = 0;
                        if (math.lengthsq(delta) <= request.CrowdRadius * request.CrowdRadius) count++;
                    }
                    Crowd[request.SampleStart + i] = 1f / (1f + count);
                }
            }
        }
    }
}
