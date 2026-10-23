using System.Collections.Generic;

namespace BusPuzzle3D
{
    public static class CarLinkRules
    {
        public static bool Validate(CarLineData[] lines, int slots, out string error)
        {
            error = null;
            if (lines == null) return true;
            var counts = new Dictionary<int, int>();
            var columns = new Dictionary<int, int>();
            int remaining = 0;
            for (int col = 0; col < lines.Length; col++)
            {
                var cars = lines[col]?.cars;
                if (cars == null) continue;
                remaining += cars.Length;
                foreach (var car in cars)
                {
                    if (car == null || car.linkId == 0) continue;
                    if (car.linkId < 0) { error = "Mã nối xe phải lớn hơn 0 (0 = không nối)."; return false; }
                    counts.TryGetValue(car.linkId, out int count);
                    counts[car.linkId] = count + 1;
                    if (columns.TryGetValue(car.linkId, out int previous) && previous == col)
                    {
                        error = $"Cặp {car.linkId}: hai xe không được nằm cùng cột.";
                        return false;
                    }
                    columns[car.linkId] = col;
                }
            }
            if (counts.Count == 0) return true;
            if (slots < 2) { error = "Xe nối cần ít nhất 2 slot."; return false; }
            foreach (var pair in counts)
                if (pair.Value != 2) { error = $"Cặp {pair.Key} phải có đúng 2 xe."; return false; }

            // Simulate removing available fronts to detect circular queue dependencies.
            var heads = new int[lines.Length];
            while (remaining > 0)
            {
                bool advanced = false;
                for (int col = 0; col < lines.Length; col++)
                {
                    var cars = lines[col]?.cars;
                    if (cars == null || heads[col] >= cars.Length) continue;
                    int id = cars[heads[col]]?.linkId ?? 0;
                    if (id == 0)
                    {
                        heads[col]++;
                        remaining--;
                        advanced = true;
                        continue;
                    }
                    for (int other = col + 1; other < lines.Length; other++)
                    {
                        var partners = lines[other]?.cars;
                        if (partners == null || heads[other] >= partners.Length
                            || partners[heads[other]]?.linkId != id) continue;
                        heads[col]++;
                        heads[other]++;
                        remaining -= 2;
                        advanced = true;
                        break;
                    }
                }
                if (!advanced)
                {
                    error = "Các cặp xe đang chặn lẫn nhau: không thể cùng lên hàng đầu. Hãy đổi vị trí hoặc bỏ nối.";
                    return false;
                }
            }
            return true;
        }
    }
}
