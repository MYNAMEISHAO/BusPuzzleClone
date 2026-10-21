using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // One reusable position snapshot per physics tick, shared by all avoidance scans.
    internal static class HumanNeighbourGrid
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker SnapshotMarker = new Unity.Profiling.ProfilerMarker("Human.Neighbours.RebuildSnapshot");
#endif
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker QueryMarker = new Unity.Profiling.ProfilerMarker("Human.Neighbours.Query");
#endif
        internal struct Neighbour
        {
            public TileHuman Human;
            public Vector3 Position, Velocity;
            public float Radius;
            public int Layers;
            public int Id;
        }
        private const float CellSize = 2f;
        private static readonly HashSet<HumanAvoidanceSensor> sensors = new HashSet<HumanAvoidanceSensor>();
        private static readonly Dictionary<Vector2Int, List<Neighbour>> cells = new Dictionary<Vector2Int, List<Neighbour>>();
        private static readonly Stack<List<Neighbour>> spareLists = new Stack<List<Neighbour>>();
        private static double snapshotTime = double.NaN;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            sensors.Clear(); cells.Clear(); spareLists.Clear(); snapshotTime = double.NaN;
        }
        internal static void Register(HumanAvoidanceSensor sensor)
        {
            if (sensors.Add(sensor)) snapshotTime = double.NaN;
        }
        internal static void Unregister(HumanAvoidanceSensor sensor)
        {
            if (sensors.Remove(sensor)) snapshotTime = double.NaN;
        }
        internal static void InvalidateSnapshot() => snapshotTime = double.NaN;
        private static Vector2Int Cell(Vector3 position) => new Vector2Int(Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
        internal static void Collect(Vector3 origin, float radius, int mask, List<Neighbour> result)
        {
#if ENABLE_PROFILER
            using var profileScope = QueryMarker.Auto();
#endif
            result.Clear();
            if (snapshotTime != Time.fixedTimeAsDouble)
            {
#if ENABLE_PROFILER
                using var snapshotScope = SnapshotMarker.Auto();
#endif
                foreach (var list in cells.Values) { list.Clear(); spareLists.Push(list); }
                cells.Clear();
                foreach (var sensor in sensors)
                {
                    if (sensor == null || !sensor.TryGetNeighbour(out Neighbour entry)) continue;
                    Vector2Int key = Cell(entry.Position);
                    if (!cells.TryGetValue(key, out var list))
                    {
                        list = spareLists.Count > 0 ? spareLists.Pop() : new List<Neighbour>(16);
                        cells.Add(key, list);
                    }
                    list.Add(entry);
                }
                snapshotTime = Time.fixedTimeAsDouble;
            }
            Vector2Int min = Cell(origin - Vector3.one * radius), max = Cell(origin + Vector3.one * radius);
            float squaredRadius = radius * radius;
            for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
            {
                // Reject whole buckets outside the circle, retaining a conservative boundary margin.
                float dx = Mathf.Max(0f, Mathf.Max(x * CellSize - origin.x, origin.x - (x + 1) * CellSize));
                float dz = Mathf.Max(0f, Mathf.Max(z * CellSize - origin.z, origin.z - (z + 1) * CellSize));
                if (dx * dx + dz * dz > squaredRadius + .0001f) continue;
                if (!cells.TryGetValue(new Vector2Int(x, z), out var list)) continue;
                foreach (var entry in list)
                {
                    Vector3 delta = entry.Position - origin;
                    delta.y = 0f;
                    if ((entry.Layers & mask) != 0 && delta.sqrMagnitude <= squaredRadius) result.Add(entry);
                }
            }
        }
    }
}
