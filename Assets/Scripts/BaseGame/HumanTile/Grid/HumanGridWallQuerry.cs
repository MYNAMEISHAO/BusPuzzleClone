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

        private float maxWallReach;

        internal HumanGridWallQuery(
            HumanNavigationGrid grid,
            Dictionary<Vector2Int, HashSet<TileHuman>> cells)
        {
            this.grid = grid;
            this.cells = cells;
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

            Vector3 cellCenter = grid.CellWorld(cell, disc.Center.y);
            Vector3 offset = disc.Center - cellCenter;
            offset.y = 0f;

            maxWallReach = Mathf.Max(
                maxWallReach,
                offset.magnitude + disc.Radius);
        }

        internal void Unregister(TileHuman human)
        {
            discs.Remove(human);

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

            for (int y = query.yMin; y < query.yMax; y++)
            {
                for (int x = query.xMin; x < query.xMax; x++)
                {
                    if (!cells.TryGetValue(
                            new Vector2Int(x, y),
                            out var occupants))
                    {
                        continue;
                    }

                    foreach (TileHuman other in occupants)
                    {
                        if (other == null ||
                            other == self ||
                            !discs.TryGetValue(other, out WallDisc wall))
                        {
                            continue;
                        }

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
                }
            }

            return lines;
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
