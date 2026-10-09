using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    // Incremental A* only for a predicted blocked step. Buffers survive pooling/reset.
    // Shortest-length search with an estimated arrival per cell. Dynamic occupancy is approximate:
    // this single-label search is not a time-expanded planner or a proof of future optimality.
    internal sealed class HumanCongestionRoute
    {
        internal enum State { Clear, Searching, Detour, NoAlternative, Deferred }
        internal struct Reservation { public int Id; public float2 Position; public float Radius, Arrival; }
        private struct Node { public Vector2Int Cell; public float Cost, Score; }
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(0,-1), new Vector2Int(-1,0), new Vector2Int(1,0), new Vector2Int(0,1),
            new Vector2Int(-1,-1), new Vector2Int(1,-1), new Vector2Int(-1,1), new Vector2Int(1,1) };
        private readonly List<Node> heap = new List<Node>(128);
        private readonly Dictionary<Vector2Int, float> costs = new Dictionary<Vector2Int, float>(128);
        private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>(128);
        private readonly HashSet<Vector2Int> closed = new HashSet<Vector2Int>();
        private readonly List<Vector3> path = new List<Vector3>(32);
        private readonly List<HumanOrcaMath.Agent> crowd = new List<HumanOrcaMath.Agent>(128);
        private readonly List<Reservation> reservations = new List<Reservation>(32);
        private HumanNavigationGrid grid;
        private TileHuman human;
        private Vector2Int start, goal, blocked;
        private Vector3 origin, target;
        private int version, directionOffset, pathIndex;
        private RectInt bounds;
        private float radius, speed, horizon, capturedAt;
        private int selfId;
        internal State Status { get; private set; }
        internal bool Matches(HumanNavigationGrid value, Vector3 destination) => grid == value
            && version == value.Version && bounds.Equals(value.Bounds) && (destination - target).sqrMagnitude < .0001f;
        internal void Reset()
        {
            Status = State.Clear;
            heap.Clear(); costs.Clear(); parents.Clear(); closed.Clear(); path.Clear(); crowd.Clear(); reservations.Clear();
            grid = null; human = null; pathIndex = 0;
        }
        internal static bool Occupied(Vector3 point, float arrival, float radius, int id,
            IReadOnlyList<HumanOrcaMath.Agent> agents, IReadOnlyList<Reservation> reserved, float now, float horizon)
        {
            // Beyond the trustworthy prediction window do not freeze distant people into walls.
            if (arrival > horizon) return false;
            float2 p = new float2(point.x, point.z);
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other.Id != id && HumanOrcaMath.OccupiesAtArrival(p, radius, other, arrival)) return true;
            }
            for (int i = 0; i < reserved.Count; i++)
            {
                var other = reserved[i];
                if (other.Id != id && Mathf.Abs(other.Arrival - (now + arrival)) < .15f
                    && math.distancesq(p, other.Position) < (radius + other.Radius) * (radius + other.Radius)) return true;
            }
            return false;
        }
        internal void Begin(HumanNavigationGrid navigationGrid, TileHuman owner, int id, Vector3 from,
            Vector3 destination, Vector3 blockedStep, float agentRadius, float travelSpeed, float lookAhead,
            IReadOnlyList<HumanOrcaMath.Agent> agents, IReadOnlyList<Reservation> reserved, float now)
        {
            Reset(); grid = navigationGrid; human = owner; selfId = id;
            origin = from; target = destination; radius = agentRadius; speed = Mathf.Max(.1f, travelSpeed);
            horizon = Mathf.Max(.1f, lookAhead); capturedAt = now;
            start = grid.WorldToCell(from); goal = grid.WorldToCell(destination); blocked = grid.WorldToCell(blockedStep);
            version = grid.Version; bounds = grid.Bounds;
            if (blocked == goal) { Status = State.NoAlternative; return; }
            directionOffset = (int)(math.hash(new uint2((uint)id, 91u)) & 7u);
            for (int i = 0; i < agents.Count; i++) crowd.Add(agents[i]);
            for (int i = 0; i < reserved.Count; i++) reservations.Add(reserved[i]);
            costs[start] = 0;
            Push(new Node { Cell = start, Cost = 0, Score = Distance(origin, target) });
            Status = State.Searching;
        }
        internal void Advance(ref int budget, int slice = 16)
        {
            while (Status == State.Searching && budget > 0 && slice-- > 0)
            {
                if (heap.Count == 0) { Status = State.NoAlternative; return; }
                budget--;
                Node node = Pop();
                if (closed.Contains(node.Cell) || node.Cost > costs[node.Cell] + .00001f) continue;
                closed.Add(node.Cell);
                Vector3 from = node.Cell == start ? origin : grid.CellWorld(node.Cell, origin.y);
                if (node.Cell == goal && grid.CanTraverseRadius(from, target, human, radius))
                {
                    Vector2Int cell = goal;
                    path.Add(target);
                    while (cell != start) { path.Add(grid.CellWorld(cell, origin.y)); cell = parents[cell]; }
                    path.Reverse(); Status = State.Detour; return;
                }
                // A storage cap is an incomplete search, never proof that no route exists.
                if (costs.Count >= 8192) { Status = State.Deferred; return; }
                for (int k = 0; k < 8; k++)
                {
                    Vector2Int next = node.Cell + Directions[(k + directionOffset) & 7];
                    if (next == blocked || closed.Contains(next) || !grid.IsWalkable(next, human)) continue;
                    Vector3 point = grid.CellWorld(next, origin.y);
                    float cost = node.Cost + Distance(from, point);
                    if (costs.TryGetValue(next, out float old) && old <= cost + .00001f) continue;
                    if (!grid.CanTraverseRadius(from, point, human, radius)) continue;
                    if (Occupied(point, cost / speed, radius, selfId, crowd, reservations, capturedAt, horizon)) continue;
                    costs[next] = cost; parents[next] = node.Cell;
                    Push(new Node { Cell = next, Cost = cost, Score = cost + Distance(point, target) });
                }
            }
        }
        internal bool TryWaypoint(Vector3 position, out Vector3 waypoint)
        {
            waypoint = position;
            if (Status != State.Detour) return false;
            float threshold = Mathf.Max(.02f, grid.WorldCellSize * .15f);
            while (pathIndex < path.Count && Distance(position, path[pathIndex]) <= threshold) pathIndex++;
            if (pathIndex >= path.Count) { Reset(); return false; }
            // Reconnect a moving agent to the stored route, without skipping back through the blocked cell.
            if (!grid.CanTraverseRadius(position, path[pathIndex], human, radius))
            {
                Status = State.Deferred; return false;
            }
            waypoint = path[pathIndex]; return true;
        }
        private static float Distance(Vector3 a, Vector3 b) => HumanMovementMath.FlatDistance(a, b);
        private void Push(Node node)
        {
            int i = heap.Count; heap.Add(node);
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (heap[parent].Score <= node.Score) break;
                heap[i] = heap[parent]; i = parent;
            }
            heap[i] = node;
        }
        private Node Pop()
        {
            Node first = heap[0], last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return first;
            int i = 0;
            while (i * 2 + 1 < heap.Count)
            {
                int child = i * 2 + 1;
                if (child + 1 < heap.Count && heap[child + 1].Score < heap[child].Score) child++;
                if (last.Score <= heap[child].Score) break;
                heap[i] = heap[child]; i = child;
            }
            heap[i] = last; return first;
        }
    }
}
