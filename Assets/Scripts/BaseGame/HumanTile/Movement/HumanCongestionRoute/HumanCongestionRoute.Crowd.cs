using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Unity.Profiling;
namespace BusPuzzle3D
{
    internal sealed partial class HumanCongestionRoute
    {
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

    }
}
