using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
        private readonly TileHumanContainer grid;
        public HumanGridPathfinder(TileHumanContainer grid) => this.grid = grid;
        public bool TryFind(TileHuman human, Vector2Int start, Vector2Int goal, bool allowFallback, Dictionary<Vector2Int, int> visits, out List<Vector2Int> path)
        {
            path = null;
            if (!grid.IsRouteCell(start) || !grid.IsRouteCell(goal) || grid.IsInside(goal)) return false;
            var queue = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(start);
            parents[start] = start;
            Vector2Int fallback = start;
            float bestScore = float.MaxValue;
            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (current == goal)
                {
                    path = BuildPath(start, current, parents);
                    return true;
                }
                if (current != start)
                {
                    int visited = visits != null && visits.TryGetValue(current, out int value) ? value : 0;
                    float score = Mathf.Abs(current.x - goal.x) + Mathf.Abs(current.y - goal.y) + visited * 4f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        fallback = current;
                    }
                }
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (parents.ContainsKey(next) || !grid.CanEnter(next, human)) continue;
                    parents[next] = current;
                    queue.Enqueue(next);
                }
            }
            if (!allowFallback || fallback == start) return false;
            path = BuildPath(start, fallback, parents);
            return true;
        }
        private static List<Vector2Int> BuildPath(Vector2Int start, Vector2Int current, Dictionary<Vector2Int, Vector2Int> parents)
        {
            var path = new List<Vector2Int> { current };
            while (current != start)
            {
                current = parents[current];
                path.Add(current);
            }
            path.Reverse();
            return path;
        }
    }
}
