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
            speed = 0f;
            ActualSpeed = 0f;
            startupElapsed = 0f;
            ClearCrowdPush();
            direction = Vector3.ProjectOnPlane(context.Transform.forward, Vector3.up).normalized;
        }

        public void Move(Vector3 best, Vector3 desired, float clearance, float deltaTime, float allowedDistance)
        {
            if (deltaTime <= 0f) return;
            direction = PreviewDirection(best, deltaTime);
            UpdateSpeed(best, desired, clearance, deltaTime);
            float wanted = Mathf.Min(speed * deltaTime, context.PathGuide.GetSteeringDistance());
            float allowed = Mathf.Min(wanted, Mathf.Max(0f, allowedDistance));
            if (allowed > .001f) context.Transform.position += direction * allowed;
            ActualSpeed = allowed > .001f ? allowed / deltaTime : 0f;
            if (direction.sqrMagnitude <= .000001f) return;
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation, Quaternion.LookRotation(direction), context.Motor.rotationSpeed * deltaTime);
        }

        public void MoveEscape(Vector3 heading, float remaining, float deltaTime)
        {
            // Translate along the tested segment; only the visual rotation is smoothed.
            direction = heading;
            float maxSpeed = Mathf.Max(.1f, context.Motor.maxSpeed);
            Accelerate(maxSpeed, deltaTime);
            float step = Mathf.Min(speed * deltaTime, remaining);
            step = context.Sensor.GetCachedMovementDistance(direction, step);
            if (step > .00001f) context.Transform.position += direction * step;
            ActualSpeed = deltaTime > 0f && step > .00001f ? step / deltaTime : 0f;
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation,
                Quaternion.LookRotation(direction), context.Motor.rotationSpeed * deltaTime);
        }

        public void Stop()
        {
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
            Vector3 heading = step / distance;
            float allowed = context.Sensor.GetPushAllowedDistance(heading, distance);
            if (allowed > .00001f)
            {
                context.Transform.position += heading * allowed;
                context.Sensor.ResetMovementCast();
            }
            // Discard blocked pressure; it must not build up against a wall.
            if (allowed < distance - .00001f) ClearCrowdPush();
            else remainingPush -= step;
        }

        private void UpdateSpeed(Vector3 best, Vector3 desired, float clearance, float deltaTime)
        {
            float avoidanceTurn = Mathf.Clamp01(Vector3.Angle(desired, best) / Mathf.Max(1f, context.Steering.maxAngle));
            float obstacleSlow = (1f - clearance) * context.Motor.obstacleSlowAmount;
            float slow = Mathf.Max(avoidanceTurn * context.Motor.turnSlowAmount, obstacleSlow);
            float targetSpeed = Mathf.Lerp(context.Motor.maxSpeed, Mathf.Min(context.Motor.minSpeed, context.Motor.maxSpeed), Mathf.Clamp01(slow));
            float turnAngle = Vector3.Angle(direction, desired);
            float turnLimit = context.Motor.maxSpeed * Mathf.Lerp(1f, .1f, Mathf.InverseLerp(20f, 100f, turnAngle));
            float distance = context.PathGuide.GetSteeringDistance();
            float approachLimit = turnAngle > 15f ? distance * context.Motor.directionSmooth * .5f : context.Motor.maxSpeed;
            // Steering slowdown must not override the configured minimum speed.
            // Move still caps actual displacement by the waypoint and collision probe.
            float maxSpeed = Mathf.Max(.1f, context.Motor.maxSpeed);
            float minSpeed = Mathf.Clamp(context.Motor.minSpeed, .1f, maxSpeed);
            float limit = Mathf.Clamp(Mathf.Min(turnLimit, approachLimit), minSpeed, maxSpeed);
            float goalSpeed = Mathf.Clamp(targetSpeed, minSpeed, limit);
            Accelerate(goalSpeed, deltaTime);
        }

        private void Accelerate(float goalSpeed, float deltaTime)
        {
            float duration = Mathf.Max(.01f, context.Motor.startupDuration);
            if (startupElapsed < duration)
            {
                startupElapsed = Mathf.Min(duration, startupElapsed + deltaTime);
                speed = goalSpeed * Mathf.SmoothStep(0f, 1f, startupElapsed / duration);
            }
            else speed = Mathf.MoveTowards(speed, goalSpeed, Mathf.Max(0f, context.Motor.acceleration) * deltaTime);
        }

        public Vector3 PreviewDirection(Vector3 target, float deltaTime)
        {
            float blend = 1f - Mathf.Exp(-context.Motor.directionSmooth * deltaTime);
            Vector3 next = direction.sqrMagnitude <= .000001f ? target : Vector3.Slerp(direction, target, blend);
            next.y = 0f;
            return next.normalized;
        }
    }
}
