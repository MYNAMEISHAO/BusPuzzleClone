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
            // Reject candidates outside the existing top K before walking the sorted list.
            if (count == limit)
            {
                var farthest = points[request.Start + count - 1];
                float farthestDistance = math.distancesq(farthest.Position, request.Agent.Position);
                if (distance > farthestDistance || (distance == farthestDistance && agent.Id >= farthest.Id)) return;
            }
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

        private void PrepareGridPairWeights()
        {
#if ENABLE_PROFILER
            using var marker = PairMarker.Auto();
#endif

            neighbourSlots.Clear();
            for (int i = 0; i < pending.Count; i++)
            {
                var request = requests[i];
                for (int n = 0; n < request.Count; n++)
                {
                    int slot = request.Start + n;
                    pairWeights[slot] = 1f;
                    neighbourSlots[PairKey(i, points[slot].SnapshotIndex)] = slot;
                }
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
                    if (!neighbourSlots.TryGetValue(PairKey(otherIndex, i), out int slotB)) continue;
                    float weight = CalculateGridWeight(i, otherIndex, a, b);
                    pairWeights[slotA] = weight;
                    pairWeights[slotB] = 1f - weight;
                }
            }
        }

        private static ulong PairKey(int from, int to) => ((ulong)(uint)from << 32) | (uint)to;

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
            float jumpDistance = context.Human.BoardingJumpDistance;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(jumpDistance, jumpDistance + context.Sensor.AgentRadius * 4f, distance));
        }

    }
}
