using Unity.Collections;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    internal static partial class HumanOrcaMath
    {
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
