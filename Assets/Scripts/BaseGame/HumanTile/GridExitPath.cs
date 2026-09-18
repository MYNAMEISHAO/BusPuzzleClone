using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public static class GridExitPath
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right,
            Vector2Int.up
        };

        public static bool TryFind(bool[,] clear, int x, int y, out List<Vector2Int> path)
        {
            path = new List<Vector2Int>();

            int width = clear.GetLength(0);
            int height = clear.GetLength(1);

            if (x < 0 || y < 0 || x >= width || y >= height) return false;

            var start = new Vector2Int(x, y);
            var queue = new Queue<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();

            queue.Enqueue(start);
            seen.Add(start);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                foreach (var direction in Directions)
                {
                    var next = current + direction;

                    if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= height)
                    {
                        BuildPath(start, current, next, parents, path);
                        return true;
                    }

                    if (!clear[next.x, next.y]) continue;
                    if (!seen.Add(next)) continue;

                    parents[next] = current;
                    queue.Enqueue(next);
                }
            }

            return false;
        }

        private static void BuildPath(Vector2Int start, Vector2Int current, Vector2Int outside, Dictionary<Vector2Int, Vector2Int> parents, List<Vector2Int> path)
        {
            path.Add(outside);
            path.Add(current);

            while (current != start)
            {
                current = parents[current];
                path.Add(current);
            }

            path.Reverse();
        }
    }
}
