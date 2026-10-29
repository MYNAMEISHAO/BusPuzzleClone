using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanNavigationGrid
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
            if (!Bounds.Contains(cell) || keyCells.Contains(cell) || glassCells.Contains(cell))
                return false;

            // ĐÃ THAY ĐỔI: Dùng Cache thay vì gọi staticWalls.Contains(CellWorld(cell, 0f))
            if (FastIsStaticCenterBlocked(cell))
                return false;

            if (!walls.TryGetValue(cell, out HashSet<TileHuman> occupants))
                return true;
            return occupants.Count == 1 && occupants.Contains(human);
        }

    }
}
