using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementMotor
    {
        private readonly HumanMovementContext context;
        private float speed;
        private Vector3 direction;

        public Vector3 Direction => direction;
        public float Speed => speed;

        public HumanMovementMotor(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            speed = context.Config.minSpeed;
            direction = context.PathGuide.GetDesiredDirection();
        }

        public void Move(Vector3 best, Vector3 desired, float clearance, int nearbyHumans, float deltaTime, float allowedDistance)
        {
            if (deltaTime <= 0f) return;
            direction = PreviewDirection(best, deltaTime);
            UpdateSpeed(best, desired, clearance, nearbyHumans, deltaTime);
            float wanted = Mathf.Min(speed * deltaTime, context.PathGuide.GetSteeringDistance());
            float allowed = Mathf.Min(wanted, Mathf.Max(0f, allowedDistance));
            if (allowed > .001f) context.Transform.position += direction * allowed;
            if (direction.sqrMagnitude <= .000001f) return;
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation, Quaternion.LookRotation(direction), context.Config.rotationSpeed * deltaTime);
        }

        public void MoveEscape(Vector3 heading, float remaining, float deltaTime)
        {
            // Translate along the tested segment; only the visual rotation is smoothed.
            direction = heading;
            float maxSpeed = Mathf.Max(.1f, context.Config.maxSpeed);
            speed = Mathf.MoveTowards(Mathf.Max(speed, Mathf.Clamp(context.Config.minSpeed, .1f, maxSpeed)),
                maxSpeed, Mathf.Max(0f, context.Config.acceleration) * deltaTime);
            float step = Mathf.Min(speed * deltaTime, remaining);
            step = context.Sensor.GetAllowedDistance(direction, step);
            if (step > .00001f) context.Transform.position += direction * step;
            context.Transform.rotation = Quaternion.RotateTowards(context.Transform.rotation,
                Quaternion.LookRotation(direction), context.Config.rotationSpeed * deltaTime);
        }

        public void Stop()
        {
            speed = 0f;
            direction = Vector3.zero;
        }

        private void UpdateSpeed(Vector3 best, Vector3 desired, float clearance, int nearbyHumans, float deltaTime)
        {
            HumanMovementConfig config = context.Config;
            float avoidanceTurn = Mathf.Clamp01(Vector3.Angle(desired, best) / Mathf.Max(1f, config.maxAngle));
            float obstacleSlow = (1f - clearance) * config.obstacleSlowAmount;
            float crowdSlow = Mathf.Clamp01(nearbyHumans / 5f) * config.crowdSlowAmount;
            float slow = Mathf.Max(avoidanceTurn * config.turnSlowAmount, Mathf.Max(obstacleSlow, crowdSlow));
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
            speed = Mathf.Clamp(Mathf.MoveTowards(speed, goalSpeed,
                Mathf.Max(0f, config.acceleration) * deltaTime), minSpeed, limit);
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
