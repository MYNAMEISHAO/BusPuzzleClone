using Unity.Collections;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    // Planar ORCA half-planes followed by a bounded 2D linear program.
    // Each moving agent takes half the relative-velocity correction.
    internal static class HumanOrcaMath
    {
        internal struct Agent
        {
            public float2 Position, Velocity;
            public float Radius;
            public int Id;
        }
        internal struct Line { public float2 Point, Direction; }
        private const float Epsilon = 1e-6f;
        internal static float Det(float2 a, float2 b) => a.x * b.y - a.y * b.x;
        internal static Line Constraint(Agent self, Agent other, float horizon, float dt)
        {
            float2 p = other.Position - self.Position;
            float2 v = self.Velocity - other.Velocity;
            float radius = self.Radius + other.Radius;
            float distSq = math.lengthsq(p), radiusSq = radius * radius;
            float2 direction, correction;
            if (distSq > radiusSq)
            {
                float inv = 1f / math.max(.05f, horizon);
                float2 w = v - p * inv;
                float wSq = math.lengthsq(w), dot = math.dot(w, p);
                if (dot < 0 && dot * dot > radiusSq * wSq)
                {
                    float length = math.sqrt(wSq);
                    float2 unit = math.normalizesafe(w);
                    direction = new float2(unit.y, -unit.x);
                    correction = (radius * inv - length) * unit;
                }
                else
                {
                    float leg = math.sqrt(math.max(0, distSq - radiusSq));
                    direction = Det(p, w) > 0
                        ? new float2(p.x * leg - p.y * radius, p.x * radius + p.y * leg) / distSq
                        : -new float2(p.x * leg + p.y * radius, -p.x * radius + p.y * leg) / distSq;
                    correction = math.dot(v, direction) * direction - v;
                }
            }
            else
            {
                float inv = 1f / math.max(.0001f, dt);
                float2 w = v - p * inv;
                float length = math.length(w);
                float2 unit = length > Epsilon ? w / length
                    : distSq > Epsilon ? -math.normalize(p)
                    : new float2(self.Id < other.Id ? -1f : 1f, 0);
                direction = new float2(unit.y, -unit.x);
                correction = (radius * inv - length) * unit;
            }
            return new Line { Point = self.Velocity + correction * .5f, Direction = direction };
        }
        private static bool OnLine(ref FixedList4096Bytes<Line> lines, int index, float radius,
            float2 preferred, bool directional, ref float2 result)
        {
            Line line = lines[index];
            float dot = math.dot(line.Point, line.Direction);
            float discriminant = dot * dot + radius * radius - math.lengthsq(line.Point);
            if (discriminant < 0) return false;
            float root = math.sqrt(discriminant), left = -dot - root, right = -dot + root;
            for (int i = 0; i < index; i++)
            {
                float denominator = Det(line.Direction, lines[i].Direction);
                float numerator = Det(lines[i].Direction, line.Point - lines[i].Point);
                if (math.abs(denominator) <= Epsilon)
                {
                    if (numerator < 0) return false;
                    continue;
                }
                float t = numerator / denominator;
                if (denominator >= 0) right = math.min(right, t);
                else left = math.max(left, t);
                if (left > right) return false;
            }
            float coordinate = directional ? (math.dot(preferred, line.Direction) > 0 ? right : left)
                : math.clamp(math.dot(line.Direction, preferred - line.Point), left, right);
            result = line.Point + coordinate * line.Direction;
            return true;
        }
        private static int LinearProgram(ref FixedList4096Bytes<Line> lines, float radius,
            float2 preferred, bool directional, ref float2 result)
        {
            result = directional ? preferred * radius
                : math.lengthsq(preferred) > radius * radius ? math.normalizesafe(preferred) * radius : preferred;
            for (int i = 0; i < lines.Length; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - result) <= 0) continue;
                float2 previous = result;
                if (!OnLine(ref lines, i, radius, preferred, directional, ref result))
                { result = previous; return i; }
            }
            return lines.Length;
        }
        internal static Line WallConstraint(float2 outwardNormal, float clearance, float horizon)
        {
            float2 normal = math.normalizesafe(outwardNormal);
            return new Line { Point = -normal * (math.max(0, clearance) / math.max(.0001f, horizon)),
                Direction = new float2(normal.y, -normal.x) };
        }
        internal static float2 Solve(ref FixedList4096Bytes<Line> lines, float2 preferred, float maxSpeed, int wallCount = 0, float minSpeed = 0f)
        {
            float radius = math.max(0, maxSpeed);
            // Break perfectly symmetric head-on deadlocks with a small, consistent
            // handed preference. Unconstrained following keeps its exact velocity.
            for (int i = wallCount; i < lines.Length; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - preferred) <= Epsilon) continue;
                preferred += new float2(preferred.y, -preferred.x) * .02f;
                break;
            }
            float2 result = float2.zero;
            int failed = LinearProgram(ref lines, radius, preferred, false, ref result);
            if (failed < wallCount) return float2.zero;
            // Infeasible dense/overlapping crowds: minimize constraint violation
            // instead of dropping all constraints or producing an unbounded velocity.
            float violation = 0;
            for (int i = failed; i < lines.Length; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - result) <= violation) continue;
                FixedList4096Bytes<Line> projected = default;
                // Walls take full responsibility and remain hard constraints even
                // when moving-agent constraints cannot all be satisfied.
                for (int j = 0; j < wallCount; j++) projected.Add(lines[j]);
                for (int j = wallCount; j < i; j++)
                {
                    float determinant = Det(lines[i].Direction, lines[j].Direction);
                    float2 point;
                    if (math.abs(determinant) <= Epsilon)
                    {
                        if (math.dot(lines[i].Direction, lines[j].Direction) > 0) continue;
                        point = (lines[i].Point + lines[j].Point) * .5f;
                    }
                    else point = lines[i].Point +
                        Det(lines[j].Direction, lines[i].Point - lines[j].Point) / determinant * lines[i].Direction;
                    projected.Add(new Line { Point = point,
                        Direction = math.normalizesafe(lines[j].Direction - lines[i].Direction) });
                }
                float2 previous = result;
                float2 objective = new float2(-lines[i].Direction.y, lines[i].Direction.x);
                if (LinearProgram(ref projected, radius, objective, true, ref result) < projected.Length) result = previous;
                violation = Det(lines[i].Direction, lines[i].Point - result);
            }
            // Near-parallel constraints with deep overlaps can lose precision in
            // line intersections. Preserve the hard speed bound after fallback.
            if (!math.all(math.isfinite(result))) return float2.zero;
            if (math.lengthsq(result) > radius * radius) result = math.normalizesafe(result) * radius;
            for (int i = 0; i < wallCount; i++)
                if (Det(lines[i].Direction, lines[i].Point - result) > .0001f) return float2.zero;
            float minimum = math.clamp(minSpeed, 0f, radius);
            float length = math.length(result);
            if (length > Epsilon && length < minimum)
            {
                float2 candidate = result * (minimum / length);
                bool safe = true;
                for (int i = 0; i < lines.Length; i++)
                    if (Det(lines[i].Direction, lines[i].Point - candidate) > Epsilon) { safe = false; break; }
                if (safe) result = candidate;
            }
            return result;
        }
    }
}
