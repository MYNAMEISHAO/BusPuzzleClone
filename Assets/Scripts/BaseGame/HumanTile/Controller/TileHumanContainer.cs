using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHumanContainer : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float mapWidth = 8f;

        public float MapWidth => mapWidth;
        public TileHuman[,] Grid { get; private set; }
        public Transform MapBase;
        public int Remaining { get; private set; }
        public int RunningCount { get; private set; }
        public int GridVersion { get; private set; }
        public HumanGridPathfinder Pathfinder { get; private set; }

        private Vector3 cachedGridCenter;
        private float cellDistance;
        private bool isClearing;

        private readonly HashSet<TileHuman> running = new HashSet<TileHuman>();

        public float WorldCellDistance => Mathf.Max(
            .001f,
            cellDistance * Mathf.Min(
                transform.TransformVector(Vector3.right).magnitude,
                transform.TransformVector(Vector3.forward).magnitude
            )
        );

        public void OnInit(LevelData data)
        {
            int size = data.size;

            Grid = new TileHuman[size, size];
            Pathfinder = new HumanGridPathfinder(this);

            running.Clear();

            Remaining = 0;
            RunningCount = 0;
            GridVersion = 0;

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
                    TileHuman tile = SimplePool.Spawn<TileHuman>(
                        GlobalPrefabConfig.Instance.HumanPrefab,
                        transform
                    );

                    tile.name = $"Human [{x}, {y}]";
                    tile.transform.localPosition = CellPosition(x, y);
                    tile.transform.localScale = Vector3.one * (10f / Mathf.Max(1, data.size));

                    tile.OnInit(
                        x,
                        y,
                        data.colors[y * data.size + x],
                        this
                    );

                    Grid[x, y] = tile;

                    if (tile.isClear) continue;

                    Remaining++;
                    humanCount++;

                    if (Random.Range(0, humanCount) == 0)
                    {
                        selectedHuman = tile;
                    }
                }
            }

            if (selectedHuman != null)
            {
                selectedHuman.SelectAsYou();
            }
        }

        public void ClearHumans()
        {
            isClearing = true;

            if (Grid != null)
            {
                foreach (TileHuman tile in Grid)
                {
                    if (tile == null) continue;
                    SimplePool.DeSpawn(tile.gameObject);
                }
            }

            running.Clear();

            Grid = null;
            Pathfinder = null;

            Remaining = 0;
            RunningCount = 0;
            GridVersion = 0;

            isClearing = false;
        }

        public Vector3 CellPosition(int x, int y)
        {
            float half = (Grid.GetLength(0) - 1) * .5f;

            Vector3 offset = new Vector3(
                (x - half) * cellDistance,
                .1f,
                (y - half) * cellDistance
            );

            return cachedGridCenter + offset;
        }

        public Vector3 CellWorld(Vector2Int cell, float height)
        {
            Vector3 world = transform.TransformPoint(
                CellPosition(cell.x, cell.y)
            );

            world.y = height;

            return world;
        }

        public bool IsInside(Vector2Int cell)
        {
            if (Grid == null) return false;
            if (cell.x < 0) return false;
            if (cell.y < 0) return false;
            if (cell.x >= Grid.GetLength(0)) return false;
            if (cell.y >= Grid.GetLength(1)) return false;

            return true;
        }

        public bool IsRouteCell(Vector2Int cell)
        {
            if (Grid == null) return false;
            if (cell.x < -1) return false;
            if (cell.y < -1) return false;
            if (cell.x > Grid.GetLength(0)) return false;
            if (cell.y > Grid.GetLength(1)) return false;

            return true;
        }

        public bool CanPathThrough(Vector2Int cell, TileHuman human)
        {
            if (!IsRouteCell(cell)) return false;
            if (!IsInside(cell)) return true;

            TileHuman occupant = Grid[cell.x, cell.y];

            if (occupant == null) return true;
            if (occupant == human) return true;
            if (occupant.isClear) return true;

            return false;
        }

        public bool IsWorldInsideGrid(Vector3 world)
        {
            if (Grid == null) return false;
            if (cellDistance <= 0f) return false;

            Vector3 local = transform.InverseTransformPoint(world);
            local -= cachedGridCenter;

            float halfX = Grid.GetLength(0) * cellDistance * .5f;
            float halfY = Grid.GetLength(1) * cellDistance * .5f;

            if (Mathf.Abs(local.x) > halfX) return false;
            if (Mathf.Abs(local.z) > halfY) return false;

            return true;
        }

        public bool TryWorldToCell(Vector3 world, out Vector2Int cell)
        {
            cell = default;

            if (!IsWorldInsideGrid(world)) return false;

            Vector3 local = transform.InverseTransformPoint(world);
            local -= cachedGridCenter;

            float halfX = (Grid.GetLength(0) - 1) * .5f;
            float halfY = (Grid.GetLength(1) - 1) * .5f;

            int x = Mathf.RoundToInt(local.x / cellDistance + halfX);
            int y = Mathf.RoundToInt(local.z / cellDistance + halfY);

            x = Mathf.Clamp(x, 0, Grid.GetLength(0) - 1);
            y = Mathf.Clamp(y, 0, Grid.GetLength(1) - 1);

            cell = new Vector2Int(x, y);

            return true;
        }

        public void CollectEligible(List<TileHuman> candidates)
        {
            candidates.Clear();

            if (Grid == null) return;

            foreach (TileHuman human in Grid)
            {
                if (human == null) continue;
                if (!human.CanDispatch) continue;

                candidates.Add(human);
            }
        }

        public void OnDispatched(TileHuman human)
        {
            if (!running.Add(human)) return;

            RunningCount = running.Count;
        }

        public void OnBoarded(TileHuman human)
        {
            RemoveHuman(human);
        }

        public void OnHumanDisabled(TileHuman human)
        {
            bool boarded = human != null && human.HasBoarded;

            RemoveHuman(human);

            if (isClearing) return;
            if (boarded) return;

            NotifyGridChanged();
        }

        private void RemoveHuman(TileHuman human)
        {
            if (human == null) return;

            running.Remove(human);

            RunningCount = running.Count;

            Vector2Int cell = new Vector2Int(human.x, human.y);

            if (Grid == null) return;
            if (!IsInside(cell)) return;
            if (Grid[cell.x, cell.y] != human) return;

            Grid[cell.x, cell.y] = null;

            if (human.color >= 0)
            {
                Remaining = Mathf.Max(0, Remaining - 1);
            }
        }

        public void NotifyGridChanged()
        {
            GridVersion++;

            if (Level.Instance == null) return;
            if (!Level.Instance.isActiveAndEnabled) return;

            Level.Instance.TriggerDispatchCheck();
        }

        public void StopAllRunningHumans()
        {
            if (Grid == null) return;

            foreach (TileHuman human in Grid)
            {
                if (human == null) continue;
                if (human.HasBoarded) continue;

                if (human.IsBoarding || human.CurrentState == human.RunState)
                {
                    human.StopMovement();
                    human.ChangeState(human.IdleState);
                }
            }
        }
    }
}