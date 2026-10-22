using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanAvoidanceJobs : MonoBehaviour
    {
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

                for (int i = 0; i < request.Count; i++)
                {
                    int slot = request.Start + i;
                    var other = Neighbours[slot];
                    float combinedRadius = request.Agent.Radius + other.Radius;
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

                Results[index] = HumanOrcaMath.Solve(ref lines, preferred, request.MaxSpeed, wallCount, minSpeed);
            }
        }

    }
}
