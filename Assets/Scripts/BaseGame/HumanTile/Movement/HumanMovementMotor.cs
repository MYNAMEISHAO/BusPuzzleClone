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
        public void Brake() { speed = 0f; }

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
            float limit = Mathf.Min(turnLimit, approachLimit);
            speed = Mathf.MoveTowards(speed, Mathf.Min(targetSpeed, limit), config.acceleration * deltaTime);
            speed = Mathf.Min(speed, limit);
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