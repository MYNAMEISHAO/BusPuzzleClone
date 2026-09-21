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
        private bool[,] clear;
        private bool[,] eligible;

        public void OnInit(LevelData data)
        {
            int size = data.size;

            Grid = new TileHuman[size, size];
            clear = new bool[size, size];
            eligible = new bool[size, size];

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
                        if(Random.Range(0,humanCount)==0) selectedHuman=tile;
                    }
                }
            }
            if(selectedHuman!=null)selectedHuman.SelectAsYou();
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

        public List<Vector3> BuildExitRoute(TileHuman human)
        {
            int size=Grid.GetLength(0);
            var free=new bool[size,size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)free[x,y]=Grid[x,y] == null || Grid[x,y].isClear;
            if(!GridExitPath.TryFind(free,human.x,human.y,out var cells))return null;
            var result=new List<Vector3>();
            for(int i=1;i<cells.Count;i++)
            {
                var p=transform.TransformPoint(CellPosition(cells[i].x,cells[i].y));
                p.y=human.transform.position.y;
                result.Add(p);
            }
            return result;
        }

        public void CollectEligible(List<TileHuman> candidates)
        {
            candidates.Clear();
            int size = Grid.GetLength(0);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    clear[x, y] = Grid[x, y] == null || Grid[x, y].isClear;
                }
            }
            GridEligibility.Fill(clear, eligible);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var tile = Grid[x, y];

                    if (tile != null && eligible[x, y] && tile.CanDispatch) candidates.Add(tile);
                }
            }
        }

        public void OnDispatched()
        {
            RunningCount++;
        }

        public void OnBoarded(TileHuman human)
        {
            if (Grid != null && Grid[human.x, human.y] == human) Grid[human.x, human.y] = null;
            RunningCount--;
            Remaining--;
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


