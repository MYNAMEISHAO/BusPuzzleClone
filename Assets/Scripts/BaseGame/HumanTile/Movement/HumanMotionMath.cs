using Unity.Mathematics;

namespace BusPuzzle3D
{
    internal static class HumanMotionMath
    {
        internal struct Input
        {
            public float3 Position, Direction, Best, Desired;
            public quaternion Rotation;
            public float Speed, Startup, DeltaTime, Allowed, SteeringDistance, Clearance;
            public float MaxSpeed, MinSpeed, Acceleration, StartupDuration, RotationSpeed, DirectionSmooth;
            public float MaxAngle, TurnSlow, ObstacleSlow;
            public int Mode; // 0: push only, 1: normal travel, 2: tested escape segment
        }
        internal struct Output
        {
            public float3 Position, Direction;
            public quaternion Rotation;
            public float Speed, Startup, ActualSpeed, Distance;
        }
        // All headings are planar. This function is shared with safety-probe preview,
        // so the tested direction is exactly the direction used by the movement job.
        internal static float3 BlendDirection(float3 current, float3 target, float smooth, float dt)
        {
            current.y = target.y = 0f;
            if (math.lengthsq(current) < .000001f) return math.normalizesafe(target);
            if (math.lengthsq(target) < .000001f) return math.normalizesafe(current);
            float from = math.atan2(current.x, current.z);
            float to = math.atan2(target.x, target.z);
            float delta = math.atan2(math.sin(to - from), math.cos(to - from));
            float yaw = from + delta * (1f - math.exp(-smooth * dt));
            return new float3(math.sin(yaw), 0f, math.cos(yaw));
        }

        internal static Output Evaluate(Input data)
        {
            var result = new Output { Position = data.Position, Rotation = data.Rotation,
                Direction = data.Direction, Speed = data.Speed, Startup = data.Startup };
            if (data.Mode == 0 || data.DeltaTime <= 0f) return result;
            float3 direction = data.Mode == 2 ? math.normalizesafe(data.Best)
                : BlendDirection(data.Direction, data.Best, data.DirectionSmooth, data.DeltaTime);
            float maxSpeed = math.max(.1f, data.MaxSpeed);
            float minSpeed = math.clamp(data.MinSpeed, .1f, maxSpeed);
            float goalSpeed = maxSpeed;
            if (data.Mode == 1)
            {
                float avoidanceTurn = math.saturate(Angle(data.Desired, data.Best) / math.max(1f, data.MaxAngle));
                float slow = math.max(avoidanceTurn * data.TurnSlow, (1f - data.Clearance) * data.ObstacleSlow);
                float targetSpeed = math.lerp(data.MaxSpeed, math.min(data.MinSpeed, data.MaxSpeed), math.saturate(slow));
                float turnAngle = Angle(direction, data.Desired);
                float turnLimit = data.MaxSpeed * math.lerp(1f, .1f, math.saturate((turnAngle - 20f) / 80f));
                float approachLimit = turnAngle > 15f ? data.SteeringDistance * data.DirectionSmooth * .5f : data.MaxSpeed;
                float limit = math.clamp(math.min(turnLimit, approachLimit), minSpeed, maxSpeed);
                goalSpeed = math.clamp(targetSpeed, minSpeed, limit);
            }
            float duration = math.max(.01f, data.StartupDuration);
            if (data.Startup < duration)
            {
                result.Startup = math.min(duration, data.Startup + data.DeltaTime);
                float t = math.saturate(result.Startup / duration);
                result.Speed = goalSpeed * t * t * (3f - 2f * t);
            }
            else result.Speed = data.Speed + math.clamp(goalSpeed - data.Speed,
                -math.max(0f, data.Acceleration) * data.DeltaTime, math.max(0f, data.Acceleration) * data.DeltaTime);
            float step = math.min(math.min(result.Speed * data.DeltaTime, math.max(0f, data.SteeringDistance)), math.max(0f, data.Allowed));
            float threshold = data.Mode == 2 ? .00001f : .001f;
            result.Distance = step > threshold ? step : 0f;
            result.Position += direction * result.Distance;
            result.ActualSpeed = result.Distance / data.DeltaTime;
            result.Direction = direction;
            if (math.lengthsq(direction) > .000001f)
            {
                quaternion target = quaternion.LookRotationSafe(direction, new float3(0, 1, 0));
                float dot = math.clamp(math.abs(math.dot(data.Rotation.value, target.value)), 0f, 1f);
                float angle = 2f * math.acos(dot);
                float blend = angle < .000001f ? 1f : math.saturate(math.radians(data.RotationSpeed) * data.DeltaTime / angle);
                result.Rotation = math.slerp(data.Rotation, target, blend);
            }
            return result;
        }

        private static float Angle(float3 a, float3 b)
        {
            float product = math.lengthsq(a) * math.lengthsq(b);
            return product < 1e-15f ? 0f : math.degrees(math.acos(math.clamp(math.dot(a, b) * math.rsqrt(product), -1f, 1f)));
        }
    }
}
