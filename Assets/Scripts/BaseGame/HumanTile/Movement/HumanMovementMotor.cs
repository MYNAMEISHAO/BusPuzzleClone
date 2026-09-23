using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementMotor
    {
        private readonly HumanMovementContext context;

        private float speed;
        private Vector3 direction;

        public float Speed => speed;
        public Vector3 Direction => direction;
        public Vector3 Velocity => direction * speed;

        public HumanMovementMotor(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            speed = context.Config.minSpeed;
            direction = context.PathGuide.GetDesiredDirection();

            if (direction.sqrMagnitude <= .001f)
            {
                direction = context.GetTargetDirection();
            }

            if (direction.sqrMagnitude <= .001f)
            {
                direction = context.Transform.forward;
            }

            direction.y = 0f;

            if (direction.sqrMagnitude > .001f)
            {
                direction.Normalize();
            }
        }

        public void Move(Vector3 bestDirection, Vector3 desiredDirection, float clearance, int nearbyHumans, float deltaTime)
        {
            UpdateSpeed(desiredDirection, bestDirection, clearance, nearbyHumans, deltaTime);
            UpdateDirection(bestDirection, deltaTime);
            ApplyMovement(deltaTime);
            ApplyRotation(deltaTime);
        }

        public void Brake(float deltaTime)
        {
            speed = Mathf.MoveTowards(
                speed,
                0f,
                context.Config.acceleration * deltaTime
            );
        }

        public void Stop()
        {
            speed = 0f;
            direction = Vector3.zero;
        }

        public void Reset()
        {
            Stop();
        }

        private void UpdateSpeed(Vector3 desired, Vector3 best, float clearance, int nearbyHumans, float deltaTime)
        {
            HumanMovementConfig config = context.Config;

            float turnAmount = Mathf.Clamp01(
                Vector3.Angle(desired, best) / Mathf.Max(1f, config.maxAngle)
            );

            float obstacleAmount = 1f - clearance;
            float crowdAmount = Mathf.Clamp01(nearbyHumans / 5f);

            float slowAmount = turnAmount * config.turnSlowAmount;

            slowAmount = Mathf.Max(
                slowAmount,
                obstacleAmount * config.obstacleSlowAmount
            );

            slowAmount = Mathf.Max(
                slowAmount,
                crowdAmount * config.crowdSlowAmount
            );

            float targetSpeed = Mathf.Lerp(
                config.maxSpeed,
                config.minSpeed,
                Mathf.Clamp01(slowAmount)
            );

            speed = Mathf.MoveTowards(
                speed,
                targetSpeed,
                config.acceleration * deltaTime
            );
        }

        private void UpdateDirection(Vector3 targetDirection, float deltaTime)
        {
            if (direction.sqrMagnitude <= .001f)
            {
                direction = targetDirection;
                return;
            }

            float blend = 1f - Mathf.Exp(
                -context.Config.directionSmooth * deltaTime
            );

            direction = Vector3.Slerp(
                direction,
                targetDirection,
                blend
            );

            direction.y = 0f;

            if (direction.sqrMagnitude > .001f)
            {
                direction.Normalize();
            }

            if (context.Sensor.GetClearance(direction) <= .02f)
            {
                direction = targetDirection;
            }
        }

        private void ApplyMovement(float deltaTime)
        {
            if (direction.sqrMagnitude <= .001f) return;
            if (speed <= .001f) return;

            float wanted = speed * deltaTime;
            float allowed = context.Sensor.GetAllowedDistance(direction, wanted);

            if (allowed <= 0f) return;

            context.Transform.position += direction * allowed;
        }

        private void ApplyRotation(float deltaTime)
        {
            if (direction.sqrMagnitude <= .001f) return;

            Quaternion target = Quaternion.LookRotation(
                direction,
                Vector3.up
            );

            context.Transform.rotation = Quaternion.RotateTowards(
                context.Transform.rotation,
                target,
                context.Config.rotationSpeed * deltaTime
            );
        }
    }
}