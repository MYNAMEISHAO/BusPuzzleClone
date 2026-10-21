using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanMovementMotor : MonoBehaviour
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

        internal Vector3 BuildPreferredVelocity(Vector3 desiredDirection, float waypointDistance, float dt)
        {
#if ENABLE_PROFILER
            using var profileScope = PreferredMarker.Auto();
#endif
            desiredDirection.y = 0f;

            if (dt <= 0f || desiredDirection.sqrMagnitude < .000001f)
                return Vector3.zero;

            desiredDirection.Normalize();

            // Ưu tiên hướng di chuyển thực tế, không dùng hướng xoay của model.
            Vector3 currentDirection = Velocity;
            currentDirection.y = 0f;

            if (currentDirection.sqrMagnitude > .0025f)
                currentDirection.Normalize();
            else
                currentDirection = steeringDirection;

            // Lần đầu xuất phát chưa có hướng di chuyển.
            if (currentDirection.sqrMagnitude < .000001f)
                currentDirection = desiredDirection;

            float angle = Vector3.Angle(currentDirection, desiredDirection);

            // Góc càng lớn càng giảm tốc, tối đa turnSlowAmount.
            float slowFactor = Mathf.InverseLerp(smallTurnAngle, 90f, angle);
            float targetSpeed = EffectiveMaxSpeed * (1f - turnSlowAmount * slowFactor);
            bool inBoardingZone = false;
            if (context.PathGuide.IsMovingDirectlyToCar &&
                context.Target != null)
            {
                Vector3 toCar = context.Target.ApproachPosition - Position;
                toCar.y = 0f;

                float range = context.Human.BoardingSlowdownDistance;
                inBoardingZone = toCar.sqrMagnitude <= range * range;
            }
            float speedChangeRate = EffectiveAcceleration;
            if (inBoardingZone)
            {
                // Không cần đạt tốc độ này mới được nhảy.
                targetSpeed = Mathf.Min(
                    targetSpeed,
                    context.Human.BoardingApproachSpeed);

                if (preferredSpeed > targetSpeed)
                    speedChangeRate = context.Human.BoardingDeceleration;
            }
            preferredSpeed = Mathf.MoveTowards(
                preferredSpeed,
                targetSpeed,
                speedChangeRate * dt);

            Vector3 nextDirection = desiredDirection;

            if (angle > smallTurnAngle)
            {
                float angularSpeed = Mathf.Max(1f, steeringTurnSpeed);
                float turnRadius = preferredSpeed / (angularSpeed * Mathf.Deg2Rad);

                // Gần waypoint thì ưu tiên tới waypoint, tránh quay vòng quanh nó.
                bool closeToWaypoint = waypointDistance <= Mathf.Max(.05f, turnRadius);

                if (!closeToWaypoint)
                {
                    float signedAngle = Vector3.SignedAngle(currentDirection, desiredDirection, Vector3.up);
                    float turnStep = Mathf.Clamp(signedAngle, -angularSpeed * dt, angularSpeed * dt);

                    nextDirection = Quaternion.AngleAxis(turnStep, Vector3.up) * currentDirection;
                    nextDirection.y = 0f;
                    nextDirection.Normalize();

                    // Không ép cua rộng nếu cung cua đang hướng vào Wall.
                    if (!HasRoomForTurn(nextDirection, preferredSpeed, waypointDistance, dt))
                        nextDirection = desiredDirection;
                }
            }

            steeringDirection = nextDirection;
            return nextDirection * preferredSpeed;
        }

        private bool HasRoomForTurn(Vector3 direction, float speed, float waypointDistance, float dt)
        {
#if ENABLE_PROFILER
            using var profileScope = TurnMarker.Auto();
#endif
            var grid = context.Human.Owner?.NavigationGrid;
            if (grid == null) return false;

            float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius)
                + Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);

            float probeDistance = Mathf.Min(
                Mathf.Max(0f, waypointDistance),
                Mathf.Max(speed * dt, speed * .15f));

            if (probeDistance <= .0001f) return true;

            Vector3 target = Position + direction * probeDistance;
            return grid.CanTraverseRadius(Position, target, context.Human, radius);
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
