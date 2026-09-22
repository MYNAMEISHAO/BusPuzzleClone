using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public class TileHumanContainer : MonoBehaviour
    {
        [SerializeField, Min(1f)]
        private float mapWidth = 8f;
        public float MapWidth => mapWidth;
        public TileHuman[,] Grid { get; private set; }
        public Transform MapBase;
        private Vector3 cachedGridCenter;
        public int Remaining { get; private set; }
        public int RunningCount { get; private set; }
        private float cellDistance;
        public float WorldCellDistance => Mathf.Max(.001f, cellDistance *
            Mathf.Min(transform.TransformVector(Vector3.right).magnitude,
                      transform.TransformVector(Vector3.forward).magnitude));
        public HumanGridReservation Reservations { get; } = new HumanGridReservation();
        public HumanGridPathfinder Pathfinder { get; private set; }
        private readonly HashSet<TileHuman> running = new HashSet<TileHuman>();
        public void OnInit(LevelData data)
        {
            int size = data.size;
            Grid = new TileHuman[size, size];
            Reservations.Clear();
            Pathfinder = new HumanGridPathfinder(this);
            running.Clear();
            Remaining = 0;
            RunningCount = 0;
            cachedGridCenter = MapBase != null
                ? transform.InverseTransformPoint(MapBase.position)
                : Vector3.zero;
            cellDistance = data.distance;
            TileHuman selectedHuman = null;
            int humanCount = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    TileHuman tile = SimplePool.Spawn<TileHuman>(GlobalPrefabConfig.Instance.HumanPrefab, transform);
                    tile.name = $"Human [{x}, {y}]";
                    tile.transform.localPosition = CellPosition(x, y);
                    tile.transform.localScale = Vector3.one * (10f / Mathf.Max(1, data.size));
                    tile.OnInit(x, y, data.colors[y * data.size + x], this);
                    Grid[x, y] = tile;
                    if (!tile.isClear)
                    {
                        Remaining++;
                        humanCount++;
                        if (Random.Range(0, humanCount) == 0) selectedHuman = tile;
                    }
                }
            }
            if (selectedHuman != null) selectedHuman.SelectAsYou();
        }
        public void ClearHumans()
        {
            if (Grid != null)
            {
                foreach (var tile in Grid)
                {
                    if (tile == null) continue;
                    SimplePool.DeSpawn(tile.gameObject);
                }
            }
            Reservations.Clear();
            running.Clear();
            Grid = null;
            Remaining = 0;
            RunningCount = 0;
        }
        public Vector3 CellPosition(int x, int y)
        {
            float half = (Grid.GetLength(0) - 1) * 0.5f;
            Vector3 offset = new Vector3(
                (x - half) * cellDistance,
                0.1f,
                (y - half) * cellDistance
            );
            return cachedGridCenter + offset;
        }
        public bool IsInside(Vector2Int cell)
        {
            return Grid != null && cell.x >= 0 && cell.y >= 0 && cell.x < Grid.GetLength(0) && cell.y < Grid.GetLength(1);
        }
        public bool IsRouteCell(Vector2Int cell)
        {
            return Grid != null && cell.x >= -1 && cell.y >= -1 && cell.x <= Grid.GetLength(0) && cell.y <= Grid.GetLength(1);
        }
        public bool CanEnter(Vector2Int cell, TileHuman human)
        {
            if (!IsRouteCell(cell) || !Reservations.IsAvailable(cell, human)) return false;
            if (!IsInside(cell)) return true;
            TileHuman occupant = Grid[cell.x, cell.y];
            return occupant == null || occupant == human || occupant.isClear;
        }
        public Vector3 CellWorld(Vector2Int cell, float height)
        {
            Vector3 world = transform.TransformPoint(CellPosition(cell.x, cell.y));
            world.y = height;
            return world;
        }
        public bool TryGetExitGoal(Vector3 world, out Vector2Int goal)
        {
            goal = default;
            if (Grid == null || cellDistance <= 0f) return false;
            Vector3 local = transform.InverseTransformPoint(world) - cachedGridCenter;
            float halfX = (Grid.GetLength(0) - 1) * .5f;
            float halfY = (Grid.GetLength(1) - 1) * .5f;
            int x = Mathf.RoundToInt(local.x / cellDistance + halfX);
            int y = Mathf.RoundToInt(local.z / cellDistance + halfY);
            goal = new Vector2Int(Mathf.Clamp(x, -1, Grid.GetLength(0)), Mathf.Clamp(y, -1, Grid.GetLength(1)));
            return !IsInside(goal);
        }
        public void CollectEligible(List<TileHuman> candidates)
        {
            candidates.Clear();
            if (Grid == null) return;
            foreach (TileHuman human in Grid)
            {
                if (human != null && human.CanDispatch) candidates.Add(human);
            }
        }
        public void OnDispatched(TileHuman human)
        {
            if (running.Add(human)) RunningCount = running.Count;
        }
        public void OnBoarded(TileHuman human)
        {
            RemoveHuman(human);
        }
        public void OnHumanDisabled(TileHuman human)
        {
            RemoveHuman(human);
            NotifyGridChanged();
        }
        private void RemoveHuman(TileHuman human)
        {
            Reservations.Release(human);
            running.Remove(human);
            RunningCount = running.Count;
            if (Grid == null || !IsInside(new Vector2Int(human.x, human.y)) || Grid[human.x, human.y] != human) return;
            Grid[human.x, human.y] = null;
            if (human.color >= 0) Remaining = Mathf.Max(0, Remaining - 1);
        }
        public void NotifyGridChanged()
        {
            if (Level.Instance != null) Level.Instance.TriggerDispatchCheck();
        }
        public void StopAllRunningHumans()
        {
            if (Grid == null) return;
            foreach (var human in Grid)
            {
                if (human == null || human.HasBoarded) continue;
                if (human.IsBoarding || human.CurrentState == human.RunState)
                {
                    human.StopMovement();
                    human.ChangeState(human.IdleState);
                }
            }
        }
    }
}
