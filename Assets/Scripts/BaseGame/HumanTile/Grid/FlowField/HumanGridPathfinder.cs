using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanGridPathfinder
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker FieldMarker = new Unity.Profiling.ProfilerMarker("Human.Path.FlowField");

        private static readonly Unity.Profiling.ProfilerMarker RelaxMarker = new Unity.Profiling.ProfilerMarker("Human.Path.FlowField.Incremental");

#endif
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };

        private static readonly Vector2Int[] EightDirections = {
            Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up,
            new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
        };

        private readonly HumanNavigationGrid grid;

        // Each goal owns its distances. Stamps let pooled buffers reset without clearing all cells.
        private sealed class IntegrationField
        {
            internal int[] Distances = System.Array.Empty<int>();
            private int[] stamps = System.Array.Empty<int>();
            private int generation;
            private RectInt bounds;
            internal void Reset(RectInt value)
            {
                bounds = value;
                int count = checked(value.width * value.height);
                if (Distances.Length < count) { Distances = new int[count]; stamps = new int[count]; generation = 0; }
                if (generation == int.MaxValue) { System.Array.Clear(stamps, 0, stamps.Length); generation = 0; }
                generation++;
            }
            internal bool Has(int index) => stamps[index] == generation;
            internal void Set(int index, int cost) { stamps[index] = generation; Distances[index] = cost; }
            public bool TryGetValue(Vector2Int cell, out int cost)
            {
                cost = 0;
                if (!bounds.Contains(cell)) return false;
                int index = (cell.y - bounds.yMin) * bounds.width + cell.x - bounds.xMin;
                if (!Has(index)) return false;
                cost = Distances[index];
                return true;
            }
            public bool ContainsKey(Vector2Int cell) => TryGetValue(cell, out _);
        }

        private readonly Dictionary<Vector2Int, IntegrationField> reachableByGoal = new Dictionary<Vector2Int, IntegrationField>();

        private readonly Stack<IntegrationField> spareReachable = new Stack<IntegrationField>();

        private int reachableVersion = -1;

        private int reachableBlockingVersion = -1;

        private readonly HashSet<Vector2Int> openedCells = new HashSet<Vector2Int>();

        private bool[] queued = System.Array.Empty<bool>();

        private int relaxHead, relaxTail, relaxCount;

        private RectInt reachableBounds;

        private int[] frontier = System.Array.Empty<int>();

        // Lazy shared topology: 0 = unknown; walkability 1 = blocked, 2 = open.
        private byte[] walkability = System.Array.Empty<byte>();

        private byte[] edges = System.Array.Empty<byte>();

        private readonly List<TileHuman> exitCandidates = new List<TileHuman>();

        public HumanGridPathfinder(HumanNavigationGrid grid)
        {
            this.grid = grid;
            // Grid and pathfinder share the level lifetime; no static subscription survives reset.
            grid.HumanCellOpened += OnHumanCellOpened;
        }

        private void OnHumanCellOpened(Vector2Int cell)
        {
            if (reachableByGoal.Count > 0) openedCells.Add(cell);
        }

        private void RecycleReachable()
        {
            foreach (var reachable in reachableByGoal.Values)
            {
                spareReachable.Push(reachable);
            }
            reachableByGoal.Clear();
        }

    }
}
