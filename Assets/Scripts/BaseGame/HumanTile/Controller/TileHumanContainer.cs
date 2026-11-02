using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHumanContainer : MonoBehaviour
    {
        [SerializeField, Min(2)] private int navigationPadding = 6;
        [SerializeField] private bool drawNavigationGrid;
        [Header("Tường cố định của bãi")]
        [SerializeField] private BoxCollider[] parkingWalls;
        private readonly HashSet<TileHuman> running = new HashSet<TileHuman>();
        private HumanGridLayout layout;
        private bool isClearing;

        [Tooltip("Fraction of HumanBase occupied by the grid. Cannot exceed its bounds.")]
        [SerializeField, Range(.1f, 1f)] private float humanLayoutScale = 1f;
        public float HumanLayoutScale => Mathf.Clamp(humanLayoutScale, .1f, 1f);
        public HumanGridLayout CreateLayout(int size) => new HumanGridLayout(MapBase, size, HumanLayoutScale);
        internal BoxCollider[] ParkingWalls => parkingWalls;
        public TileHuman[,] Grid { get; private set; }
        [Tooltip("Grid region: BoxCollider size/center and Transform scale define its width, length and surface.")]
        public Transform MapBase;
        public int Remaining { get; private set; }
        public int BoardedCount { get; private set; }
        public event System.Action<int> HumanBoarded;
        public int RunningCount => running.Count;
        public HumanNavigationGrid NavigationGrid { get; private set; }
        public HumanGridPathfinder Pathfinder { get; private set; }

        public void OnInit(LevelData data)
        {
            int size = data.size;
            Grid = new TileHuman[size, size];
            running.Clear();
            Remaining = 0;
            BoardedCount = 0;
            layout = CreateLayout(size);
            NavigationGrid = new HumanNavigationGrid(layout.Root, layout.Origin, layout.CellSize, size, navigationPadding);
            if (data.keys != null)
                foreach (var key in data.keys) NavigationGrid.SetKeyRegionBlocked(key, true);
            if (data.glassHouses != null)
                foreach (var house in data.glassHouses) NavigationGrid.SetGlassRegionBlocked(house, true);
            Pathfinder = new HumanGridPathfinder(NavigationGrid);
            if (Level.Instance != null && Level.Instance.WaitSlots != null)
            {
                foreach (WaitSlot slot in Level.Instance.WaitSlots.Slots) NavigationGrid.Include(slot.transform.position);
            }
            var hiddenCells = new HashSet<Vector2Int>();
            if (data.hideHumans != null)
                foreach (var region in data.hideHumans) foreach (var cell in region.cells) hiddenCells.Add(cell);
            TileHuman selectedHuman = null;
            int humanCount = 0;
            float staticWallPadding = 0f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (data.colors[y * size + x] < 0) continue;
                    TileHuman tile = SimplePool.Spawn<TileHuman>(GlobalPrefabConfig.Instance.HumanPrefab, transform);
                    tile.name = $"Human [{x}, {y}]";
                    tile.transform.localRotation = GlobalPrefabConfig.Instance.HumanPrefab.transform.localRotation;
                    layout.PlaceHuman(tile.transform, x, y);
                    tile.OnInit(x, y, data.colors[y * size + x], this);
                    HumanAvoidanceSensor sensor = tile.GetComponent<HumanAvoidanceSensor>();
                    if (sensor != null)
                    {
                        staticWallPadding = Mathf.Max(
                            staticWallPadding,
                            sensor.AgentRadius + Mathf.Max(0f, sensor.ScaledCollisionSkin));
                    }
                    Grid[x, y] = tile;
                    if (tile.isClear) continue;
                    Remaining++;
                    bool underGlass = false;
                    if (data.glassHouses != null)
                        foreach (GlassHouseData house in data.glassHouses)
                            if (house != null && house.Bounds.Contains(new Vector2Int(x, y)))
                            { underGlass = true; break; }
                    if (!underGlass && !hiddenCells.Contains(new Vector2Int(x,y)))
                    {
                        humanCount++;
                        if (Random.Range(0, humanCount) == 0) selectedHuman = tile;
                    }

                }
            }
            NavigationGrid.SetStaticWalls(parkingWalls, staticWallPadding);
            if (selectedHuman != null) selectedHuman.SelectAsYou();
        }

        internal void PrepareNavigationBounds(Level level)
        {
            if (NavigationGrid == null) return;
            float reach = NavigationGrid.WorldCellSize * navigationPadding;
            foreach (var car in level.Cars.Cars)
                if (car != null && car.magnet != null) reach = Mathf.Max(reach, (car.ApproachPosition - car.transform.position).magnitude + NavigationGrid.WorldCellSize * navigationPadding);
            foreach (var slot in level.WaitSlots.Slots)
            {
                if (slot == null) continue;
                for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    NavigationGrid.Include(slot.transform.position + new Vector3(x * reach, 0f, z * reach));
            }
        }

        internal void PrepareNavigationStep()
        {
            if (NavigationGrid == null || Pathfinder == null) return;
            // Include every query endpoint before any Human reads its field.
            foreach (var human in running)
            {
                if (human == null || human.IsBoarding || human.HasBoarded) continue;
                NavigationGrid.Include(human.transform.position);
                if (human.TargetCar != null) NavigationGrid.Include(human.TargetCar.ApproachPosition);
            }
            Pathfinder.SynchronizeChanges();
        }

        public void ClearHumans()
        {
            isClearing = true;
            if (Grid != null)
            {
                foreach (TileHuman tile in Grid)
                {
                    if (tile != null)
                    {
                        tile.ResetBeforeDespawn();
                        SimplePool.DeSpawn(tile.gameObject);
                    }
                }
            }
            running.Clear();
            Grid = null;
            NavigationGrid = null;
            Pathfinder = null;
            Remaining = 0;
            BoardedCount = 0;
            isClearing = false;
        }

        public void UpdateNavigation(TileHuman human)
        {
            if (NavigationGrid == null || isClearing) return;
            bool blocked = human.isActiveAndEnabled && !human.HasBoarded && !human.IsBoarding && human.CurrentState != null && human.CurrentState.BlocksNavigation;
            if (NavigationGrid.SetWall(human, blocked)) NotifyDispatch();
        }

        public void OnDispatched(TileHuman human)
        {
            running.Add(human);
            NotifyDispatch();
        }

        public void OnBoarded(TileHuman human)
        {
            RemoveHuman(human);
            BoardedCount++;
            HumanBoarded?.Invoke(BoardedCount);
        }

        public void OnHumanDisabled(TileHuman human)
        {
            RemoveHuman(human);
            if (!isClearing) NotifyDispatch();
        }

        private void RemoveHuman(TileHuman human)
        {
            if (human == null) return;
            NavigationGrid?.SetWall(human, false);
            running.Remove(human);
            if (Grid == null || human.x < 0 || human.y < 0 || human.x >= Grid.GetLength(0) || human.y >= Grid.GetLength(1)) return;
            if (Grid[human.x, human.y] != human) return;
            Grid[human.x, human.y] = null;
            if (human.color >= 0) Remaining = Mathf.Max(0, Remaining - 1);
        }

        private void NotifyDispatch()
        {
            if (Level.Instance != null && Level.Instance.isActiveAndEnabled) Level.Instance.TriggerDispatchCheck();
        }

        public void StopAllRunningHumans()
        {
            if (Grid == null) return;
            foreach (TileHuman human in Grid)
            {
                if (human == null || human.HasBoarded) continue;
                if (human.CurrentState == null || !human.CurrentState.RequiresSimulation) continue;
                human.ChangeState(human.IdleState);
            }
            running.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawNavigationGrid || NavigationGrid == null) return;
            RectInt bounds = NavigationGrid.Bounds;
            float height = layout.CellWorld(0, 0).y + .12f;
            Vector3 right = layout.Root.TransformVector(Vector3.right * layout.CellSize.x);
            Vector3 forward = layout.Root.TransformVector(Vector3.forward * layout.CellSize.y);
            Gizmos.color = new Color(0f, 1f, 1f, .3f);
            for (int x = bounds.xMin; x <= bounds.xMax; x++)
            {
                Vector3 start = NavigationGrid.CellWorld(new Vector2Int(x, bounds.yMin), height) - (right + forward) * .5f;
                Gizmos.DrawLine(start, start + forward * bounds.height);
            }
            for (int y = bounds.yMin; y <= bounds.yMax; y++)
            {
                Vector3 start = NavigationGrid.CellWorld(new Vector2Int(bounds.xMin, y), height) - (right + forward) * .5f;
                Gizmos.DrawLine(start, start + right * bounds.width);
            }
        }
    }
}
