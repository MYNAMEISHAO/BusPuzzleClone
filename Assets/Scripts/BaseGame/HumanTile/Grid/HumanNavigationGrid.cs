using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanNavigationGrid
    {
        private readonly Transform root;
        private readonly Vector3 origin;
        private readonly Vector2 cellSize;
        private readonly int padding;
        private readonly Dictionary<TileHuman, Vector2Int> wallCells = new Dictionary<TileHuman, Vector2Int>();
        private readonly Dictionary<Vector2Int, HashSet<TileHuman>> walls = new Dictionary<Vector2Int, HashSet<TileHuman>>();

        public RectInt Bounds { get; private set; }
        public int Version { get; private set; }
        public int BlockingVersion { get; private set; }
        public float WorldCellSize => Mathf.Min(root.TransformVector(Vector3.right * cellSize.x).magnitude,
            root.TransformVector(Vector3.forward * cellSize.y).magnitude);

        public HumanNavigationGrid(Transform root, Vector3 origin, Vector2 cellSize, int size, int padding)
        {
            this.root = root;
            this.origin = origin;
            this.cellSize = new Vector2(Mathf.Max(.001f, cellSize.x), Mathf.Max(.001f, cellSize.y));
            this.padding = Mathf.Max(2, padding);
            Bounds = new RectInt(-this.padding, -this.padding, size + this.padding * 2, size + this.padding * 2);
        }

        public Vector2Int WorldToCell(Vector3 world)
        {
            Vector2 point = GridPosition(world);
            return new Vector2Int(Mathf.FloorToInt(point.x + .5f), Mathf.FloorToInt(point.y + .5f));
        }

        public Vector3 CellWorld(Vector2Int cell, float height)
        {
            Vector3 world = root.TransformPoint(origin + new Vector3(cell.x * cellSize.x, 0f, cell.y * cellSize.y));
            world.y = height;
            return world;
        }

        public void Include(Vector3 world)
        {
            Vector2Int cell = WorldToCell(world);
            int minX = Mathf.Min(Bounds.xMin, cell.x - padding);
            int minY = Mathf.Min(Bounds.yMin, cell.y - padding);
            int maxX = Mathf.Max(Bounds.xMax, cell.x + padding + 1);
            int maxY = Mathf.Max(Bounds.yMax, cell.y + padding + 1);
            Bounds = new RectInt(minX, minY, maxX - minX, maxY - minY);
        }

        public bool SetWall(TileHuman human, bool blocked)
        {
            if (human == null) return false;
            Vector2Int cell = WorldToCell(human.transform.position);
            bool existed = wallCells.TryGetValue(human, out Vector2Int previous);
            if (existed && blocked && previous == cell) return false;
            if (!existed && !blocked) return false;
            if (existed)
            {
                walls[previous].Remove(human);
                if (walls[previous].Count == 0) walls.Remove(previous);
                wallCells.Remove(human);
            }
            if (blocked)
            {
                BlockingVersion++;
                Include(human.transform.position);
                if (!walls.TryGetValue(cell, out HashSet<TileHuman> occupants))
                {
                    occupants = new HashSet<TileHuman>();
                    walls.Add(cell, occupants);
                }
                occupants.Add(human);
                wallCells.Add(human, cell);
            }
            Version++;
            return true;
        }

        public bool IsWalkable(Vector2Int cell, TileHuman human)
        {
            if (!Bounds.Contains(cell)) return false;
            if (!walls.TryGetValue(cell, out HashSet<TileHuman> occupants)) return true;
            return occupants.Count == 1 && occupants.Contains(human);
        }

        public bool CanTraverse(Vector3 from, Vector3 to, TileHuman human)
        {
            return TraceFraction(from, to, human) >= 1f;
        }

        public float GetAllowedDistance(Vector3 from, Vector3 direction, float distance, TileHuman human)
        {
            float fraction = TraceFraction(from, from + direction * distance, human);
            return fraction >= 1f ? distance : Mathf.Max(0f, distance * fraction - .001f);
        }

        private Vector2 GridPosition(Vector3 world)
        {
            Vector3 local = root.InverseTransformPoint(world) - origin;
            return new Vector2(local.x / cellSize.x, local.z / cellSize.y);
        }

        private float TraceFraction(Vector3 from, Vector3 to, TileHuman human)
        {
            Vector2 start = GridPosition(from);
            Vector2 delta = GridPosition(to) - start;
            Vector2Int cell = WorldToCell(from);
            Vector2Int end = WorldToCell(to);
            if (!IsWalkable(cell, human)) return 0f;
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
