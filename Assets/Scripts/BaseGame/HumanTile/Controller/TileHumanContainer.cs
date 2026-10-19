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

        [Tooltip("Scales human bodies and grid spacing together relative to MapBase. 1.1 makes both 10% larger. Applied when loading a level.")]
        [SerializeField, Min(.1f)] private float humanLayoutScale = 1.1f;
        [Tooltip("Above 16x16, each doubling of the map side divides Human and cell size by this value. 1.75 shrinks less than the original 2. Expands the grid while preserving its front edge.")]
        [SerializeField, Range(1.01f, 2f)] private float sizeDoublingDivisor = 1.75f;
        public float HumanLayoutScale => Mathf.Max(.1f, humanLayoutScale);
        public HumanGridLayout CreateLayout(int size) => new HumanGridLayout(MapBase, size, HumanLayoutScale, sizeDoublingDivisor);
        public TileHuman[,] Grid { get; private set; }
        [Tooltip("Grid region: BoxCollider size/center and Transform scale define its width, length and surface.")]
        public Transform MapBase;
        public int Remaining { get; private set; }
        public int RunningCount => running.Count;
        public HumanNavigationGrid NavigationGrid { get; private set; }
        public HumanGridPathfinder Pathfinder { get; private set; }

        public void OnInit(LevelData data)
        {
            int size = data.size;
            Grid = new TileHuman[size, size];
            running.Clear();
            Remaining = 0;
            layout = CreateLayout(size);
            NavigationGrid = new HumanNavigationGrid(layout.Root, layout.Origin, layout.CellSize, size, navigationPadding);
            Pathfinder = new HumanGridPathfinder(NavigationGrid);
            if (Level.Instance != null && Level.Instance.WaitSlots != null)
            {
                foreach (WaitSlot slot in Level.Instance.WaitSlots.Slots) NavigationGrid.Include(slot.transform.position);
            }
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
                    humanCount++;
                    if (Random.Range(0, humanCount) == 0) selectedHuman = tile;

                }
            }
            NavigationGrid.SetStaticWalls(parkingWalls, staticWallPadding);
            if (selectedHuman != null) selectedHuman.SelectAsYou();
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
            isClearing = false;
        }

        public void UpdateNavigation(TileHuman human)
        {
            if (NavigationGrid == null || isClearing) return;
            bool blocked = human.isActiveAndEnabled && !human.HasBoarded && !human.IsBoarding && human.CurrentState == human.IdleState;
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
                if (!human.IsBoarding && human.CurrentState != human.RunState) continue;
                human.StopMovement();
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
