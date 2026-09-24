using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
        private readonly HumanNavigationGrid grid;
        private readonly SortedSet<(int score, int heuristic, int x, int y)> open = new SortedSet<(int, int, int, int)>();
        private readonly Dictionary<Vector2Int, int> costs = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
        private readonly List<Vector2Int> checkPath = new List<Vector2Int>();

        public HumanGridPathfinder(HumanNavigationGrid grid)
        {
            this.grid = grid;
        }

        private readonly Queue<Vector2Int> exitFrontier = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> exitReachable = new HashSet<Vector2Int>();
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
            exitFrontier.Clear();
            exitReachable.Clear();
            if (grid.IsWalkable(goal, null))
            {
                exitReachable.Add(goal);
                exitFrontier.Enqueue(goal);
            }
            while (exitFrontier.Count > 0)
            {
                Vector2Int current = exitFrontier.Dequeue();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (!grid.IsWalkable(next, null) || !exitReachable.Add(next)) continue;
                    exitFrontier.Enqueue(next);
                }
            }
            foreach (TileHuman human in exitCandidates)
            {
                Vector2Int start = grid.WorldToCell(human.transform.position);
                if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) continue;
                if (start == goal || exitReachable.Contains(start)) return true;
                // A human may leave its own occupied cell, but not cross another human.
                foreach (Vector2Int direction in Directions)
                {
                    if (exitReachable.Contains(start + direction)) return true;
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

            bool startOK = grid.IsWalkable(start, human);
            bool goalOK = grid.IsWalkable(goal, human);
            bool found = TryBuildPath(human, start, goal, checkPath);

            if (!found)
            {
                string neighbors = "";

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int cell = start + direction;
                    neighbors += $" {cell}={grid.IsWalkable(cell, human)}";
                }

                Debug.LogWarning(
                    $"[PathFail] {human.name} " +
                    $"state={human.CurrentState?.GetType().Name}, " +
                    $"start={start}, startOK={startOK}, " +
                    $"goal={goal}, goalOK={goalOK}, " +
                    $"bounds={grid.Bounds}, visited={costs.Count}, " +
                    $"neighbors:{neighbors}",
                    human);
            }

            return found;
        }

        public bool TryBuildPath(TileHuman human, Vector2Int start, Vector2Int goal, List<Vector2Int> result)
        {
            result.Clear();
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

        private static int Distance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }
    }
}
