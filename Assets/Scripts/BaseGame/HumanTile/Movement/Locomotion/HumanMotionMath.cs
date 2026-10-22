using Unity.Mathematics;
namespace BusPuzzle3D
{
    internal static class HumanMotionMath
    {
        internal struct Input
        {
            public float3 Position, Velocity;
            public quaternion Rotation;
            public float DeltaTime, Allowed, RotationSpeed;
        }
        internal struct Output
        {
            public float3 Position, Velocity;
            public quaternion Rotation;
            public float Distance;
        }
        internal static Output Evaluate(Input data)
        {
            var result = new Output { Position = data.Position, Rotation = data.Rotation };
            if (data.DeltaTime <= 0f) return result;
            data.Velocity.y = 0;
            float speed = math.length(data.Velocity);
            if (speed <= .000001f) return result;
            float3 direction = data.Velocity / speed;
            result.Distance = math.min(speed * data.DeltaTime, math.max(0, data.Allowed));
            result.Position += direction * result.Distance;
            result.Velocity = direction * (result.Distance / data.DeltaTime);
            quaternion target = quaternion.LookRotationSafe(direction, new float3(0, 1, 0));
            float angle = 2f * math.acos(math.clamp(math.abs(math.dot(data.Rotation.value, target.value)), 0, 1));
            float blend = angle < .000001f ? 1 : math.saturate(math.radians(data.RotationSpeed) * data.DeltaTime / angle);
            result.Rotation = math.slerp(data.Rotation, target, blend);
            return result;
        }
    }
}
