using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanGridPathfinder
    {
        // Kiểm tra xem đám đông có đường ra không (Giữ nguyên logic cũ)
        public bool HasAnyExit(TileHuman[,] humans, int color, Vector3 target)
        {
            exitCandidates.Clear();
            foreach (TileHuman human in humans)
            {
                if (human == null ||
                    !human.CanDispatch ||
                    human.color != color)
                {
                    continue;
                }
                exitCandidates.Add(human);
                grid.Include(human.transform.position);
            }
            if (exitCandidates.Count == 0)
                return false;
            grid.Include(target);
            foreach (TileHuman human in exitCandidates)
            {
                // Dùng cùng phép kiểm tra đường với dispatch,
                // tránh coi ô bên kia tường là lối thoát hợp lệ.
                if (TryGetFlowTarget(
                        human,
                        human.transform.position,
                        target,
                        out _))
                {
                    return true;
                }
            }
            return false;
        }

        internal void SynchronizeChanges()
        {
            if (reachableBlockingVersion != grid.BlockingVersion || !reachableBounds.Equals(grid.Bounds))
            {
                RecycleReachable();
                openedCells.Clear();
                reachableVersion = grid.Version;
                reachableBlockingVersion = grid.BlockingVersion;
                reachableBounds = grid.Bounds;
                int count = checked(reachableBounds.width * reachableBounds.height);
                if (frontier.Length < count)
                {
                    frontier = new int[count];
                    queued = new bool[count];
                    walkability = new byte[count];
                    edges = new byte[count];
                }
                else
                {
                    System.Array.Clear(walkability, 0, count);
                    System.Array.Clear(edges, 0, count);
                }
            }
            else if (reachableVersion != grid.Version)
            {
                UpdateOpenedCells();
                reachableVersion = grid.Version;
            }
        }

        private IntegrationField GetIntegrationField(Vector2Int goal)
        {
            SynchronizeChanges();
            if (reachableByGoal.TryGetValue(goal, out IntegrationField reachable)) return reachable;
            if (reachableByGoal.Count >= 256) RecycleReachable();
            reachable = spareReachable.Count > 0 ? spareReachable.Pop() : new IntegrationField();
            BuildField(goal, reachable);
            if (reachableBounds.Contains(goal)) reachableByGoal.Add(goal, reachable);
            return reachable;
        }

        private void BuildField(Vector2Int goal, IntegrationField reachable)
        {
#if ENABLE_PROFILER
            using var measure = FieldMarker.Auto();
#endif
            reachable.Reset(reachableBounds);
            // Queries normally Include(goal) first. Preserve the empty-field fallback outside bounds.
            if (!reachableBounds.Contains(goal)) return;
            int width = reachableBounds.width, height = reachableBounds.height;
            int goalIndex = (goal.y - reachableBounds.yMin) * width + goal.x - reachableBounds.xMin;
            int head = 0, tail = 0;
            reachable.Set(goalIndex, 0);
            frontier[tail++] = goalIndex;
            while (head < tail)
            {
                int current = frontier[head++];
                int x = current % width, y = current / width;
                Vector2Int cell = new Vector2Int(x + reachableBounds.xMin, y + reachableBounds.yMin);
                int cost = reachable.Distances[current] + 1;
                for (int direction = 0; direction < Directions.Length; direction++)
                {
                    Vector2Int delta = Directions[direction];
                    int nx = x + delta.x, ny = y + delta.y;
                    if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                    int next = ny * width + nx;
                    if (reachable.Has(next)) continue;
                    if (walkability[next] == 0) walkability[next] = (byte)(grid.IsWalkable(cell + delta, null) ? 2 : 1);
                    if (walkability[next] != 2) continue;
                    // Low bits cache allowed edges; high bits record which edges have been tested.
                    int bit = 1 << direction, tested = bit << 4;
                    if ((edges[current] & tested) == 0)
                        edges[current] |= (byte)(tested | (grid.FastCanCrossStaticEdge(cell, delta) ? bit : 0));
                    if ((edges[current] & bit) == 0) continue;
                    reachable.Set(next, cost);
                    frontier[tail++] = next;
                }
            }
        }

        private int FlatIndex(Vector2Int cell) => (cell.y - reachableBounds.yMin) * reachableBounds.width + cell.x - reachableBounds.xMin;

        private bool CanCrossEdge(int index, Vector2Int cell, int direction)
        {
            int bit = 1 << direction, tested = bit << 4;
            if ((edges[index] & tested) == 0) edges[index] |= (byte)(tested | (grid.FastCanCrossStaticEdge(cell, Directions[direction]) ? bit : 0));
            return (edges[index] & bit) != 0;
        }

    }
}
