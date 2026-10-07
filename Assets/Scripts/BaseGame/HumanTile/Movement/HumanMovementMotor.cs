using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanMovementMotor : MonoBehaviour
    {
        [Min(.1f)] public float maxSpeed = 5f;
        [Min(.1f)] public float minSpeed = .8f;
        [Min(.1f)] public float acceleration = 8f;
        [Min(.01f)] public float startupDuration = .2f;
        [Min(1f)] public float rotationSpeed = 720f;
        [Min(.1f)] public float directionSmooth = 12f;
        [Range(0f, 1f)] public float turnSlowAmount = .6f;
        [Range(0f, 1f)] public float obstacleSlowAmount = .8f;

        [Header("Crowd push")]
        [Tooltip("Contact correction multiplier. Zero disables pushing on this human.")]
        [Range(0f, 1f)] public float pushStrength = 1f;
        [Min(0f)] public float maxPushSpeed = 1f;
        [Tooltip("How quickly the cached contact correction is applied, per game second.")]
        [Min(.1f)] public float pushResponse = 12f;
        private Vector3 remainingPush;
        private float pushExpiresAt;
        public Vector3 ResolvedPushVelocity { get; private set; }

        private HumanMovementContext context;
        private float speed;
        private Vector3 direction;
        private float startupElapsed;
        public float ActualSpeed { get; private set; }

        public Vector3 Direction => direction;
        public float Speed => speed;

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        public void BeginMove()
        {
            motionVersion++;
            hasPreparedPosition = false;
            speed = 0f;
            ActualSpeed = 0f;
            startupElapsed = 0f;
            ClearCrowdPush();
            direction = Vector3.ProjectOnPlane(context.Transform.forward, Vector3.up).normalized;
        }

        private int motionVersion;
        private bool hasPreparedPosition;
        private Vector3 preparedPosition, originalPosition;
        internal Vector3 Position => hasPreparedPosition ? preparedPosition : context.Transform.position;

        internal void BeginSimulationStep()
        {
            ResolvedPushVelocity = Vector3.zero;
            originalPosition = preparedPosition = context.Transform.position;
            hasPreparedPosition = true;
        }

        private HumanMotionMath.Input CreateInput(int mode, Vector3 best, Vector3 desired, float dt, float allowed, float clearance, float distance)
        {
            return new HumanMotionMath.Input
            {
                Position = Position, Rotation = context.Transform.rotation, Direction = direction,
                Best = best, Desired = desired, Speed = speed, Startup = startupElapsed,
                DeltaTime = dt, Allowed = allowed, Clearance = clearance, SteeringDistance = distance,
                MaxSpeed = maxSpeed, MinSpeed = minSpeed, Acceleration = acceleration, StartupDuration = startupDuration,
                RotationSpeed = rotationSpeed, DirectionSmooth = directionSmooth, MaxAngle = context.Steering.maxAngle,
                TurnSlow = turnSlowAmount, ObstacleSlow = obstacleSlowAmount, Mode = mode
            };
        }

        public void Move(Vector3 best, Vector3 desired, float clearance, float deltaTime, float allowedDistance)
        {
            if (deltaTime <= 0f) return;
            HumanUpdateManager.QueueMotion(this, motionVersion,
                CreateInput(1, best, desired, deltaTime, allowedDistance, clearance, context.PathGuide.GetSteeringDistance()));
        }

        public void MoveEscape(Vector3 heading, float remaining, float deltaTime)
        {
            float wanted = Mathf.Min(Mathf.Max(speed, Mathf.Max(.1f, maxSpeed)) * deltaTime, remaining);
            float allowed = context.Sensor.GetCachedMovementDistance(heading, wanted);
            HumanUpdateManager.QueueMotion(this, motionVersion, CreateInput(2, heading, heading, deltaTime, allowed, 1f, remaining));
        }

        internal bool CanCommit(int version) => version == motionVersion && isActiveAndEnabled
            && context.Human != null && context.Human.isActiveAndEnabled && !context.Human.IsBoarding && !context.Human.HasBoarded
            && context.Human.CurrentState == context.Human.RunState && context.Target != null && context.Target.IsParked
            && hasPreparedPosition && (context.Transform.position - originalPosition).sqrMagnitude < .00000001f;

        internal void Commit(HumanMotionMath.Output result, int mode)
        {
            hasPreparedPosition = false;
            if (mode == 0) return;
            speed = result.Speed;
            startupElapsed = result.Startup;
            direction = result.Direction;
            ActualSpeed = result.ActualSpeed;
            if (mode == 2) context.Movement.CommitEscapeDistance(result.Distance);
        }
        public void Stop()
        {
            motionVersion++;
            hasPreparedPosition = false;
            speed = 0f;
            ActualSpeed = 0f;
            startupElapsed = 0f;
            ClearCrowdPush();
            direction = Vector3.zero;
        }

        internal void SetCrowdPush(Vector3 correction, float lifetime)
        {
            correction.y = 0f;
            // Replace, never accumulate old contacts during the scan cooldown.
            remainingPush = correction * Mathf.Clamp01(pushStrength);
            pushExpiresAt = GameSpeed.Time + Mathf.Max(.01f, lifetime);
        }

        internal void ClearCrowdPush()
        {
            ResolvedPushVelocity = Vector3.zero;
            remainingPush = Vector3.zero;
            pushExpiresAt = 0f;
        }

        internal void ApplyCrowdPush(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            TileHuman human = context.Human;
            if (human == null || !human.isActiveAndEnabled || human.CurrentState != human.RunState
                || human.IsBoarding || human.HasBoarded || pushStrength <= 0f || maxPushSpeed <= 0f
                || GameSpeed.Time > pushExpiresAt)
            {
                ClearCrowdPush();
                return;
            }
            if (remainingPush.sqrMagnitude <= .000001f) return;
            Vector3 step = Vector3.ClampMagnitude(remainingPush *
                (1f - Mathf.Exp(-Mathf.Max(.1f, pushResponse) * deltaTime)), maxPushSpeed * deltaTime);
            float distance = step.magnitude;
            if (distance <= .00001f) return;
            Vector3 preferred = context.Target != null
                ? context.Target.ApproachPosition - Position : direction;
            preferred.y = 0f;
            Vector3 resolvedStep = context.Sensor.ResolvePushStep(step, preferred);
            ResolvedPushVelocity = resolvedStep / deltaTime;
            if (resolvedStep.sqrMagnitude > .0000000001f)
            {
                // Keep the resolved push virtual. Walking is checked from this
                // position, then the motion batch commits the combined result once.
                preparedPosition += resolvedStep;
                HumanUpdateManager.QueueMotion(this, motionVersion, CreateInput(0, direction, direction, deltaTime, 0f, 1f, 0f));
                context.Sensor.ResetMovementCast();
            }
            // Discard blocked pressure; it must not build up against a wall.
            remainingPush -= step;
            if (resolvedStep.sqrMagnitude <= .0000000001f) ClearCrowdPush();
        }

        public Vector3 PreviewDirection(Vector3 target, float deltaTime)
        {
            return HumanMotionMath.BlendDirection(direction, target, directionSmooth, deltaTime);
        }
    }
}
