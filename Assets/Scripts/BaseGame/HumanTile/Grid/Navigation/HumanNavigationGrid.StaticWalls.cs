using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanNavigationGrid
    {
        private void EnsureStaticCache()
        {
            // Nếu dữ liệu tường tĩnh không đổi và Bounds không nở ra, bỏ qua.
            if (lastStaticVersion == StaticWallVersion && cacheBounds.Equals(Bounds) && staticWallCache != null)
                return;

            int width = Bounds.width;
            int height = Bounds.height;
            byte[] newCache = new byte[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2Int cell = new Vector2Int(Bounds.xMin + x, Bounds.yMin + y);
                    byte mask = 0;

                    // Nếu chỉ mở rộng Bounds, lấy lại dữ liệu cũ của những ô đã tính
                    if (lastStaticVersion == StaticWallVersion && staticWallCache != null && cacheBounds.Contains(cell))
                    {
                        int oldIndex = (cell.y - cacheBounds.yMin) * cacheBounds.width + (cell.x - cacheBounds.xMin);
                        newCache[y * width + x] = staticWallCache[oldIndex];
                        continue;
                    }

                    Vector3 center = CellWorld(cell, 0f);

                    // 1. Kiểm tra tâm ô (Thay cho staticWalls.Contains)
                    if (staticWalls.Contains(center))
                    {
                        mask |= 16;
                    }
                    else
                    {
                        // 2. Cắt cạnh bằng cách tái sử dụng logic gốc của bạn
                        if (CanCrossStaticWalls(center, CellWorld(cell + Vector2Int.right, 0f))) mask |= 1; // +X
                        if (CanCrossStaticWalls(center, CellWorld(cell + Vector2Int.up, 0f))) mask |= 2;    // +Y
                        if (CanCrossStaticWalls(center, CellWorld(cell + Vector2Int.left, 0f))) mask |= 4;  // -X
                        if (CanCrossStaticWalls(center, CellWorld(cell + Vector2Int.down, 0f))) mask |= 8;  // -Y
                    }

                    newCache[y * width + x] = mask;
                }
            }

            staticWallCache = newCache;
            cacheBounds = Bounds;
            lastStaticVersion = StaticWallVersion;
        }

        // Truy xuất nhanh không cần tính toán tọa độ World
        internal bool FastIsStaticCenterBlocked(Vector2Int cell)
        {
            EnsureStaticCache();
            if (!cacheBounds.Contains(cell)) return false;
            int index = (cell.y - cacheBounds.yMin) * cacheBounds.width + (cell.x - cacheBounds.xMin);
            return (staticWallCache[index] & 16) != 0;
        }

        internal bool FastCanCrossStaticEdge(Vector2Int fromCell, Vector2Int dir)
        {
            EnsureStaticCache();
            if (!cacheBounds.Contains(fromCell)) return false;
            int index = (fromCell.y - cacheBounds.yMin) * cacheBounds.width + (fromCell.x - cacheBounds.xMin);
            byte mask = staticWallCache[index];

            if (dir.x == 1 && dir.y == 0) return (mask & 1) != 0;
            if (dir.x == 0 && dir.y == 1) return (mask & 2) != 0;
            if (dir.x == -1 && dir.y == 0) return (mask & 4) != 0;
            if (dir.x == 0 && dir.y == -1) return (mask & 8) != 0;

            return false;
        }

    }
}
