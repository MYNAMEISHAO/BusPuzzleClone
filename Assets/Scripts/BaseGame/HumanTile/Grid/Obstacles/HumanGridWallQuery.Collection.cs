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

    }
}
