using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanNavigationGrid
    {
        // Thêm các biến này vào phần khai báo đầu class HumanNavigationGrid
        public int StaticWallVersion { get; private set; }
        private byte[] staticWallCache;
        private RectInt cacheBounds;
        private int lastStaticVersion = -1;
        private readonly Transform root;
        private readonly Vector3 origin;
        private readonly Vector2 cellSize;
        private readonly int padding;
        private readonly Dictionary<TileHuman, Vector2Int> wallCells = new Dictionary<TileHuman, Vector2Int>();
        private readonly Dictionary<Vector2Int, HashSet<TileHuman>> walls = new Dictionary<Vector2Int, HashSet<TileHuman>>();
        private readonly HumanStaticWallMap staticWalls = new HumanStaticWallMap();

        public RectInt Bounds { get; private set; }
        public int Version { get; private set; }
        public int BlockingVersion { get; private set; }
        internal event System.Action<Vector2Int> HumanCellOpened;
        public float WorldCellSize => Mathf.Min(root.TransformVector(Vector3.right * cellSize.x).magnitude,
            root.TransformVector(Vector3.forward * cellSize.y).magnitude);
        internal HumanGridWallQuery WallQuery { get; }
        public HumanNavigationGrid(Transform root, Vector3 origin, Vector2 cellSize, int size, int padding)
        {
            this.root = root;
            this.origin = origin;
            this.cellSize = new Vector2(Mathf.Max(.001f, cellSize.x), Mathf.Max(.001f, cellSize.y));
            this.padding = Mathf.Max(2, padding);
            Bounds = new RectInt(-this.padding, -this.padding, size + this.padding * 2, size + this.padding * 2);
            WallQuery = new HumanGridWallQuery(this, walls);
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
        internal void SetStaticWalls(BoxCollider[] sources, float padding)
        {
            staticWalls.Rebuild(sources, padding);
            StaticWallVersion++; // Cờ hiệu báo cho Cache biết Map vừa thay đổi
            Version++;
            BlockingVersion++;
        }

        internal bool CanCrossStaticWalls(Vector3 from, Vector3 to)
        {
            return staticWalls.GetAllowedFraction(from, to) >= 1f;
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
            if (human == null)
                return false;

            Vector2Int cell = WorldToCell(human.transform.position);
            bool existed = wallCells.TryGetValue(human, out Vector2Int previous);

            if (existed && blocked && previous == cell)
                return false;

            if (!existed && !blocked)
                return false;

            // Đọc/cache hình dạng trước khi thay đổi trạng thái grid.
            if (blocked)
                WallQuery.Register(human, cell);
            else
                WallQuery.Unregister(human);

            if (existed)
            {
                walls[previous].Remove(human);

                if (walls[previous].Count == 0)
                    walls.Remove(previous);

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
            if (existed && !walls.ContainsKey(previous)) HumanCellOpened?.Invoke(previous);
            return true;
        }

        public bool IsWalkable(Vector2Int cell, TileHuman human)
        {
            if (!Bounds.Contains(cell))
                return false;

            // ĐÃ THAY ĐỔI: Dùng Cache thay vì gọi staticWalls.Contains(CellWorld(cell, 0f))
            if (FastIsStaticCenterBlocked(cell))
                return false;

            if (!walls.TryGetValue(cell, out HashSet<TileHuman> occupants))
                return true;
            return occupants.Count == 1 && occupants.Contains(human);
        }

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

        private bool HasWall(Vector2Int cell, TileHuman human) => walls.TryGetValue(cell, out var occupants)
            && (occupants.Count > 1 || !occupants.Contains(human));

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
