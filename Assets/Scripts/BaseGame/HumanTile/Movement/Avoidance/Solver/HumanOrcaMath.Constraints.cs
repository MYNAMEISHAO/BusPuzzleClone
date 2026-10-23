using Unity.Collections;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    internal static partial class HumanOrcaMath
    {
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

    }
}
