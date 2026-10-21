using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
namespace BusPuzzle3D
{
    internal sealed class HumanCongestionRoute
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

        private sealed class CrowdIndex
        {
            private struct Entry
            {
                internal HumanOrcaMath.Agent Agent;
                internal float2 Min, Max;
            }
            private struct Branch
            {
                internal float2 Min, Max;
                internal int Start, Count, Left, Right;
            }
            private sealed class EntryComparer : IComparer<Entry>
            {
                public int Compare(Entry a, Entry b) => (a.Min.x + a.Max.x).CompareTo(b.Min.x + b.Max.x);
            }
            private static readonly EntryComparer comparer = new EntryComparer();
            private Entry[] entries = System.Array.Empty<Entry>();
            private Branch[] branches = System.Array.Empty<Branch>();
            private int used;
            internal void Clear() => used = 0;
            internal void Build(List<HumanOrcaMath.Agent> agents, float horizon)
            {
                Clear();
                if (agents.Count < 16) return; // Small crowds are cheaper to scan directly.
                if (entries.Length < agents.Count)
                {
                    int capacity = Mathf.NextPowerOfTwo(agents.Count);
                    entries = new Entry[capacity];
                    branches = new Branch[capacity * 2];
                }
                for (int i = 0; i < agents.Count; i++)
                {
                    var agent = agents[i];
                    float2 end = agent.Position + agent.Velocity * horizon;
                    // Swept bounds include fast agents approaching from outside the current cell.
                    float extent = Mathf.Abs(agent.Radius) + .0001f;
                    entries[i] = new Entry { Agent = agent, Min = math.min(agent.Position, end) - extent, Max = math.max(agent.Position, end) + extent };
                }
                System.Array.Sort(entries, 0, agents.Count, comparer);
                BuildBranch(0, agents.Count);
            }
            private int BuildBranch(int start, int count)
            {
                int index = used++;
                var branch = new Branch { Start = start, Count = count, Min = entries[start].Min, Max = entries[start].Max };
                for (int i = start + 1; i < start + count; i++)
                {
                    branch.Min = math.min(branch.Min, entries[i].Min);
                    branch.Max = math.max(branch.Max, entries[i].Max);
                }
                if (count > 8)
                {
                    int half = count / 2;
                    branch.Left = BuildBranch(start, half);
                    branch.Right = BuildBranch(start + half, count - half);
                    branch.Count = 0;
                }
                branches[index] = branch;
                return index;
            }
            internal bool Ready => used > 0;
            internal bool Occupied(float2 point, float radius, int id, float arrival) => Query(0, point, radius, id, arrival);
            private bool Query(int index, float2 point, float radius, int id, float arrival)
            {
                var branch = branches[index];
                float extent = Mathf.Abs(radius) + .0001f;
                if (point.x < branch.Min.x - extent || point.x > branch.Max.x + extent || point.y < branch.Min.y - extent || point.y > branch.Max.y + extent) return false;
                if (branch.Count == 0) return Query(branch.Left, point, radius, id, arrival) || Query(branch.Right, point, radius, id, arrival);
                for (int i = branch.Start; i < branch.Start + branch.Count; i++)
                {
                    var other = entries[i].Agent;
                    if (other.Id != id && HumanOrcaMath.OccupiesAtArrival(point, radius, other, arrival)) return true;
                }
                return false;
            }
        }

        private bool SearchOccupied(Vector3 point, float arrival)
        {
            if (arrival > horizon) return false;
            if (!crowdIndex.Ready) return Occupied(point, arrival, radius, selfId, crowd, reservations, capturedAt, horizon);
            float2 position = new float2(point.x, point.z);
            if (crowdIndex.Occupied(position, radius, selfId, Mathf.Max(0f, arrival))) return true;
            for (int i = 0; i < reservations.Count; i++)
            {
                var other = reservations[i];
                float combinedRadius = radius + other.Radius;
                if (other.Id != selfId && Mathf.Abs(other.Arrival - (capturedAt + arrival)) < .15f && math.distancesq(position, other.Position) < combinedRadius * combinedRadius) return true;
            }
            return false;
        }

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
#endif
#if ENABLE_PROFILER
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

