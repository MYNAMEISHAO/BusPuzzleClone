using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public static class GlassHouseRules
    {
        public static bool Validate(int size, int[] colors, IReadOnlyList<MapKeyData> keys,
            IReadOnlyList<GlassHouseData> houses, out string error)
        {
            error = null;
            if (houses == null) return true;
            var occupied = new HashSet<int>();
            var enclosedCounts = new List<int>();
            int totalHumans = 0;
            if (colors != null) foreach (int color in colors) if (color >= 0) totalHumans++;
            foreach (var house in houses)
            {
                if (house == null || house.width < 1 || house.height < 1 ||
                    house.x < 0 || house.y < 0 || house.x + house.width > size ||
                    house.y + house.height > size || house.requiredBoarded < 1 ||
                    house.requiredBoarded >= totalHumans)
                {
                    error = "GlassHouse phải nằm trong map; số cần lên xe phải từ 1 đến nhỏ hơn tổng Human.";
                    return false;
                }
                int contained = 0;
                for (int y = house.y; y < house.y + house.height; y++)
                for (int x = house.x; x < house.x + house.width; x++)
                {
                    int index = y * size + x;
                    if (!occupied.Add(index) || colors == null || index >= colors.Length)
                    {
                        error = "Các GlassHouse không được chồng lên nhau.";
                        return false;
                    }
                    if (colors[index] >= 0) contained++;
                    if (keys == null) continue;
                    foreach (var key in keys)
                    {
                        if (key == null || !key.Bounds.Contains(new Vector2Int(x, y))) continue;
                        error = "GlassHouse không được chồng lên vùng Key.";
                        return false;
                    }
                }
                if (contained == 0)
                {
                    error = "Mỗi GlassHouse phải che ít nhất một Human.";
                    return false;
                }
                enclosedCounts.Add(contained);
            }
            int reachable = totalHumans;
            foreach (int count in enclosedCounts) reachable -= count;
            var unlocked = new bool[houses.Count];
            for (int pass = 0; pass < houses.Count; pass++)
            {
                bool advanced = false;
                for (int i = 0; i < houses.Count; i++)
                {
                    if (unlocked[i] || houses[i].requiredBoarded > reachable) continue;
                    unlocked[i] = true;
                    reachable += enclosedCounts[i];
                    advanced = true;
                }
                if (!advanced) break;
            }
            for (int i = 0; i < unlocked.Length; i++)
            {
                if (unlocked[i]) continue;
                error = "GlassHouse không thể mở: không đủ Human bên ngoài các vùng kính để đạt số yêu cầu.";
                return false;
            }
            return true;
        }
    }
}
