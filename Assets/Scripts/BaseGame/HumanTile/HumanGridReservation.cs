using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class HumanGridReservation
    {
        private readonly Dictionary<Vector2Int, TileHuman> cells = new Dictionary<Vector2Int, TileHuman>();
        private readonly List<Vector2Int> released = new List<Vector2Int>();
        public bool IsAvailable(Vector2Int cell, TileHuman human)
        {
            return !cells.TryGetValue(cell, out TileHuman owner) || owner == null || owner == human;
        }
        public bool TryReplace(TileHuman human, IList<Vector2Int> path, int count)
        {
            count = Mathf.Min(count, path.Count);
            for (int i = 0; i < count; i++)
            {
                if (!IsAvailable(path[i], human)) return false;
            }
            Release(human);
            for (int i = 0; i < count; i++) cells[path[i]] = human;
            return true;
        }
        public void Release(TileHuman human)
        {
            released.Clear();
            foreach (var pair in cells)
            {
                if (pair.Value == human) released.Add(pair.Key);
            }
            foreach (Vector2Int cell in released) cells.Remove(cell);
        }
        public void Clear() => cells.Clear();
    }
}
