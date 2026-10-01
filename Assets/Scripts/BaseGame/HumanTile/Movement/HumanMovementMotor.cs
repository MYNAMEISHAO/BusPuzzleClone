using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementMotor
    {
        private readonly HumanMovementContext context;
        private float speed;
        private Vector3 direction;
        private float startupElapsed;
        public float ActualSpeed { get; private set; }

        public Vector3 Direction => direction;
        public float Speed => speed;

        public HumanMovementMotor(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            speed = 0f;
            ActualSpeed = 0f;
            startupElapsed = 0f;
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
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation, Quaternion.LookRotation(direction), context.Config.rotationSpeed * deltaTime);
        }

        public void MoveEscape(Vector3 heading, float remaining, float deltaTime)
        {
            // Translate along the tested segment; only the visual rotation is smoothed.
            direction = heading;
            float maxSpeed = Mathf.Max(.1f, context.Config.maxSpeed);
            Accelerate(maxSpeed, deltaTime);
            float step = Mathf.Min(speed * deltaTime, remaining);
            step = context.Sensor.GetCachedMovementDistance(direction, step);
            if (step > .00001f) context.Transform.position += direction * step;
            ActualSpeed = deltaTime > 0f && step > .00001f ? step / deltaTime : 0f;
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation,
                Quaternion.LookRotation(direction), context.Config.rotationSpeed * deltaTime);
        }

        public void Stop()
        {
            speed = 0f;
            ActualSpeed = 0f;
            startupElapsed = 0f;
            direction = Vector3.zero;
        }

        private void UpdateSpeed(Vector3 best, Vector3 desired, float clearance, float deltaTime)
        {
            HumanMovementConfig config = context.Config;
            float avoidanceTurn = Mathf.Clamp01(Vector3.Angle(desired, best) / Mathf.Max(1f, config.maxAngle));
            float obstacleSlow = (1f - clearance) * config.obstacleSlowAmount;
            float slow = Mathf.Max(avoidanceTurn * config.turnSlowAmount, obstacleSlow);
            float targetSpeed = Mathf.Lerp(config.maxSpeed, Mathf.Min(config.minSpeed, config.maxSpeed), Mathf.Clamp01(slow));
            float turnAngle = Vector3.Angle(direction, desired);
            float turnLimit = config.maxSpeed * Mathf.Lerp(1f, .1f, Mathf.InverseLerp(20f, 100f, turnAngle));
            float distance = context.PathGuide.GetSteeringDistance();
            float approachLimit = turnAngle > 15f ? distance * config.directionSmooth * .5f : config.maxSpeed;
            // Steering slowdown must not override the configured minimum speed.
            // Move still caps actual displacement by the waypoint and collision probe.
            float maxSpeed = Mathf.Max(.1f, config.maxSpeed);
            float minSpeed = Mathf.Clamp(config.minSpeed, .1f, maxSpeed);
            float limit = Mathf.Clamp(Mathf.Min(turnLimit, approachLimit), minSpeed, maxSpeed);
            float goalSpeed = Mathf.Clamp(targetSpeed, minSpeed, limit);
            Accelerate(goalSpeed, deltaTime);
        }

        private void Accelerate(float goalSpeed, float deltaTime)
        {
            float duration = Mathf.Max(.01f, context.Config.startupDuration);
            if (startupElapsed < duration)
            {
                startupElapsed = Mathf.Min(duration, startupElapsed + deltaTime);
                speed = goalSpeed * Mathf.SmoothStep(0f, 1f, startupElapsed / duration);
            }
            else speed = Mathf.MoveTowards(speed, goalSpeed, Mathf.Max(0f, context.Config.acceleration) * deltaTime);
        }

        public Vector3 PreviewDirection(Vector3 target, float deltaTime)
        {
            float blend = 1f - Mathf.Exp(-context.Config.directionSmooth * deltaTime);
            Vector3 next = direction.sqrMagnitude <= .000001f ? target : Vector3.Slerp(direction, target, blend);
            next.y = 0f;
            return next.normalized;
        }
    }
}
