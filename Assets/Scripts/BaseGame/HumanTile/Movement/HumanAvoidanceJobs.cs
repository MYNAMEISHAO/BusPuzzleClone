using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    // HumanUpdateManager processes the batch after all simulation ticks, before visual sampling.
    public sealed class HumanAvoidanceJobs : MonoBehaviour
    {
        internal struct Neighbour { public float3 Position; public int Id; }
        internal struct Request
        {
            public float3 Origin, Heading, Desired;
            public float SeparationRadius, CrowdDistance, CrowdRadius, MaxAngle, PushDistance;
            public int Id, Start, Count, SampleStart, SampleCount;
        }
        internal struct Result { public float3 Separation, Side, Push; }
        private struct Pending { public HumanLocalMovement Movement; public int Version; public SpherecastCommand ForwardCommand; }

        private static HumanAvoidanceJobs instance;
        private static readonly Unity.Profiling.ProfilerMarker BatchMarker = new Unity.Profiling.ProfilerMarker("Human.Avoidance.Batch");
        private readonly List<Request> requests = new List<Request>(128);
        private readonly List<Neighbour> neighbours = new List<Neighbour>(1024);
        private readonly Dictionary<int, int> pointById = new Dictionary<int, int>();
        private readonly List<int> neighbourIndices = new List<int>(1024);
        private readonly List<Pending> pending = new List<Pending>(128);
        private NativeArray<Request> input;
        private NativeArray<Neighbour> points;
        private NativeArray<int> indices;
        private NativeArray<Result> output;
        private NativeArray<float> crowd;
        private NativeArray<SpherecastCommand> forwardCommands;
        private NativeArray<RaycastHit> forwardHits;
        private int sampleCount;
        private readonly HumanPhysicsBatch directionProbes = new HumanPhysicsBatch();
        private readonly HumanPhysicsBatch sideProbes = new HumanPhysicsBatch();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        internal static void EnsureCreated()
        {
            if (instance == null)
                instance = new GameObject("Human Avoidance Jobs").AddComponent<HumanAvoidanceJobs>();
        }

        internal static void Enqueue(HumanLocalMovement movement, int version,
            HumanMovementContext context, Vector3 desired, Vector3 heading,
            List<HumanNeighbourGrid.Neighbour> nearby)
        {
            EnsureCreated();
            var batch = instance;
            int start = batch.neighbourIndices.Count;
            Vector3 origin = context.Transform.position;
            foreach (var entry in nearby)
            {
                var human = entry.Human;
                // Use the same snapshot for both sides of a contact.
                if (human == context.Human) origin = entry.Position;
                // Eligibility and ID were captured once by the shared snapshot.
                if (human == context.Human) continue;
                if (!batch.pointById.TryGetValue(entry.Id, out int pointIndex))
                {
                    pointIndex = batch.neighbours.Count;
                    batch.pointById.Add(entry.Id, pointIndex);
                    batch.neighbours.Add(new Neighbour { Position = entry.Position, Id = entry.Id });
                }
                batch.neighbourIndices.Add(pointIndex);
            }
            // Forward visibility arrives with the physics batch. Prepare numeric
            // crowd scores in parallel so either branch can consume them immediately.
            int samples = Mathf.Max(5, context.Steering.sampleCount);
            batch.requests.Add(new Request
            {
                Origin = origin, Heading = heading, Desired = desired,
                Id = context.HumanId, Start = start, Count = batch.neighbourIndices.Count - start,
                SampleStart = batch.sampleCount, SampleCount = samples,
                SeparationRadius = Mathf.Max(.01f, context.Sensor.ScaledSeparationRadius),
                CrowdDistance = context.Sensor.ScaledCrowdProbeDistance, CrowdRadius = context.Sensor.ScaledCrowdProbeRadius,
                MaxAngle = context.Steering.maxAngle,
                PushDistance = context.Motor.pushStrength > 0f && context.Motor.maxPushSpeed > 0f
                    ? Mathf.Max(0f, context.Sensor.ScaledPushDistance) : 0f
            });
            batch.sampleCount += samples;
            batch.pending.Add(new Pending { Movement = movement, Version = version,
                ForwardCommand = movement.CreateForwardCommand() });
        }

        private static void EnsureCapacity<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }

        internal static void ProcessPending()
        {
            if (instance != null && instance.isActiveAndEnabled) instance.ProcessBatch();
        }

        private void ProcessBatch()
        {
            if (requests.Count == 0) return;
            using var measure = BatchMarker.Auto();
            EnsureCapacity(ref input, requests.Count);
            EnsureCapacity(ref output, requests.Count);
            EnsureCapacity(ref points, neighbours.Count);
            EnsureCapacity(ref indices, neighbourIndices.Count);
            EnsureCapacity(ref crowd, sampleCount);
            EnsureCapacity(ref forwardCommands, requests.Count);
            EnsureCapacity(ref forwardHits, requests.Count);
            for (int i = 0; i < pending.Count; i++)
                forwardCommands[i] = pending[i].ForwardCommand;
            JobHandle physicsHandle = default;
            JobHandle crowdHandle = default;
            try
            {
                // These characters move Transform objects directly. Synchronize once
                // for the batch so queries see the current collider positions/layers.
                Physics.SyncTransforms();
                physicsHandle = SpherecastCommand.ScheduleBatch(forwardCommands.GetSubArray(0, requests.Count),
                    forwardHits.GetSubArray(0, requests.Count), 16, 1);
                JobHandle.ScheduleBatchedJobs();
                // Useful main-thread work while the physics queries run. Complete
                // before applying movement or allowing the next physics simulation.
                for (int i = 0; i < requests.Count; i++) input[i] = requests[i];
                for (int i = 0; i < neighbours.Count; i++) points[i] = neighbours[i];
                for (int i = 0; i < neighbourIndices.Count; i++) indices[i] = neighbourIndices[i];
                crowdHandle = new CrowdJob { Requests = input, Neighbours = points, Indices = indices, Results = output, Crowd = crowd }
                    .Schedule(requests.Count, 8);
                JobHandle.CombineDependencies(physicsHandle, crowdHandle).Complete();
                directionProbes.Clear();
                sideProbes.Clear();
                for (int i = 0; i < pending.Count; i++)
                {
                    var item = pending[i];
                    if (item.Movement == null) continue;
                    item.Movement.PrepareDirectionProbes(item.Version, output[i], crowd,
                        requests[i].SampleStart, requests[i].SampleCount, forwardHits[i], directionProbes);
                }
                directionProbes.Run();
                foreach (var item in pending)
                    if (item.Movement != null) item.Movement.PrepareSideProbes(item.Version, directionProbes, sideProbes);
                sideProbes.Run();
                foreach (var item in pending)
                    if (item.Movement != null) item.Movement.FinishAvoidanceScan(item.Version, sideProbes);
            }
            finally
            {
                physicsHandle.Complete();
                crowdHandle.Complete();
                foreach (var item in pending)
                    if (item.Movement != null) item.Movement.CancelPendingScan(item.Version);
                ClearBatch();
            }
        }

        private void ClearBatch()
        {
            requests.Clear(); neighbours.Clear(); pending.Clear(); sampleCount = 0;
            neighbourIndices.Clear(); pointById.Clear();
            directionProbes.Clear(); sideProbes.Clear();
        }

        private void OnDisable()
        {
            foreach (var item in pending)
                if (item.Movement != null) item.Movement.CancelPendingScan(item.Version);
            ClearBatch();
            if (input.IsCreated) input.Dispose();
            if (points.IsCreated) points.Dispose();
            if (indices.IsCreated) indices.Dispose();
            if (output.IsCreated) output.Dispose();
            if (crowd.IsCreated) crowd.Dispose();
            if (forwardCommands.IsCreated) forwardCommands.Dispose();
            if (forwardHits.IsCreated) forwardHits.Dispose();
            directionProbes.Dispose(); sideProbes.Dispose();
            if (instance == this) instance = null;
        }

        [BurstCompile]
        internal struct CrowdJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Request> Requests;
            [ReadOnly] public NativeArray<Neighbour> Neighbours;
            [ReadOnly] public NativeArray<int> Indices;
            [WriteOnly] public NativeArray<Result> Results;
            // Each request owns a disjoint [SampleStart, SampleStart + SampleCount) range.
            [NativeDisableParallelForRestriction] public NativeArray<float> Crowd;

            public void Execute(int index)
            {
                Request request = Requests[index];
                float3 right = math.normalizesafe(math.cross(new float3(0, 1, 0), request.Heading));
                float3 separation = float3.zero;
                float3 push = float3.zero;
                float force = 0;
                for (int j = 0; j < request.Count; j++)
                {
                    Neighbour other = Neighbours[Indices[request.Start + j]];
                    float3 away = request.Origin - other.Position;
                    away.y = 0;
                    float distance = math.length(away);
                    // Share the neighbour loop and distance with avoidance. Each runner
                    // takes half the penetration; coincident pairs get opposite directions.
                    if (distance < request.PushDistance)
                    {
                        float3 normal = distance > .001f ? away / distance
                            : new float3(request.Id < other.Id ? -1f : 1f, 0f, 0f);
                        push += normal * ((request.PushDistance - distance) * .5f);
                    }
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
                    Side = right * math.clamp(force, -1f, 1f),
                    // Bound dense-crowd corrections rather than growing with crowd size.
                    Push = math.normalizesafe(push) * math.min(math.length(push), request.PushDistance * .5f)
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
                        float3 delta = Neighbours[Indices[request.Start + j]].Position - center;
                        delta.y = 0;
                        if (math.lengthsq(delta) <= request.CrowdRadius * request.CrowdRadius) count++;
                    }
                    Crowd[request.SampleStart + i] = 1f / (1f + count);
                }
            }
        }
    }
}
