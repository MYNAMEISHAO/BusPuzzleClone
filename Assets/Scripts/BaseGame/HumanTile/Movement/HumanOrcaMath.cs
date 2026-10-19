using Unity.Collections;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    internal static class HumanOrcaMath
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

        // Bổ sung thêm overlapRecoveryTime và maxOverlapRecoverySpeed vào tham số
        internal static Line Constraint(Agent self, Agent other, float horizon, float dt, float overlapRecoveryTime, float maxOverlapRecoverySpeed, float responsibility = .5f)
        {
            float2 p = other.Position - self.Position;
            float2 v = self.Velocity - other.Velocity;
            float radius = self.Radius + other.Radius;
            float distSq = math.lengthsq(p), radiusSq = radius * radius;
            float2 direction, correction;

            if (distSq > radiusSq)
            {
                // [GIỮ NGUYÊN] Logic tránh né khi chưa va chạm (nhìn trước theo Horizon)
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
                // [THAY ĐỔI] Logic đẩy mềm khi bị chồng (Overlap Recovery)
                float inv = 1f / math.max(.01f, overlapRecoveryTime);
                float2 w = v - p * inv;
                float length = math.length(w);

                // Giữ hướng tách ổn định dựa trên Id nếu hai Human trùng khít tọa độ hoàn toàn
                float2 unit = length > Epsilon ? w / length
                    : distSq > Epsilon ? -math.normalize(p)
                    : new float2(self.Id < other.Id ? -1f : 1f, 0);

                direction = new float2(unit.y, -unit.x);

                // Tính độ lớn vận tốc tương đối cần thiết để gỡ chồng lấp
                float correctionMag = radius * inv - length;

                // Cấp (Clamp) vận tốc hiệu chỉnh tương đối tối đa
                if (maxOverlapRecoverySpeed > 0f)
                {
                    correctionMag = math.min(correctionMag, maxOverlapRecoverySpeed);
                }

                correction = correctionMag * unit;
            }
            return new Line { Point = self.Velocity + correction * math.saturate(responsibility), Direction = direction };
        }

        // Fraction of the actual velocity correction this agent can take without
        // crossing any static half-plane or its speed disc. Opposing walls remain separate.
        internal static float CorrectionCapacity(Agent agent, float2 correction,
            ref FixedList4096Bytes<Line> walls, float maxSpeed)
        {
            float capacity = 1f;
            for (int i = 0; i < walls.Length; i++)
            {
                float violation = Det(walls[i].Direction, walls[i].Point - agent.Velocity);
                float slope = -Det(walls[i].Direction, correction);
                if (slope > Epsilon)
                    capacity = math.min(capacity, math.max(0, -violation) / slope);
            }
            float lengthSq = math.lengthsq(correction);
            if (lengthSq > Epsilon)
            {
                float dot = math.dot(agent.Velocity, correction);
                float discriminant = dot * dot + lengthSq * (maxSpeed * maxSpeed - math.lengthsq(agent.Velocity));
                capacity = math.min(capacity, math.max(0, (-dot + math.sqrt(math.max(0, discriminant))) / lengthSq));
            }
            return math.saturate(capacity);
        }

        internal static float Responsibility(Agent self, Agent other, float2 correction,
            ref FixedList4096Bytes<Line> selfWalls, ref FixedList4096Bytes<Line> otherWalls,
            float selfMaxSpeed, float otherMaxSpeed)
        {
            float own = CorrectionCapacity(self, correction, ref selfWalls, selfMaxSpeed);
            float theirs = CorrectionCapacity(other, -correction, ref otherWalls, otherMaxSpeed);
            float lower = 1f - theirs;
            if (lower <= own) return math.clamp(.5f, lower, own);
            // Both blocked: share the unsatisfied correction deterministically.
            // Hard wall constraints still win during the solve.
            return own + theirs > Epsilon ? own / (own + theirs) : .5f;
        }

        internal static bool MovingLeader(Agent self, Agent other, float2 preferred, out float gap, out float leaderSpeed)
        {
            float2 forward = math.normalizesafe(preferred);
            float2 offset = other.Position - self.Position;
            float ahead = math.dot(offset, forward), lateral = math.abs(Det(forward, offset));
            float radius = self.Radius + other.Radius;
            leaderSpeed = math.dot(other.Velocity, forward);
            gap = ahead - math.sqrt(math.max(0, radius * radius - lateral * lateral));
            return ahead > 0 && ahead < radius * 3f && lateral < radius * .8f
                && leaderSpeed > .05f && math.dot(math.normalizesafe(other.Velocity), forward) > .85f;
        }

        internal static float NarrowFollowingSpeed(Agent self, Agent other, float2 preferred, float horizon)
        {
            float speed = math.length(preferred);
            if (!MovingLeader(self, other, preferred, out float gap, out float leaderSpeed)) return speed;
            // Only close the speed difference when this preference would shrink the gap.
            if (speed <= leaderSpeed) return speed;
            float margin = (self.Radius + other.Radius) * .1f;
            return math.min(speed, leaderSpeed + math.max(0, gap - margin) / math.max(.1f, horizon));
        }

        internal static float FollowingSpeed(Agent self, Agent other, float2 preferred, float horizon)
        {
            float speed = math.length(preferred);
            if (speed < Epsilon) return speed;

            float2 forward = preferred / speed;
            float2 offset = other.Position - self.Position;

            float longitudinal = math.dot(offset, forward);
            float lateral = math.abs(Det(forward, offset));
            float radii = self.Radius + other.Radius;

            float predictionTime = math.max(.05f, horizon);
            float lookAhead = math.max(radii * 3f, speed * predictionTime + radii);

            if (longitudinal <= 0f || longitudinal > lookAhead || lateral >= radii * .8f) return speed;

            float otherSpeed = math.length(other.Velocity);

            // Người đi ngược chiều hoặc cắt ngang vẫn do ORCA xử lý.
            if (otherSpeed > .05f && math.dot(other.Velocity / otherSpeed, forward) < .8f) return speed;

            float aheadSpeed = math.max(0f, math.dot(other.Velocity, forward));
            float contactLength = math.sqrt(math.max(0f, radii * radii - lateral * lateral));
            float gap = math.max(0f, longitudinal - contactLength);

            // Càng gần người phía trước thì tốc độ mục tiêu càng gần tốc độ của họ.
            return math.min(speed, aheadSpeed + gap / predictionTime);
        }

        // ... (Giữ nguyên OnLine, LinearProgram, WallConstraint) ...
        private static bool OnLine(ref FixedList4096Bytes<Line> lines, int index, float radius, float2 preferred, bool directional, ref float2 result)
        { /* Giữ nguyên như cũ */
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

        private static int LinearProgram(ref FixedList4096Bytes<Line> lines, float radius, float2 preferred, bool directional, ref float2 result)
        { /* Giữ nguyên như cũ */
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
        { /* Giữ nguyên như cũ */
            float2 normal = math.normalizesafe(outwardNormal);
            return new Line
            {
                Point = -normal * (math.max(0, clearance) / math.max(.0001f, horizon)),
                Direction = new float2(normal.y, -normal.x)
            };
        }

        internal static float2 Solve(ref FixedList4096Bytes<Line> lines, float2 preferred, float maxSpeed, int wallCount = 0, float minSpeed = 0f)
        {
            float radius = math.max(0, maxSpeed);
            for (int i = wallCount; i < lines.Length; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - preferred) <= Epsilon) continue;
                preferred += new float2(preferred.y, -preferred.x) * .02f;
                break;
            }
            float2 result = float2.zero;
            int failed = LinearProgram(ref lines, radius, preferred, false, ref result);

            // Wall là ràng buộc cứng, nếu không thỏa mãn Wall thì dừng luôn.
            if (failed < wallCount) return float2.zero;

            // Xác định xem đám đông có đang quá dày đặc (Fallback) không.
            bool inFallback = failed < lines.Length;

            if (inFallback)
            {
                float violation = 0;
                for (int i = failed; i < lines.Length; i++)
                {
                    if (Det(lines[i].Direction, lines[i].Point - result) <= violation) continue;
                    FixedList4096Bytes<Line> projected = default;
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
                        projected.Add(new Line
                        {
                            Point = point,
                            Direction = math.normalizesafe(lines[j].Direction - lines[i].Direction)
                        });
                    }
                    float2 previous = result;
                    float2 objective = new float2(-lines[i].Direction.y, lines[i].Direction.x);
                    if (LinearProgram(ref projected, radius, objective, true, ref result) < projected.Length) result = previous;
                    violation = Det(lines[i].Direction, lines[i].Point - result);
                }
            }

            if (!math.all(math.isfinite(result))) return float2.zero;
            if (math.lengthsq(result) > radius * radius) result = math.normalizesafe(result) * radius;
            for (int i = 0; i < wallCount; i++)
                if (Det(lines[i].Direction, lines[i].Point - result) > .0001f) return float2.zero;

            // [THAY ĐỔI] Chỉ kích hoạt minSpeed nếu KHÔNG ở trong trạng thái Fallback chồng lấp.
            // Điều này ngăn chặn việc Human nhích ra khỏi overlap bị ép tăng tốc lên minSpeed gây giật.
            if (!inFallback)
            {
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
            }
            return result;
        }
    }
}
