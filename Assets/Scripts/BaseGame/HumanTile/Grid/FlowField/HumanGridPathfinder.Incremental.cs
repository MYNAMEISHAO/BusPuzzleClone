using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanGridPathfinder
    {
        // Only deletions of Human walls reach this path. Additions/static changes rebuild above.
        private void UpdateOpenedCells()
        {
            if (openedCells.Count == 0) return;
#if ENABLE_PROFILER
            using var measure = RelaxMarker.Auto();
#endif
            int width = reachableBounds.width;
            foreach (var cell in openedCells)
                if (reachableBounds.Contains(cell)) walkability[FlatIndex(cell)] = (byte)(grid.IsWalkable(cell, null) ? 2 : 1);

            int cellCount = reachableBounds.width * reachableBounds.height;
            int workLimit = Mathf.Max(64, cellCount / 2);
            foreach (var pair in reachableByGoal)
            {
                var field = pair.Value;
                if (openedCells.Count >= Mathf.Max(32, cellCount / 4))
                {
                    BuildField(pair.Key, field);
                    continue;
                }
                int work = 0;
                relaxHead = relaxTail = relaxCount = 0;
                // Seed from reachable predecessors. Other newly opened cells will be reached by propagation.
                foreach (var cell in openedCells)
                {
                    if (!reachableBounds.Contains(cell)) continue;
                    int index = FlatIndex(cell);
                    if (walkability[index] != 2) continue;
                    int best = field.Has(index) ? field.Distances[index] : int.MaxValue;
                    for (int d = 0; d < Directions.Length; d++)
                    {
                        Vector2Int previous = cell - Directions[d];
                        if (!field.TryGetValue(previous, out int cost)) continue;
                        if (cost + 1 < best && CanCrossEdge(FlatIndex(previous), previous, d)) best = cost + 1;
                    }
                    if (best == int.MaxValue) continue;
                    field.Set(index, best);
                    EnqueueRelaxation(index);
                }
                while (relaxCount > 0)
                {
                    // Stop repeated relaxation work and finish with one complete BFS.
                    if (++work > workLimit)
                    {
                        System.Array.Clear(queued, 0, queued.Length);
                        relaxCount = 0;
                        BuildField(pair.Key, field);
                        break;
                    }
                    int current = frontier[relaxHead];
                    relaxHead = (relaxHead + 1) % frontier.Length;
                    relaxCount--;
                    queued[current] = false;
                    Vector2Int cell = new Vector2Int(current % width + reachableBounds.xMin, current / width + reachableBounds.yMin);
                    int cost = field.Distances[current] + 1;
                    for (int d = 0; d < Directions.Length; d++)
                    {
                        Vector2Int nextCell = cell + Directions[d];
                        if (!reachableBounds.Contains(nextCell)) continue;
                        int next = FlatIndex(nextCell);
                        if (field.Has(next) && field.Distances[next] <= cost) continue;
                        if (walkability[next] == 0) walkability[next] = (byte)(grid.IsWalkable(nextCell, null) ? 2 : 1);
                        if (walkability[next] != 2 || !CanCrossEdge(current, cell, d)) continue;
                        field.Set(next, cost);
                        EnqueueRelaxation(next);
                    }
                }
            }
            openedCells.Clear();
        }

        private void EnqueueRelaxation(int index)
        {
            if (queued[index]) return;
            queued[index] = true;
            frontier[relaxTail] = index;
            relaxTail = (relaxTail + 1) % frontier.Length;
            relaxCount++;
        }

    }
}