        internal static bool Occupied(Vector3 point, float arrival, float radius, int id, IReadOnlyList<HumanOrcaMath.Agent> agents, IReadOnlyList<Reservation> reserved, float now, float horizon)
        {
            if (arrival > horizon) return false;
            float2 position = new float2(point.x, point.z);

            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other.Id != id && HumanOrcaMath.OccupiesAtArrival(position, radius, other, arrival)) return true;
            }

            for (int i = 0; i < reserved.Count; i++)
            {
                var other = reserved[i];
                float combinedRadius = radius + other.Radius;
                if (other.Id != id && Mathf.Abs(other.Arrival - (now + arrival)) < .15f && math.distancesq(position, other.Position) < combinedRadius * combinedRadius) return true;
            }

            return false;
        }

        internal void Begin(HumanNavigationGrid navigationGrid, TileHuman owner, int id, Vector3 from, Vector3 destination, Vector3 blockedStep, float agentRadius, float travelSpeed, float lookAhead, IReadOnlyList<HumanOrcaMath.Agent> agents, IReadOnlyList<Reservation> reserved, float now)
        {
#if ENABLE_PROFILER
            using var marker = BeginMarker.Auto();
#endif
            Reset();
            grid = navigationGrid;
            human = owner;
            selfId = id;
            origin = from;
            target = destination;
            radius = agentRadius;
            speed = Mathf.Max(.1f, travelSpeed);
            horizon = Mathf.Max(.1f, lookAhead);
            capturedAt = now;
            start = grid.WorldToCell(from);
            goal = grid.WorldToCell(destination);
            blocked = grid.WorldToCell(blockedStep);
            version = grid.Version;
            bounds = grid.Bounds;

            if (blocked == goal)
            {
                Status = State.NoAlternative;
                return;
            }

            directionOffset = (int)(math.hash(new uint2((uint)id, 91u)) & 7u);
            for (int i = 0; i < agents.Count; i++) crowd.Add(agents[i]);
            for (int i = 0; i < reserved.Count; i++) reservations.Add(reserved[i]);
            crowdIndex.Build(crowd, horizon);
            costs[start] = 0f;
            Push(new Node { Cell = start, Cost = 0f, Score = Distance(origin, target) });
            Status = State.Searching;
        }

        internal void Advance(ref int budget, int slice = 16)
        {
#if ENABLE_PROFILER
            using var marker = AdvanceMarker.Auto();
#endif
            while (Status == State.Searching && budget > 0 && slice-- > 0)
            {
                if (heap.Count == 0)
                {
                    Status = State.NoAlternative;
                    return;
                }

                budget--;
                Node node = Pop();
                if (closed.Contains(node.Cell) || node.Cost > costs[node.Cell] + .00001f) continue;
                closed.Add(node.Cell);
                Vector3 from = node.Cell == start ? origin : grid.CellWorld(node.Cell, origin.y);

                if (node.Cell == goal && grid.CanTraverseRadius(from, target, human, radius))
                {
                    BuildPath();
                    return;
                }

                // Hết dung lượng chưa chứng minh rằng không tồn tại đường khác.
                if (costs.Count >= 8192)
                {
                    Status = State.Deferred;
                    return;
                }

                for (int k = 0; k < Directions.Length; k++)
                {
                    Vector2Int next = node.Cell + Directions[(k + directionOffset) & 7];
                    if (next == blocked || closed.Contains(next) || !grid.IsWalkable(next, human)) continue;
                    Vector3 point = grid.CellWorld(next, origin.y);
                    float cost = node.Cost + Distance(from, point);
                    if (costs.TryGetValue(next, out float old) && old <= cost + .00001f) continue;
                    if (!grid.CanTraverseRadius(from, point, human, radius)) continue;
                    if (SearchOccupied(point, cost / speed)) continue;
                    costs[next] = cost;
                    parents[next] = node.Cell;
                    Push(new Node { Cell = next, Cost = cost, Score = cost + Distance(point, target) });
                }
            }
        }

        private void BuildPath()
        {
            Vector2Int cell = goal;
            path.Add(target);

            while (cell != start)
            {
                path.Add(grid.CellWorld(cell, origin.y));
                cell = parents[cell];
            }

            path.Reverse();
            Status = State.Detour;
        }

        internal bool TryWaypoint(Vector3 position, out Vector3 waypoint)
        {
            waypoint = position;
            if (Status != State.Detour) return false;
            float threshold = Mathf.Max(.02f, grid.WorldCellSize * .15f);
            while (pathIndex < path.Count && Distance(position, path[pathIndex]) <= threshold) pathIndex++;

            if (pathIndex >= path.Count)
            {
                Reset();
                return false;
            }

            if (!grid.CanTraverseRadius(position, path[pathIndex], human, radius))
            {
                Status = State.Deferred;
                return false;
            }

            waypoint = path[pathIndex];
            return true;
        }

        private static float Distance(Vector3 a, Vector3 b) => HumanMovementMath.FlatDistance(a, b);

        private void Push(Node node)
        {
            int index = heap.Count;
            heap.Add(node);

            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (heap[parent].Score <= node.Score) break;
                heap[index] = heap[parent];
                index = parent;
            }

            heap[index] = node;
        }

        private Node Pop()
        {
            Node first = heap[0];
            Node last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return first;
            int index = 0;

            while (index * 2 + 1 < heap.Count)
            {
                int child = index * 2 + 1;
                if (child + 1 < heap.Count && heap[child + 1].Score < heap[child].Score) child++;
                if (last.Score <= heap[child].Score) break;
                heap[index] = heap[child];
                index = child;
            }

            heap[index] = last;
            return first;
        }
    }
}
