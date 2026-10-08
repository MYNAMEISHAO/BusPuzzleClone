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
            public bool IsNearWall; // Thêm cờ trạng thái
        }
        internal struct Line { public float2 Point, Direction; }
        private const float Epsilon = 1e-6f;
        internal static float Det(float2 a, float2 b) => a.x * b.y - a.y * b.x;

        // Bổ sung thêm overlapRecoveryTime và maxOverlapRecoverySpeed vào tham số
        internal static Line Constraint(Agent self, Agent other, float horizon, float dt, float overlapRecoveryTime, float maxOverlapRecoverySpeed)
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
            // Mỗi Human tự chịu một nửa trách nhiệm hiệu chỉnh (correction * 0.5f)
            float weight = 0.5f;
            float mySpeedSq = math.lengthsq(self.Velocity);
            float otherSpeedSq = math.lengthsq(other.Velocity);
            float myApproach = math.dot(self.Velocity, p);
            float otherApproach = math.dot(other.Velocity, -p);
            float speedThresholdSq = 0.01f;

            if (mySpeedSq > otherSpeedSq + speedThresholdSq && myApproach > 0)
            {
                // Mình là kẻ húc. Nạn nhân là other. Chỉ gánh 100% lực nếu nạn nhân sát tường.
                if (other.IsNearWall) weight = 1.0f;
            }
            else if (otherSpeedSq > mySpeedSq + speedThresholdSq && otherApproach > 0)
            {
                // Họ là kẻ húc. Mình là nạn nhân. Chỉ gánh 0% lực nếu mình sát tường.
                if (self.IsNearWall) weight = 0.0f;
            }

            return new Line { Point = self.Velocity + correction * weight, Direction = direction };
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