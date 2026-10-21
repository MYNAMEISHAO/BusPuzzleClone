using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed partial class HumanMovementMotor : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker PreferredMarker = new Unity.Profiling.ProfilerMarker("Human.Movement.PreferredVelocity");

        private static readonly Unity.Profiling.ProfilerMarker TurnMarker = new Unity.Profiling.ProfilerMarker("Human.Movement.TurnClearance");

#endif
        [Min(.1f)] public float maxSpeed = 5f;

        [Min(.1f), Tooltip("Tốc độ tối đa khi đường tới xe thông thoáng. Vẫn tăng dần bằng acceleration và giảm theo góc cua.")]
        public float directToCarMaxSpeed = 8f;

        [Min(0f), Tooltip("Random cộng/trừ vào tốc độ tối đa mỗi lần bắt đầu chạy.")]
        public float maxSpeedRandom = 1f;

        [Min(.01f), Tooltip("Scale thế giới làm mốc tốc độ. Human nhỏ hơn mốc giảm tốc theo căn bậc hai; lớn hơn mốc giữ tốc độ đã đặt.")]
        public float speedReferenceScale = 1f;

        [Min(0f), Tooltip("Tốc độ khởi đầu, không vượt tốc độ tối đa đã random.")]
        public float initialSpeed = 0f;

        [Min(.1f), Tooltip("Gia tốc của tốc độ mong muốn khi xuất phát hoặc đổi tốc độ tối đa. Không áp dụng lại sau mỗi lần ORCA giảm tốc.")]
        public float acceleration = 8f;

        [Min(1f)] public float rotationSpeed = 720f;

        [Header("Turning")]
        [Range(0f, 45f), Tooltip("Góc nhỏ hơn mức này được đổi hướng ngay.")]
        public float smallTurnAngle = 15f;

        [Min(1f), Tooltip("Tốc độ đổi hướng di chuyển khi cua, tính bằng độ/giây.")]
        public float steeringTurnSpeed = 360f;

        [Range(0f, .5f), Tooltip("Mức giảm tốc tối đa do cua. 0.15 nghĩa là giảm tối đa 15%.")]
        public float turnSlowAmount = .15f;

        private Vector3 steeringDirection;

        public float EffectiveMaxSpeed
        {
            get
            {
                bool direct = context != null && context.PathGuide != null && context.PathGuide.IsMovingDirectlyToCar;
                return Mathf.Max(.1f, ((direct ? directToCarMaxSpeed : maxSpeed) + maxSpeedOffset) * sizeSpeedMultiplier);
            }
        }

        public float ActualSpeed { get; private set; }

        public Vector3 Velocity { get; private set; }

        private float preferredSpeed;

        // Tốc độ mong muốn độc lập với mức giảm tốc tức thời của ORCA.
        internal Vector3 Position => context.Transform.position;

        private HumanMovementContext context;

        private float maxSpeedOffset;

        private float sizeSpeedMultiplier = 1f;

        private float EffectiveAcceleration => Mathf.Max(.1f, acceleration * sizeSpeedMultiplier);

        private int motionVersion;

        private bool hasPreparedPosition;

        private Vector3 originalPosition;

        internal void Initialize(HumanMovementContext value) => context = value;

        public void BeginMove()
        {
            Stop();
            // Chỉ lấy kích thước khi bắt đầu chạy, không lấy squash của animation mỗi frame.
            Vector3 scale = context.Transform.lossyScale;
            float horizontalScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            sizeSpeedMultiplier = Mathf.Sqrt(Mathf.Clamp(
                horizontalScale / Mathf.Max(.01f, speedReferenceScale), .0001f, 1f));
            float variation = Mathf.Max(0f, maxSpeedRandom);
            maxSpeedOffset = variation > 0f ? Random.Range(-variation, variation) : 0f;
            preferredSpeed = Mathf.Clamp(initialSpeed * sizeSpeedMultiplier, 0f, EffectiveMaxSpeed);
        }

        internal void BeginSimulationStep()
        {
            originalPosition = context.Transform.position;
            hasPreparedPosition = true;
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
        }

        public void Stop()
        {
            motionVersion++;
            hasPreparedPosition = false;
            preferredSpeed = ActualSpeed = 0f;
            Velocity = Vector3.zero;
            steeringDirection = Vector3.zero;
        }

    }
}
