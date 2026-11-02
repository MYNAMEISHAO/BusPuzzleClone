using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public static class HideHumanRules
    {
        public static bool Validate(int size, int[] colors, IReadOnlyList<HideHumanData> regions,
            IReadOnlyList<MapKeyData> keys, IReadOnlyList<GlassHouseData> houses, out string error)
        {
            error = null;
            if (regions == null) return true;
            var occupied = new HashSet<Vector2Int>();
            var ids = new HashSet<int>();
            foreach (var region in regions)
            {
                if (region == null || region.id < 1 || !ids.Add(region.id) || region.cells == null || region.cells.Length == 0)
                { error = "HideHuman cần ID riêng và ít nhất một ô Human."; return false; }
                foreach (Vector2Int cell in region.cells)
                {
                    if (cell.x < 0 || cell.y < 0 || cell.x >= size || cell.y >= size || colors == null
                        || cell.y * size + cell.x >= colors.Length || colors[cell.y * size + cell.x] < 0
                        || !occupied.Add(cell))
                    { error = "HideHuman phải tô trên Human, nằm trong map và không chồng vùng ẩn khác."; return false; }
                    if (keys != null) foreach (var key in keys)
                        if (key != null && key.Bounds.Contains(cell))
                        { error = "HideHuman không được chồng Key."; return false; }
                    if (houses != null) foreach (var house in houses)
                        if (house != null && house.Bounds.Contains(cell))
                        { error = "HideHuman không được chồng GlassHouse."; return false; }
                }
            }
            return true;
        }
    }
}
