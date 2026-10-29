using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanNavigationGrid
    {
        private readonly HashSet<Vector2Int> glassCells = new HashSet<Vector2Int>();

        internal void SetGlassRegionBlocked(GlassHouseData house, bool blocked)
        {
            if (house == null) return;
            bool changed = false;
            for (int y = house.y; y < house.y + house.height; y++)
            for (int x = house.x; x < house.x + house.width; x++)
            {
                var cell = new Vector2Int(x, y);
                bool cellChanged = blocked ? glassCells.Add(cell) : glassCells.Remove(cell);
                if (!cellChanged) continue;
                changed = true;
                if (!blocked && IsWalkable(cell, null)) HumanCellOpened?.Invoke(cell);
            }
            if (!changed) return;
            Version++;
            if (blocked) BlockingVersion++;
        }
    }
}
