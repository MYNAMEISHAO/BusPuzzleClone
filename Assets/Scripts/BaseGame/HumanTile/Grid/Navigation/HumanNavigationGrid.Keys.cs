using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanNavigationGrid
    {
        private readonly HashSet<Vector2Int> keyCells = new HashSet<Vector2Int>();

        // Key footprints are independent of Human walls, so dispatch cannot clear them.
        internal void SetKeyRegionBlocked(MapKeyData key, bool blocked)
        {
            if (key == null) return;
            bool changed = false;
            for (int y = key.y; y < key.y + key.height; y++)
            for (int x = key.x; x < key.x + key.width; x++)
            {
                var cell = new Vector2Int(x, y);
                bool cellChanged = blocked ? keyCells.Add(cell) : keyCells.Remove(cell);
                if (!cellChanged) continue;
                changed = true;
                if (!blocked && IsWalkable(cell, null)) HumanCellOpened?.Invoke(cell);
            }
            if (!changed) return;
            Version++;
            // Removing a key uses the existing incremental flow-field relaxation.
            if (blocked) BlockingVersion++;
        }
    }
}
