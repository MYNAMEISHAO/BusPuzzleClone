using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    internal sealed class HumanStaticWallMap
    {
        private struct Wall
        {
            public Matrix4x4 WorldToLocal;
            public Vector2 Min;
            public Vector2 Max;
        }

        private struct SegmentCache
        {
            internal bool Valid;
            internal Vector3 From, To;
            internal float Fraction;
        }
        // Exact endpoints only: no rounding and no reuse of dynamic Human occupancy results.
        private readonly SegmentCache[] segmentCache = new SegmentCache[256];
        private readonly List<Wall> walls = new List<Wall>();

        internal void Rebuild(BoxCollider[] sources, float padding)
        {
            walls.Clear();
            Array.Clear(segmentCache, 0, segmentCache.Length);
            padding = Mathf.Max(0f, padding);

            if (sources == null)
                return;

            foreach (BoxCollider source in sources)
            {
                if (source == null)
                    continue;

                Transform wallTransform = source.transform;

                // Tường đứng; cho phép xoay quanh Y.
                Vector3 up = wallTransform.TransformVector(Vector3.up).normalized;

                if (Mathf.Abs(Vector3.Dot(up, Vector3.up)) < .999f)
                {
                    throw new InvalidOperationException(
                        $"Tường '{source.name}' phải đứng theo trục Y.");
                }

                Matrix4x4 inverse = wallTransform.worldToLocalMatrix;

                Vector3 localWorldX = inverse.MultiplyVector(Vector3.right);
                Vector3 localWorldZ = inverse.MultiplyVector(Vector3.forward);

                // Quy đổi khoảng đệm world-space sang local-space của tường.
                float paddingX = padding * Mathf.Sqrt(
                    localWorldX.x * localWorldX.x +
                    localWorldZ.x * localWorldZ.x);

                float paddingZ = padding * Mathf.Sqrt(
                    localWorldX.z * localWorldX.z +
                    localWorldZ.z * localWorldZ.z);

                Vector3 half = source.size * .5f;
                Vector3 center = source.center;

                walls.Add(new Wall
                {
                    WorldToLocal = inverse,
                    Min = new Vector2(
                        center.x - Mathf.Abs(half.x) - paddingX,
                        center.z - Mathf.Abs(half.z) - paddingZ),
                    Max = new Vector2(
                        center.x + Mathf.Abs(half.x) + paddingX,
                        center.z + Mathf.Abs(half.z) + paddingZ)
                });
            }
        }

        internal bool Contains(Vector3 position)
        {
            foreach (Wall wall in walls)
            {
                Vector3 point =
                    wall.WorldToLocal.MultiplyPoint3x4(position);

                if (point.x >= wall.Min.x && point.x <= wall.Max.x &&
                    point.z >= wall.Min.y && point.z <= wall.Max.y)
                {
                    return true;
                }
            }

            return false;
        }

        internal float GetAllowedFraction(Vector3 from, Vector3 to)
        {
            if (walls.Count == 0) return 1f;
            int index = unchecked(from.GetHashCode() * 397 ^ to.GetHashCode()) & (segmentCache.Length - 1);
            var cached = segmentCache[index];
            if (cached.Valid && cached.From.Equals(from) && cached.To.Equals(to)) return cached.Fraction;
            float fraction = CalculateAllowedFraction(from, to);
            segmentCache[index] = new SegmentCache { Valid = true, From = from, To = to, Fraction = fraction };
            return fraction;
        }

        private float CalculateAllowedFraction(Vector3 from, Vector3 to)
        {
            float allowed = 1f;

            foreach (Wall wall in walls)
            {
                Vector3 a = wall.WorldToLocal.MultiplyPoint3x4(from);
                Vector3 b = wall.WorldToLocal.MultiplyPoint3x4(to);
                Vector3 delta = b - a;

                float enter = 0f;
                float exit = 1f;

                if (!ClipAxis(
                        a.x, delta.x,
                        wall.Min.x, wall.Max.x,
                        ref enter, ref exit))
                {
                    continue;
                }

                if (!ClipAxis(
                        a.z, delta.z,
                        wall.Min.y, wall.Max.y,
                        ref enter, ref exit))
                {
                    continue;
                }

                // Chạm tường ở cuối đoạn cũng được xem là bị chặn.
                allowed = Mathf.Min(
                    allowed,
                    Mathf.Clamp(enter, 0f, .999999f));

                if (allowed <= 0f)
                    return 0f;
            }

            return allowed;
        }

        private static bool ClipAxis(
            float start,
            float delta,
            float min,
            float max,
            ref float enter,
            ref float exit)
        {
            if (Mathf.Abs(delta) < .000001f)
                return start >= min && start <= max;

            float first = (min - start) / delta;
            float second = (max - start) / delta;

            enter = Mathf.Max(enter, Mathf.Min(first, second));
            exit = Mathf.Min(exit, Mathf.Max(first, second));

            return enter <= exit;
        }
    }
}
