using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanMovementMotor : MonoBehaviour
    {
        [Min(.1f)] public float maxSpeed = 5f;

        [Min(0f), Tooltip("Random cộng/trừ vào tốc độ tối đa mỗi lần bắt đầu chạy.")]
        public float maxSpeedRandom = 1f;

        [Min(0f), Tooltip("Tốc độ khởi đầu, không vượt tốc độ tối đa đã random.")]
        public float initialSpeed = 0f;

        [Min(.1f), Tooltip("Mức tăng/giảm tốc mỗi giây. Không giới hạn phanh khẩn cấp của ORCA hoặc Wall.")]
        public float acceleration = 8f;

        [Min(1f)] public float rotationSpeed = 720f;

        public float EffectiveMaxSpeed => Mathf.Max(.1f, maxSpeed + maxSpeedOffset);
        public float ActualSpeed { get; private set; }
        public Vector3 Velocity { get; private set; }

        // Ban đầu dùng initialSpeed; sau mỗi bước dùng tốc độ thực tế.
        internal float SpeedBasis { get; private set; }
        internal Vector3 Position => context.Transform.position;

        private HumanMovementContext context;
        private float maxSpeedOffset;
        private int motionVersion;
        private bool hasPreparedPosition;
        private Vector3 originalPosition;

        internal void Initialize(HumanMovementContext value) => context = value;

        public void BeginMove()
        {
            Stop();

            float variation = Mathf.Max(0f, maxSpeedRandom);
            maxSpeedOffset = variation > 0f ? Random.Range(-variation, variation) : 0f;
            SpeedBasis = Mathf.Clamp(initialSpeed, 0f, EffectiveMaxSpeed);
        }

        internal void BeginSimulationStep()
        {
            originalPosition = context.Transform.position;
            hasPreparedPosition = true;
        }

        internal float PreferredSpeed(float dt)
        {
            float step = Mathf.Max(.1f, acceleration) * Mathf.Max(0f, dt);
            return Mathf.MoveTowards(SpeedBasis, EffectiveMaxSpeed, step);
        }

        internal void MoveOrca(Vector3 velocity, float dt)
        {
            velocity.y = 0f;

            float wanted = velocity.magnitude * dt;
            float allowed = wanted > .000001f ? context.Sensor.GetAllowedDistance(velocity.normalized, wanted) : 0f;

            if (allowed < wanted - .0001f) context.PathGuide.ReportBlockedStep();

            // Không làm mượt vận tốc sau ORCA.
            HumanUpdateManager.QueueMotion(this, motionVersion, new HumanMotionMath.Input
            {
                Position = Position,
                Velocity = velocity,
                Rotation = context.Transform.rotation,
                DeltaTime = dt,
                Allowed = allowed,
                RotationSpeed = rotationSpeed
            });
        }

        internal bool CanCommit(int version) => version == motionVersion && isActiveAndEnabled
            && context.Human != null && context.Human.isActiveAndEnabled && !context.Human.IsBoarding && !context.Human.HasBoarded
            && context.Human.CurrentState == context.Human.RunState && context.Target != null && context.Target.IsParked
            && hasPreparedPosition && (context.Transform.position - originalPosition).sqrMagnitude < .00000001f;

        internal void Commit(HumanMotionMath.Output result)
        {
            hasPreparedPosition = false;
            Velocity = result.Velocity;
            ActualSpeed = Velocity.magnitude;

            // Sau khi bị giảm tốc, tăng lại từ tốc độ thực tế.
            SpeedBasis = ActualSpeed;
        }

        public void Stop()
        {
            motionVersion++;
            hasPreparedPosition = false;
            SpeedBasis = ActualSpeed = 0f;
            Velocity = Vector3.zero;
        }
    }
}