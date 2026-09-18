using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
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
}
