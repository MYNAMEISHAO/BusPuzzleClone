using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public static class LevelKeyRules
    {
        public static bool Validate(int size, int[] colors, IReadOnlyList<MapKeyData> keys,
            CarLineData[] lines, out string error)
        {
            error = null;
            int locks = 0;
            if (lines != null) foreach (var line in lines)
            {
                if (line?.cars == null) continue;
                foreach (var car in line.cars)
                {
                    if (car == null) continue;
                    if (car.SpecialType < CarSpecialType.Normal || car.SpecialType > CarSpecialType.Locked)
                    { error = "Loại xe đặc biệt không hợp lệ."; return false; }
                    if (car.SpecialType == CarSpecialType.Locked) locks++;
                }
            }
            if (locks != (keys?.Count ?? 0))
            { error = $"Key: {keys?.Count ?? 0} / Lock: {locks}. Mỗi Key cần đúng một xe Lock."; return false; }
            var occupied = new HashSet<int>();
            if (keys == null) return true;
            foreach (var key in keys)
            {
                if (key == null || !((key.width == 5 && key.height == 4) || (key.width == 4 && key.height == 3))
                    || key.x < 0 || key.y < 0 || key.x + key.width > size || key.y + key.height > size)
                { error = "Key phải nằm trọn trong map, kích thước ngang 5×4 hoặc 4×3."; return false; }
                for (int y = key.y; y < key.y + key.height; y++)
                for (int x = key.x; x < key.x + key.width; x++)
                {
                    int index = y * size + x;
                    if (!occupied.Add(index) || colors == null || index >= colors.Length || colors[index] != -1)
                    { error = "Vùng Key bị chồng lên Key khác hoặc vẫn chứa Human."; return false; }
                }
            }
            return true;
        }

        // Only four-neighbour perimeter cells inside the map count; not corners or the exterior.
        public static bool IsExposed(MapKeyData key, TileHuman[,] grid, HumanNavigationGrid navigation = null)
        {
            if (grid == null) return false;
            for (int x = key.x; x < key.x + key.width; x++)
                if (IsOpen(grid, navigation, x, key.y - 1) || IsOpen(grid, navigation, x, key.y + key.height)) return true;
            for (int y = key.y; y < key.y + key.height; y++)
                if (IsOpen(grid, navigation, key.x - 1, y) || IsOpen(grid, navigation, key.x + key.width, y)) return true;
            return false;
        }

        private static bool IsOpen(TileHuman[,] grid, HumanNavigationGrid navigation, int x, int y)
        {
            if (x < 0 || y < 0 || x >= grid.GetLength(0) || y >= grid.GetLength(1)) return false;
            if (navigation != null) return navigation.IsWalkable(new Vector2Int(x, y), null);
            TileHuman human = grid[x, y];
            return human == null || !human.isActiveAndEnabled || human.HasBoarded || human.IsBoarding
                || human.CurrentState == null || !human.CurrentState.BlocksNavigation;
        }
    }
}
