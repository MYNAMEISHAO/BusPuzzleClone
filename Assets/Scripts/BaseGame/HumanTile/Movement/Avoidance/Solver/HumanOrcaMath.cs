using Unity.Collections;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    internal static partial class HumanOrcaMath
    {
        internal struct Agent
        {
            public float2 Position, Velocity;
            public float Radius;
            public int Id;
            public int SnapshotIndex;
        }

        internal struct Line { public float2 Point, Direction; }

        internal struct StuckTracker
        {
            private bool sampled;
            private float2 anchor;
            private float elapsed;
            private int2 stuckCell;
            internal bool Bypass { get; private set; }
            internal void Tick(float2 position, int2 cell, bool wantsMovement, float dt, float timeout, float tolerance)
            {
                if (timeout <= 0) { this = default; return; }
                if (Bypass)
                {
                    if (math.all(cell == stuckCell)) return;
                    Bypass = false; anchor = position; elapsed = 0; sampled = true;
                    return;
                }
                if (!sampled || !wantsMovement || math.distancesq(position, anchor) > tolerance * tolerance)
                { anchor = position; elapsed = 0; sampled = true; return; }
                elapsed += math.max(0, dt);
                if (elapsed >= timeout) { Bypass = true; stuckCell = cell; }
            }
        }

        private const float Epsilon = 1e-6f;

        internal static float Det(float2 a, float2 b) => a.x * b.y - a.y * b.x;

        // Immediate swept disc clearance, not a prediction-horizon slowdown.
        internal static float LaneStepSpeed(Agent self, Agent other, float2 direction, float speed, float dt)
        {
            float2 offset = other.Position - self.Position;
            float ahead = math.dot(offset, direction);
            if (ahead <= 0) return speed; // Allow existing overlaps to separate forwards.
            float radius = self.Radius + other.Radius;
            float sidewaysSq = math.max(0, math.lengthsq(offset) - ahead * ahead);
            if (sidewaysSq >= radius * radius) return speed;
            float clearance = ahead - math.sqrt(math.max(0, radius * radius - sidewaysSq));
            return math.min(speed, math.max(0, clearance - radius * .02f) / math.max(.0001f, dt));
        }

        internal static bool OccupiesAtArrival(float2 point, float radius, Agent other, float arrival)
        {
            float combined = radius + other.Radius;
            return math.distancesq(point, other.Position + other.Velocity * math.max(0, arrival)) < combined * combined;
        }

        // Detect converging, broadly co-directed streams before they touch.
        internal static bool MergeConflict(Agent a, Agent b, float2 preferredA, float2 preferredB, float horizon)
        {
            float2 da = math.normalizesafe(preferredA), db = math.normalizesafe(preferredB);
            float alignment = math.dot(da, db);
            if (alignment < -.05f || alignment > .98f) return false;
            float2 relative = preferredA - preferredB, offset = b.Position - a.Position;
            float relativeSq = math.lengthsq(relative);
            if (relativeSq < Epsilon) return false;
            float time = math.dot(offset, relative) / relativeSq;
            float radius = (a.Radius + b.Radius) * 1.2f;
            return time > 0 && time < math.max(.1f, horizon)
                && math.lengthsq(offset - relative * time) < radius * radius;
        }

        internal static int MergeLeader(Agent a, Agent b, float2 preferredA, float2 preferredB)
        {
            float2 forward = math.normalizesafe(math.normalizesafe(preferredA) + math.normalizesafe(preferredB));
            float progress = math.dot(a.Position - b.Position, forward);
            return math.abs(progress) > (a.Radius + b.Radius) * .15f
                ? (progress > 0 ? a.Id : b.Id) : math.min(a.Id, b.Id);
        }

        internal static float MergeYieldScale(Agent follower, Agent leader, float2 preferred, float horizon)
        {
            float speed = math.length(preferred);
            if (speed < Epsilon) return 1;
            float gap = math.max(0, math.distance(follower.Position, leader.Position)
                - (follower.Radius + leader.Radius) * 1.2f);
            return math.saturate(gap / (speed * math.max(.1f, horizon)));
        }

        // A preference only: the ORCA solve still has final authority over velocity.
        internal static float2 SpreadPreference(Agent self, float2 preferred,
            ref FixedList4096Bytes<Agent> neighbours, ref FixedList4096Bytes<Line> walls,
            float spacing, float strength, float deltaTime)
        {
            float speed = math.length(preferred);
            if (speed < Epsilon || strength <= 0 || neighbours.Length == 0) return preferred;
            float2 forward = preferred / speed;
            float2 side = new float2(-forward.y, forward.x);
            float pressure = 0;
            for (int i = 0; i < neighbours.Length; i++)
            {
                Agent other = neighbours[i];
                float2 offset = other.Position - self.Position;
                float range = (self.Radius + other.Radius) * math.max(1f, spacing);
                float longitudinal = math.abs(math.dot(offset, forward));
                float lateral = math.dot(offset, side);
                // Include a short section ahead/behind, not the entire flow towards the car.
                float weight = math.saturate(1f - longitudinal / (range * 2f))
                    * math.saturate(1f - math.abs(lateral) / range);
                if (weight <= 0) continue;
                float sign;
                if (math.abs(lateral) > range * .05f) sign = -math.sign(lateral);
                else
                {
                    // Stable per-agent handedness breaks a perfectly straight train;
                    // instance-ID parity alone often gives every Unity object the same side.
                    uint hash = math.hash(new uint2((uint)self.Id, 0x9e3779b9u));
                    sign = (hash & 1u) == 0 ? -1f : 1f;
                }
                pressure += sign * weight;
            }
            float lateralSpeed = math.clamp(pressure, -1f, 1f) * speed * math.saturate(strength);
            // Smooth the preference using the actual prior velocity, never smooth the safe result.
            float blend = 1f - math.exp(-math.max(0f, deltaTime) * 12f);
            lateralSpeed = math.lerp(math.dot(self.Velocity, side), lateralSpeed, blend);
            lateralSpeed = math.clamp(lateralSpeed, -speed * strength, speed * strength);
            float2 delta = side * lateralSpeed;
            float fraction = 1f;
            for (int i = 0; i < walls.Length; i++)
            {
                Line wall = walls[i];
                float slope = -Det(wall.Direction, delta);
                if (slope > Epsilon)
                    fraction = math.min(fraction, math.max(0f, -Det(wall.Direction, wall.Point - preferred)) / slope);
            }
            return math.normalizesafe(preferred + delta * fraction, forward) * speed;
        }

    }
}
