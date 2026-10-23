using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
namespace BusPuzzle3D
{
    internal sealed partial class HumanCongestionRoute
    {
        internal enum State { Clear, Searching, Detour, NoAlternative, Deferred }

        internal struct Reservation
        {
            public int Id;
            public float2 Position;
            public float Radius, Arrival;
        }

        private struct Node
        {
            public Vector2Int Cell;
            public float Cost, Score;
        }

        private static readonly Vector2Int[] Directions = { new Vector2Int(0, -1), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1) };

        private readonly List<Node> heap = new List<Node>(128);

        private readonly Dictionary<Vector2Int, float> costs = new Dictionary<Vector2Int, float>(128);

        private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>(128);

        private readonly HashSet<Vector2Int> closed = new HashSet<Vector2Int>();

        private readonly List<Vector3> path = new List<Vector3>(32);

        private readonly List<HumanOrcaMath.Agent> crowd = new List<HumanOrcaMath.Agent>(128);

        private readonly List<Reservation> reservations = new List<Reservation>(32);

        // A frozen broad phase for this search only; live waypoint validation still uses the latest snapshot.
        private readonly CrowdIndex crowdIndex = new CrowdIndex();

        private HumanNavigationGrid grid;

        private TileHuman human;

        private Vector2Int start, goal, blocked;

        private Vector3 origin, target;

        private RectInt bounds;

        private int version, directionOffset, pathIndex, selfId;

        private float radius, speed, horizon, capturedAt;

        internal State Status { get; private set; }

        internal bool Matches(HumanNavigationGrid value, Vector3 destination) => grid == value && version == value.Version && bounds.Equals(value.Bounds) && (destination - target).sqrMagnitude < .0001f;

#if ENABLE_PROFILER
        private static readonly ProfilerMarker BeginMarker = new ProfilerMarker("Human.Path.Detour.Begin");

        private static readonly ProfilerMarker AdvanceMarker = new ProfilerMarker("Human.Path.Detour.Advance");

#endif
        internal void Reset()
        {
            Status = State.Clear;
            heap.Clear();
            costs.Clear();
            parents.Clear();
            closed.Clear();
            path.Clear();
            crowd.Clear();
            crowdIndex.Clear();
            reservations.Clear();
            grid = null;
            human = null;
            pathIndex = 0;
        }

    }
}
