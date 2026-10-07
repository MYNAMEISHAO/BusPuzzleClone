using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private static readonly Unity.Profiling.ProfilerMarker FieldMarker = new Unity.Profiling.ProfilerMarker("Human.Path.SharedDistanceField");
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
        private readonly HumanNavigationGrid grid;
        private readonly SortedSet<(int score, int heuristic, int x, int y)> open = new SortedSet<(int, int, int, int)>();
        private readonly Dictionary<Vector2Int, int> costs = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
        private readonly Dictionary<Vector2Int, Dictionary<Vector2Int, int>> reachableByGoal
            = new Dictionary<Vector2Int, Dictionary<Vector2Int, int>>();
        private readonly Stack<Dictionary<Vector2Int, int>> spareReachable = new Stack<Dictionary<Vector2Int, int>>();
        private readonly Stack<List<Vector2Int>> sparePaths = new Stack<List<Vector2Int>>();
        private readonly List<Vector2Int> fallbackPath = new List<Vector2Int>();
        private int reachableVersion = -1;
        private RectInt reachableBounds;
        // Include the human because its own occupied cell is walkable only for itself.
        private readonly Dictionary<(TileHuman human, Vector2Int start, Vector2Int goal), List<Vector2Int>> pathCache
            = new Dictionary<(TileHuman, Vector2Int, Vector2Int), List<Vector2Int>>();
        private int cachedVersion = -1;
        private RectInt cachedBounds;
        private const int MaxCachedPaths = 256;

        public HumanGridPathfinder(HumanNavigationGrid grid)
        {
            this.grid = grid;
        }

        private readonly Queue<Vector2Int> exitFrontier = new Queue<Vector2Int>();
        private readonly List<TileHuman> exitCandidates = new List<TileHuman>();

        // One reverse flood checks all matching humans, instead of an A* per human.
        public bool HasAnyExit(TileHuman[,] humans, int color, Vector3 target)
        {
            exitCandidates.Clear();
            foreach (TileHuman human in humans)
            {
                if (human == null || !human.CanDispatch || human.color != color) continue;
                exitCandidates.Add(human);
                grid.Include(human.transform.position);
            }
            if (exitCandidates.Count == 0) return false;
            grid.Include(target);
            Vector2Int goal = grid.WorldToCell(target);
            var reachable = grid.IsWalkable(goal, null) ? GetReachableCells(goal) : null;
            foreach (TileHuman human in exitCandidates)
            {
                Vector2Int start = grid.WorldToCell(human.transform.position);
                if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) continue;
                if (start == goal || (reachable != null && reachable.ContainsKey(start))) return true;
                // A human may leave its own occupied cell, but not cross another human.
                foreach (Vector2Int direction in Directions)
                {
                    if (reachable != null && reachable.ContainsKey(start + direction)) return true;
                }
            }
            return false;
        }

        public bool HasPath(TileHuman human, Vector3 target)
        {
            grid.Include(human.transform.position);
            grid.Include(target);

            Vector2Int start = grid.WorldToCell(human.transform.position);
            Vector2Int goal = grid.WorldToCell(target);

            if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) return false;
            if (start == goal) return true;
            // A parked car shares one reachability search across all matching waiting humans.
            // Fall back for an unusual occupied goal that only this human may traverse.
            if (!grid.IsWalkable(goal, null))
                return TryBuildPath(human, start, goal, fallbackPath);
            Dictionary<Vector2Int, int> reachable = GetReachableCells(goal);
            if (reachable.ContainsKey(start)) return true;
            foreach (Vector2Int direction in Directions)
                if (reachable.ContainsKey(start + direction)) return true;
            return false;
        }

        private Dictionary<Vector2Int, int> GetReachableCells(Vector2Int goal)
        {
            if (reachableVersion != grid.Version || !reachableBounds.Equals(grid.Bounds))
            {
                RecycleReachable();
                reachableVersion = grid.Version;
                reachableBounds = grid.Bounds;
            }
            if (reachableByGoal.TryGetValue(goal, out Dictionary<Vector2Int, int> reachable)) return reachable;
            using var measure = FieldMarker.Auto();
            if (reachableByGoal.Count >= MaxCachedPaths) RecycleReachable();
            reachable = spareReachable.Count > 0 ? spareReachable.Pop() : new Dictionary<Vector2Int, int>();
            exitFrontier.Clear();
            reachable.Add(goal, 0);
            exitFrontier.Enqueue(goal);
            while (exitFrontier.Count > 0)
            {
                Vector2Int current = exitFrontier.Dequeue();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (!grid.IsWalkable(next, null) || reachable.ContainsKey(next)) continue;
                    reachable.Add(next, reachable[current] + 1);
                    exitFrontier.Enqueue(next);
                }
            }
            reachableByGoal.Add(goal, reachable);
            return reachable;
        }

        public bool TryBuildPath(TileHuman human, Vector2Int start, Vector2Int goal, List<Vector2Int> result)
        {
            result.Clear();
            if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) return false;
            if (start == goal) return true;
            // A single reverse distance field serves every start going to this goal.
            // Only the unusual goal occupied by the querying human needs A*.
            if (grid.IsWalkable(goal, null))
            {
                var field = GetReachableCells(goal);
                Vector2Int current = start;
                int remaining = field.Count + 1;
                while (current != goal && remaining-- > 0)
                {
                    int best = field.TryGetValue(current, out int cost) ? cost : int.MaxValue;
                    Vector2Int next = current;
                    foreach (var direction in Directions)
                    {
                        Vector2Int candidate = current + direction;
                        if (!field.TryGetValue(candidate, out int distance) || distance >= best) continue;
                        best = distance;
                        next = candidate;
                    }
                    if (next == current) { result.Clear(); return false; }
                    result.Add(next);
                    current = next;
                }
                if (current == goal) return true;
                result.Clear();
                return false;
            }
            // Bounds can expand without changing Version, which may open a route around a wall.
            if (cachedVersion != grid.Version || !cachedBounds.Equals(grid.Bounds))
            {
                RecyclePaths();
                cachedVersion = grid.Version;
                cachedBounds = grid.Bounds;
            }
            var key = (human, start, goal);
            if (pathCache.TryGetValue(key, out List<Vector2Int> cachedPath))
            {
                if (cachedPath == null) return false;
                result.AddRange(cachedPath);
                return true;
            }
            if (pathCache.Count >= MaxCachedPaths) RecyclePaths();
            // Cache failures too, so repeated dispatch checks do not repeat unsuccessful searches.
            pathCache[key] = null;
            open.Clear();
            costs.Clear();
            parents.Clear();
            if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) return false;
            
            int heuristic = Distance(start, goal);
            open.Add((heuristic, heuristic, start.x, start.y));
            costs[start] = 0;
            while (open.Count > 0)
            {
                var entry = open.Min;
                open.Remove(entry);
                Vector2Int current = new Vector2Int(entry.x, entry.y);
                if (current == goal)
                {
                    while (current != start)
                    {
                        result.Add(current);
                        current = parents[current];
                    }
                    result.Reverse();
                    // Copy the route: callers may insert recovery waypoints into their own list.
                    var savedPath = sparePaths.Count > 0 ? sparePaths.Pop() : new List<Vector2Int>(result.Count);
                    savedPath.AddRange(result);
                    pathCache[key] = savedPath;
                    return true;
                }
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (!grid.IsWalkable(next, human)) continue;
                    int cost = costs[current] + 1;
                    bool visited = costs.TryGetValue(next, out int previousCost);
                    if (visited && previousCost <= cost) continue;
                    heuristic = Distance(next, goal);
                    if (visited) open.Remove((previousCost + heuristic, heuristic, next.x, next.y));
                    costs[next] = cost;
                    parents[next] = current;
                    open.Add((cost + heuristic, heuristic, next.x, next.y));
                }
            }
            return false;
        }

        private void RecycleReachable()
        {
            foreach (var reachable in reachableByGoal.Values)
            {
                reachable.Clear();
                spareReachable.Push(reachable);
            }
            reachableByGoal.Clear();
        }

        private void RecyclePaths()
        {
            foreach (var path in pathCache.Values)
            {
                if (path == null) continue;
                path.Clear();
                sparePaths.Push(path);
            }
            pathCache.Clear();
        }

        private static int Distance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }
    }
}
