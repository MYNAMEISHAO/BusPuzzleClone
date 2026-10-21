using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    // Dữ liệu Wall riêng cho từng NavigationGrid.
    // Không dùng Physics query và không cần gắn lên GameObject.
    internal sealed class HumanGridWallQuery
    {
        private struct WallDisc
        {
            public Vector3 Center;
            public float Radius;
        }

        private readonly HumanNavigationGrid grid;

        // Dùng chung danh sách ô Wall với NavigationGrid.
        private readonly Dictionary<Vector2Int, HashSet<TileHuman>> cells;

        private readonly Dictionary<TileHuman, WallDisc> discs =
            new Dictionary<TileHuman, WallDisc>();

        private readonly Dictionary<TileHuman, CapsuleCollider> cachedBodies =
            new Dictionary<TileHuman, CapsuleCollider>();

        // Separate from the moving-Human neighbour grid. One region spans two minimum-size grid cells.
        private const int RegionCells = 2;
        private const int RegionCacheCapacity = 128;
        private struct Candidate
        {
            internal TileHuman Human;
            internal Vector2Int Cell;
            internal WallDisc Disc;
        }
        private sealed class RegionCache
        {
            internal Vector2Int Region;
            internal RectInt Bounds;
            internal int Version = -1;
            internal float Range;
            internal readonly List<Candidate> Candidates = new List<Candidate>(32);
        }
        private readonly RegionCache[] regions = new RegionCache[RegionCacheCapacity];
        private readonly float regionSize;
        private int wallVersion;
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker BuildCandidatesMarker = new Unity.Profiling.ProfilerMarker("Human.WallCandidates.BuildRegion");
#endif
        private float maxWallReach;

        internal HumanGridWallQuery(
            HumanNavigationGrid grid,
            Dictionary<Vector2Int, HashSet<TileHuman>> cells)
        {
            this.grid = grid;
            this.cells = cells;
            regionSize = Mathf.Max(.001f, grid.WorldCellSize * RegionCells);
        }

        internal void Register(TileHuman human, Vector2Int cell)
        {
            if (!cachedBodies.TryGetValue(human, out var body) || body == null)
            {
                body = human.GetComponent<CapsuleCollider>();

                if (body == null)
                {
                    throw new InvalidOperationException(
                        $"Human '{human.name}' cần CapsuleCollider trên object gốc.");
                }

                cachedBodies[human] = body;
            }

            Vector3 axis =
                body.transform.TransformVector(Vector3.up).normalized;

            if (body.direction != 1 ||
                Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < .999f)
            {
                throw new InvalidOperationException(
                    $"CapsuleCollider của '{human.name}' phải đứng theo trục Y.");
            }

            float scaleX =
                body.transform.TransformVector(Vector3.right).magnitude;

            float scaleZ =
                body.transform.TransformVector(Vector3.forward).magnitude;

            var disc = new WallDisc
            {
                Center = body.transform.TransformPoint(body.center),
                Radius = body.radius * Mathf.Max(scaleX, scaleZ)
            };

            discs[human] = disc;
            wallVersion++;

            Vector3 cellCenter = grid.CellWorld(cell, disc.Center.y);
            Vector3 offset = disc.Center - cellCenter;
            offset.y = 0f;

            maxWallReach = Mathf.Max(
                maxWallReach,
                offset.magnitude + disc.Radius);
        }

        internal void Unregister(TileHuman human)
        {
            if (discs.Remove(human)) wallVersion++;

            // Giữ tham chiếu collider để tái sử dụng trong cùng level.
            // Khi NavigationGrid được tạo lại, cache này cũng được tạo lại.
        }

        internal FixedList4096Bytes<HumanOrcaMath.Line> Collect(
            TileHuman self,
            Vector3 position,
            Vector3 fallbackDirection,
            float bodyRadius,
            float skin,
            float reach,
            float horizon,
            out int wallCount)
        {
            FixedList4096Bytes<HumanOrcaMath.Line> lines = default;
            wallCount = 0;

            bodyRadius = Mathf.Max(0f, bodyRadius);
            skin = Mathf.Max(0f, skin);
            reach = Mathf.Max(0f, reach);
            horizon = Mathf.Max(.0001f, horizon);

            float range = reach + bodyRadius + skin;
            RectInt query = GetQueryBounds(position, range + maxWallReach);

            // OrcaJob còn thêm tối đa 32 ràng buộc Human.
            int wallLimit = lines.Capacity - 32;

            var candidates = GetCandidates(position, range + maxWallReach);
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                // Keep the original per-Human query and ordering, including when wallLimit is reached.
                if (!query.Contains(candidate.Cell) || candidate.Human == null || candidate.Human == self) continue;
                WallDisc wall = candidate.Disc;
                Vector3 away = position - wall.Center;
                away.y = 0f;

                float maximumDistance = range + wall.Radius;
                float distanceSq = away.sqrMagnitude;

                if (distanceSq > maximumDistance * maximumDistance)
                    continue;

                if (lines.Length >= wallLimit)
                    return lines;

                float distance = Mathf.Sqrt(distanceSq);
                float2 normal;

                if (distance > .00001f)
                {
                    normal = new float2(
                        away.x / distance,
                        away.z / distance);
                }
                else
                {
                    // Trùng tâm: không tạo khóa cả bốn hướng.
                    float2 fallback = new float2(
                        fallbackDirection.x,
                        fallbackDirection.z);

                    normal = math.normalizesafe(
                        fallback,
                        new float2(1f, 0f));
                }

                float clearance = Mathf.Max(
                    0f,
                    distance - wall.Radius - bodyRadius - skin);

                lines.Add(HumanOrcaMath.WallConstraint(
                    normal,
                    clearance,
                    horizon));

                wallCount++;
            }

            return lines;
        }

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
