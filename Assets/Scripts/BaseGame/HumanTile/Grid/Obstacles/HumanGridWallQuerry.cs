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

    }
}
