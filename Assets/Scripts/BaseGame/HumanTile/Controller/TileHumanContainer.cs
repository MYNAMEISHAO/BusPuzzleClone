using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHumanContainer : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float mapWidth = 8f;
        [SerializeField, Min(2)] private int navigationPadding = 6;
        [SerializeField] private bool drawNavigationGrid;
        private readonly HashSet<TileHuman> running = new HashSet<TileHuman>();
        private Vector3 cachedGridCenter;
        private float cellDistance;
        private bool isClearing;

        public float MapWidth => mapWidth;
        public TileHuman[,] Grid { get; private set; }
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
            cachedGridCenter = MapBase != null ? transform.InverseTransformPoint(MapBase.position) : Vector3.zero;
            cellDistance = Mathf.Max(.001f, data.distance);
            NavigationGrid = new HumanNavigationGrid(transform, CellPosition(0, 0), cellDistance, size, navigationPadding);
            Pathfinder = new HumanGridPathfinder(NavigationGrid);
            if (Level.Instance != null && Level.Instance.WaitSlots != null)
            {
                foreach (WaitSlot slot in Level.Instance.WaitSlots.Slots) NavigationGrid.Include(slot.transform.position);
            }
            TileHuman selectedHuman = null;
            int humanCount = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    TileHuman tile = SimplePool.Spawn<TileHuman>(GlobalPrefabConfig.Instance.HumanPrefab, transform);
                    tile.name = $"Human [{x}, {y}]";
                    tile.transform.localPosition = CellPosition(x, y);
                    tile.transform.localScale = Vector3.one * (8f / Mathf.Max(1, size));
                    tile.OnInit(x, y, data.colors[y * size + x], this);
                    Grid[x, y] = tile;
                    if (tile.isClear) continue;
                    Remaining++;
                    humanCount++;
                    if (Random.Range(0, humanCount) == 0) selectedHuman = tile;
                }
            }
            if (selectedHuman != null) selectedHuman.SelectAsYou();
        }

        public void ClearHumans()
        {
            isClearing = true;
            if (Grid != null)
            {
                foreach (TileHuman tile in Grid)
                {
                    if (tile != null) SimplePool.DeSpawn(tile.gameObject);
                }
            }
            running.Clear();
            Grid = null;
            NavigationGrid = null;
            Pathfinder = null;
            Remaining = 0;
            isClearing = false;
        }

        public Vector3 CellPosition(int x, int y)
        {
            float half = (Grid.GetLength(0) - 1) * .5f;
            return cachedGridCenter + new Vector3((x - half) * cellDistance, .1f, (y - half) * cellDistance);
        }

        public void CollectEligible(List<TileHuman> candidates)
        {
            candidates.Clear();
            if (Grid == null) return;
            int width = Grid.GetLength(0);
            int height = Grid.GetLength(1);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    TileHuman human = Grid[x, y];
                    if (human != null && human.CanDispatch)
                    {
                        candidates.Add(human);
                    }
                }
            }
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
            float height = transform.TransformPoint(cachedGridCenter).y + .12f;
            Vector3 right = transform.TransformVector(Vector3.right * cellDistance);
            Vector3 forward = transform.TransformVector(Vector3.forward * cellDistance);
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
