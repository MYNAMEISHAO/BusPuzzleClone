using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanNavigationGrid
    {
        public bool CanTraverse(Vector3 from, Vector3 to, TileHuman human)
        {
            return CanCrossStaticWalls(from, to) &&
                   TraceFraction(from, to, human) >= 1f;
        }

        internal bool IsNarrowPassage(Vector3 position, Vector3 direction, TileHuman human)
        {
            Vector2 heading = GridPosition(position + direction) - GridPosition(position);
            float largest = Mathf.Max(Mathf.Abs(heading.x), Mathf.Abs(heading.y));
            if (largest < .00001f) return false;
            // Eight local grid headings, so rotated/scaled maps use their own axes.
            Vector2Int forward = new Vector2Int(
                Mathf.Abs(heading.x) >= largest * .414214f ? (heading.x > 0 ? 1 : -1) : 0,
                Mathf.Abs(heading.y) >= largest * .414214f ? (heading.y > 0 ? 1 : -1) : 0);
            Vector2Int side = new Vector2Int(-forward.y, forward.x);
            Vector2Int cell = WorldToCell(position);
            // Either side may be alongside us or one step ahead (including staggered pairs).
            bool left = HasWall(cell + side, human) || HasWall(cell + forward + side, human);
            bool right = HasWall(cell - side, human) || HasWall(cell + forward - side, human);
            return left && right;
        }

        private bool HasWall(Vector2Int cell, TileHuman human) => keyCells.Contains(cell) || glassCells.Contains(cell)
            || (walls.TryGetValue(cell, out var occupants)
                && (occupants.Count > 1 || !occupants.Contains(human)));

        // Conservative swept footprint against occupied grid cells, including diagonal corners.
        // Physics still validates actual colliders when committing motion.
        internal bool CanTraverseRadius(Vector3 from, Vector3 to, TileHuman human, float radius)
        {
            if (!CanTraverse(from, to, human)) return false;
            Vector2 a = GridPosition(from), b = GridPosition(to);
            Vector2 x = GridPosition(from + Vector3.right * radius) - a;
            Vector2 z = GridPosition(from + Vector3.forward * radius) - a;
            Vector2 margin = new Vector2(Mathf.Sqrt(x.x * x.x + z.x * z.x), Mathf.Sqrt(x.y * x.y + z.y * z.y));
            int minX = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - margin.x + .5f);
            int maxX = Mathf.FloorToInt(Mathf.Max(a.x, b.x) + margin.x + .5f);
            int minY = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - margin.y + .5f);
            int maxY = Mathf.FloorToInt(Mathf.Max(a.y, b.y) + margin.y + .5f);
            for (int cy = minY; cy <= maxY; cy++)
            for (int cx = minX; cx <= maxX; cx++)
            {
                if (IsWalkable(new Vector2Int(cx, cy), human)) continue;
                float enter = 0, exit = 1;
                if (ClipSlab(a.x, b.x - a.x, cx - .5f - margin.x, cx + .5f + margin.x, ref enter, ref exit)
                    && ClipSlab(a.y, b.y - a.y, cy - .5f - margin.y, cy + .5f + margin.y, ref enter, ref exit)) return false;
            }
            return true;
        }

        private static bool ClipSlab(float start, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < .000001f) return start > min && start < max;
            float a = (min - start) / delta, b = (max - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter < exit;
        }

        public float GetAllowedDistance(Vector3 from, Vector3 direction, float distance, TileHuman human)
        {
            if (distance <= 0f)
                return 0f;

            Vector3 destination = from + direction * distance;

            float gridFraction = TraceFraction(from, destination, human);
            float wallFraction = staticWalls.GetAllowedFraction(from, destination);

            float fraction = Mathf.Min(gridFraction, wallFraction);

            return fraction >= 1f
                ? distance
                : Mathf.Max(0f, distance * fraction - .001f);
        }

        private Vector2 GridPosition(Vector3 world)
        {
            Vector3 local = root.InverseTransformPoint(world) - origin;
            return new Vector2(local.x / cellSize.x, local.z / cellSize.y);
        }

        private float TraceFraction(Vector3 from, Vector3 to, TileHuman human)
        {
            Vector2 start = GridPosition(from);
            Vector2 finish = GridPosition(to);
            Vector2 delta = finish - start;
            Vector2Int cell = new Vector2Int(Mathf.FloorToInt(start.x + .5f), Mathf.FloorToInt(start.y + .5f));
            Vector2Int end = new Vector2Int(Mathf.FloorToInt(finish.x + .5f), Mathf.FloorToInt(finish.y + .5f));
            int stepX = delta.x > 0f ? 1 : -1;
            int stepY = delta.y > 0f ? 1 : -1;
            float intervalX = Mathf.Abs(delta.x) > .000001f ? 1f / Mathf.Abs(delta.x) : float.PositiveInfinity;
            float intervalY = Mathf.Abs(delta.y) > .000001f ? 1f / Mathf.Abs(delta.y) : float.PositiveInfinity;
            float crossX = float.IsPositiveInfinity(intervalX) ? intervalX : (cell.x + stepX * .5f - start.x) / delta.x;
            float crossY = float.IsPositiveInfinity(intervalY) ? intervalY : (cell.y + stepY * .5f - start.y) / delta.y;
            while (cell != end)
            {
                float crossing = Mathf.Min(crossX, crossY);
                if (crossing > 1f) return 1f;
                if (Mathf.Abs(crossX - crossY) < .000001f)
                {
                    if (!IsWalkable(cell + new Vector2Int(stepX, 0), human)) return Mathf.Clamp(crossing, 0f, .999999f);
                    if (!IsWalkable(cell + new Vector2Int(0, stepY), human)) return Mathf.Clamp(crossing, 0f, .999999f);
                    cell += new Vector2Int(stepX, stepY);
                    crossX += intervalX;
                    crossY += intervalY;
                }
                else if (crossX < crossY)
                {
                    cell.x += stepX;
                    crossX += intervalX;
                }
                else
                {
                    cell.y += stepY;
                    crossY += intervalY;
                }
                if (!IsWalkable(cell, human)) return Mathf.Clamp(crossing, 0f, .999999f);
            }
            return 1f;
        }

    }
}
