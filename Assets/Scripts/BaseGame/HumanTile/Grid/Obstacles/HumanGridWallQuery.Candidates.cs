using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
namespace BusPuzzle3D
{
    // Dữ liệu Wall riêng cho từng NavigationGrid.
    // Không dùng Physics query và không cần gắn lên GameObject.
    internal sealed partial class HumanGridWallQuery
    {
        private List<Candidate> GetCandidates(Vector3 position, float range)
        {
            var region = new Vector2Int(Mathf.FloorToInt(position.x / regionSize), Mathf.FloorToInt(position.z / regionSize));
            int slot = unchecked(region.x * 73856093 ^ region.y * 19349663) & (RegionCacheCapacity - 1);
            var cache = regions[slot];
            if (cache == null) regions[slot] = cache = new RegionCache();
            bool sameRegion = cache.Region == region;
            if (sameRegion && cache.Version == wallVersion && cache.Bounds.Equals(grid.Bounds) && cache.Range >= range) return cache.Candidates;
#if ENABLE_PROFILER
            using var measure = BuildCandidatesMarker.Auto();
#endif
            // Retain the largest requested reach for this region to avoid rebuilds for slower Humans.
            float coveredRange = sameRegion ? Mathf.Max(range, cache.Range) : range;
            Vector3 center = new Vector3((region.x + .5f) * regionSize, position.y, (region.y + .5f) * regionSize);
            // The expanded square contains the query square of every position in this world-space region.
            RectInt query = GetQueryBounds(center, coveredRange + regionSize * .5f);
            cache.Candidates.Clear();
            for (int y = query.yMin; y < query.yMax; y++)
            for (int x = query.xMin; x < query.xMax; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!cells.TryGetValue(cell, out var occupants)) continue;
                foreach (var human in occupants)
                    if (human != null && discs.TryGetValue(human, out var disc))
                        cache.Candidates.Add(new Candidate { Human = human, Cell = cell, Disc = disc });
            }
            cache.Region = region;
            cache.Bounds = grid.Bounds;
            cache.Range = coveredRange;
            cache.Version = wallVersion;
            return cache.Candidates;
        }

        private RectInt GetQueryBounds(Vector3 position, float range)
        {
            int minX = int.MaxValue;
            int minY = int.MaxValue;
            int maxX = int.MinValue;
            int maxY = int.MinValue;

            // Bốn góc vùng tìm kiếm để hỗ trợ grid xoay quanh Y.
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = position + new Vector3(
                        x * range,
                        0f,
                        z * range);

                    Vector2Int cell = grid.WorldToCell(corner);

                    minX = Mathf.Min(minX, cell.x);
                    minY = Mathf.Min(minY, cell.y);
                    maxX = Mathf.Max(maxX, cell.x);
                    maxY = Mathf.Max(maxY, cell.y);
                }
            }

            RectInt bounds = grid.Bounds;

            minX = Mathf.Max(bounds.xMin, minX - 1);
            minY = Mathf.Max(bounds.yMin, minY - 1);
            maxX = Mathf.Min(bounds.xMax - 1, maxX + 1);
            maxY = Mathf.Min(bounds.yMax - 1, maxY + 1);

            return new RectInt(
                minX,
                minY,
                Mathf.Max(0, maxX - minX + 1),
                Mathf.Max(0, maxY - minY + 1));
        }

    }
}
