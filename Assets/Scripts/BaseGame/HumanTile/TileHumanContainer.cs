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

    public static class GridEligibility
    {
        public static void Fill(bool[,] clear, bool[,] eligible)
        {
            int width = clear.GetLength(0);
            int height = clear.GetLength(1);

            System.Array.Clear(eligible, 0, eligible.Length);

            var seen = new bool[width, height];
            var queue = new Queue<Vector2Int>();

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= width || y >= height || seen[x, y]) return;

                seen[x, y] = true;

                if (clear[x, y]) queue.Enqueue(new Vector2Int(x, y));
                else eligible[x, y] = true;
            }

            for (int x = 0; x < width; x++)
            {
                Visit(x, 0);
                Visit(x, height - 1);
            }

            for (int y = 0; y < height; y++)
            {
                Visit(0, y);
                Visit(width - 1, y);
            }

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                Visit(current.x - 1, current.y);
                Visit(current.x + 1, current.y);
                Visit(current.x, current.y - 1);
                Visit(current.x, current.y + 1);
            }
        }
    }

    public class TileHumanContainer : MonoBehaviour
    {
        [SerializeField, Min(1f)]
        private float mapWidth = 8f;
        [SerializeField, Range(0.5f, 1.8f)]
        private float humanScaleMultiplier = 1.5f;

        private float cellSize;
        public TileHuman[,] Grid { get; private set; }
        public int Remaining { get; private set; }
        public int RunningCount { get; private set; }

        private bool[,] clear;
        private bool[,] eligible;

        public void OnInit(LevelData data)
        {
            int size = data.size;

            Grid = new TileHuman[size, size];
            clear = new bool[size, size];
            eligible = new bool[size, size];

            Remaining = 0;
            RunningCount = 0;

            cellSize = mapWidth / data.size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    TileHuman humanPrefab = GlobalPrefabConfig.Instance.HumanPrefab;
                    TileHuman tile = Instantiate(humanPrefab, transform);

                    tile.name = $"Human [{x}, {y}]";
                    tile.transform.localPosition = CellPosition(x, y);

                    // Scale toàn bộ prefab theo kích thước tranh.
                    tile.transform.localScale = humanPrefab.transform.localScale * cellSize * humanScaleMultiplier;

                    tile.OnInit(x, y, data.colors[y * data.size + x], this);

                    Grid[x, y] = tile;

                    if (!tile.isClear)
                        Remaining++;
                }
            }
        }

        public void ClearHumans()
        {
            if (Grid != null)
            {
                foreach (var tile in Grid)
                {
                    if (tile == null) continue;

                    tile.gameObject.SetActive(false);
                    Destroy(tile.gameObject);
                }
            }

            Grid = null;
            Remaining = 0;
            RunningCount = 0;
        }

        public Vector3 CellPosition(int x, int y)
        {
            float half = (Grid.GetLength(0) - 1) * 0.5f;
            return new Vector3((x - half) * cellSize, 0f, (y - half) * cellSize);
        }

        public void CollectEligible(List<TileHuman> candidates)
        {
            candidates.Clear();
            int size = Grid.GetLength(0);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    clear[x, y] = Grid[x, y].isClear;
                }
            }
            GridEligibility.Fill(clear, eligible);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var tile = Grid[x, y];

                    if (eligible[x, y] && tile.CanDispatch) candidates.Add(tile);
                }
            }
        }
        public void OnDispatched()
        {
            RunningCount++;
        }
        public void OnBoarded()
        {
            RunningCount--;
            Remaining--;
        }
        public void StopAllRunningHumans()
        {
            foreach (var human in Grid) 
            {
                if (human == null || human.isClear || human.HasBoarded) continue;
                if (human.CurrentState == human.RunState)
                {
                    human.StopNavigation(); 
                    human.ChangeState(human.IdleState); 
                }
            }
        }
    }
}