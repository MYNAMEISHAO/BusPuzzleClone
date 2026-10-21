using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
namespace BusPuzzle3D
{
    internal sealed partial class HumanCongestionRoute
    {
        internal void Begin(HumanNavigationGrid navigationGrid, TileHuman owner, int id, Vector3 from, Vector3 destination, Vector3 blockedStep, float agentRadius, float travelSpeed, float lookAhead, IReadOnlyList<HumanOrcaMath.Agent> agents, IReadOnlyList<Reservation> reserved, float now)
        {
#if ENABLE_PROFILER
            using var marker = BeginMarker.Auto();
#endif
            Reset();
            grid = navigationGrid;
            human = owner;
            selfId = id;
            origin = from;
            target = destination;
            radius = agentRadius;
            speed = Mathf.Max(.1f, travelSpeed);
            horizon = Mathf.Max(.1f, lookAhead);
            capturedAt = now;
            start = grid.WorldToCell(from);
            goal = grid.WorldToCell(destination);
            blocked = grid.WorldToCell(blockedStep);
            version = grid.Version;
            bounds = grid.Bounds;

            if (blocked == goal)
            {
                Status = State.NoAlternative;
                return;
            }

            directionOffset = (int)(math.hash(new uint2((uint)id, 91u)) & 7u);
            for (int i = 0; i < agents.Count; i++) crowd.Add(agents[i]);
            for (int i = 0; i < reserved.Count; i++) reservations.Add(reserved[i]);
            crowdIndex.Build(crowd, horizon);
            costs[start] = 0f;
            Push(new Node { Cell = start, Cost = 0f, Score = Distance(origin, target) });
            Status = State.Searching;
        }

        internal void Advance(ref int budget, int slice = 16)
        {
#if ENABLE_PROFILER
            using var marker = AdvanceMarker.Auto();
#endif
            while (Status == State.Searching && budget > 0 && slice-- > 0)
            {
                if (heap.Count == 0)
                {
                    Status = State.NoAlternative;
                    return;
                }

                budget--;
                Node node = Pop();
                if (closed.Contains(node.Cell) || node.Cost > costs[node.Cell] + .00001f) continue;
                closed.Add(node.Cell);
                Vector3 from = node.Cell == start ? origin : grid.CellWorld(node.Cell, origin.y);

                if (node.Cell == goal && grid.CanTraverseRadius(from, target, human, radius))
                {
                    BuildPath();
                    return;
                }

                // Hết dung lượng chưa chứng minh rằng không tồn tại đường khác.
                if (costs.Count >= 8192)
                {
                    Status = State.Deferred;
                    return;
                }

                for (int k = 0; k < Directions.Length; k++)
                {
                    Vector2Int next = node.Cell + Directions[(k + directionOffset) & 7];
                    if (next == blocked || closed.Contains(next) || !grid.IsWalkable(next, human)) continue;
                    Vector3 point = grid.CellWorld(next, origin.y);
                    float cost = node.Cost + Distance(from, point);
                    if (costs.TryGetValue(next, out float old) && old <= cost + .00001f) continue;
                    if (!grid.CanTraverseRadius(from, point, human, radius)) continue;
                    if (SearchOccupied(point, cost / speed)) continue;
                    costs[next] = cost;
                    parents[next] = node.Cell;
                    Push(new Node { Cell = next, Cost = cost, Score = cost + Distance(point, target) });
                }
            }
        }

        private void BuildPath()
        {
            Vector2Int cell = goal;
            path.Add(target);

            while (cell != start)
            {
                path.Add(grid.CellWorld(cell, origin.y));
                cell = parents[cell];
            }

            path.Reverse();
            Status = State.Detour;
        }

        internal bool TryWaypoint(Vector3 position, out Vector3 waypoint)
        {
            waypoint = position;
            if (Status != State.Detour) return false;
            float threshold = Mathf.Max(.02f, grid.WorldCellSize * .15f);
            while (pathIndex < path.Count && Distance(position, path[pathIndex]) <= threshold) pathIndex++;

            if (pathIndex >= path.Count)
            {
                Reset();
                return false;
            }

            if (!grid.CanTraverseRadius(position, path[pathIndex], human, radius))
            {
                Status = State.Deferred;
                return false;
            }

            waypoint = path[pathIndex];
            return true;
        }

        private static float Distance(Vector3 a, Vector3 b) => HumanMovementMath.FlatDistance(a, b);

        private void Push(Node node)
        {
            int index = heap.Count;
            heap.Add(node);

            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (heap[parent].Score <= node.Score) break;
                heap[index] = heap[parent];
                index = parent;
            }

            heap[index] = node;
        }

        private Node Pop()
        {
            Node first = heap[0];
            Node last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return first;
            int index = 0;

            while (index * 2 + 1 < heap.Count)
            {
                int child = index * 2 + 1;
                if (child + 1 < heap.Count && heap[child + 1].Score < heap[child].Score) child++;
                if (last.Score <= heap[child].Score) break;
                heap[index] = heap[child];
                index = child;
            }

            heap[index] = last;
            return first;
        }

    }
}
