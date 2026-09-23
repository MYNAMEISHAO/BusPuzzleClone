using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right,
            Vector2Int.up
        };

        private readonly TileHumanContainer owner;
        private readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
        private readonly List<Vector2Int> reversePath = new List<Vector2Int>();
        private readonly List<Vector2Int> checkPath = new List<Vector2Int>();

        public HumanGridPathfinder(TileHumanContainer owner)
        {
            this.owner = owner;
        }

        public bool HasExit(TileHuman human, Vector2Int start)
        {
            return TryBuildExitPath(human, start, checkPath);
        }

        public bool TryBuildExitPath(TileHuman human, Vector2Int start, List<Vector2Int> result)
        {
            result.Clear();

            if (owner == null) return false;
            if (owner.Grid == null) return false;
            if (!owner.IsInside(start)) return false;

            queue.Clear();
            visited.Clear();
            parents.Clear();

            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector2Int next = current + Directions[i];

                    if (!owner.IsRouteCell(next)) continue;
                    if (visited.Contains(next)) continue;
                    if (!owner.CanPathThrough(next, human)) continue;

                    parents[next] = current;

                    if (!owner.IsInside(next))
                    {
                        BuildResult(start, next, result);
                        return true;
                    }

                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }

            return false;
        }

        private void BuildResult(Vector2Int start, Vector2Int goal, List<Vector2Int> result)
        {
            reversePath.Clear();

            Vector2Int current = goal;

            while (current != start)
            {
                reversePath.Add(current);
                current = parents[current];
            }

            for (int i = reversePath.Count - 1; i >= 0; i--)
            {
                result.Add(reversePath[i]);
            }
        }
    }
}