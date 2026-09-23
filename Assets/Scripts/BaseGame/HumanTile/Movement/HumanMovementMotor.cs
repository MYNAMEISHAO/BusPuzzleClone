using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementMotor
    {
        private readonly HumanMovementContext context;

        private float speed;
        private Vector3 direction;
        private int blockedFrames;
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

        private void UpdateSpeed(
    Vector3 desired,
    Vector3 best,
    float clearance,
    int nearbyHumans,
    float deltaTime)
        {
            HumanMovementConfig config = context.Config;

            // Giữ cơ chế giảm tốc do tránh đường, vật cản và đám đông.
            float avoidanceTurn = Mathf.Clamp01(
                Vector3.Angle(desired, best) /
                Mathf.Max(1f, config.maxAngle)
            );

            float obstacleAmount = 1f - clearance;
            float crowdAmount = Mathf.Clamp01(nearbyHumans / 5f);

            float slowAmount = Mathf.Max(
                avoidanceTurn * config.turnSlowAmount,
                Mathf.Max(
                    obstacleAmount * config.obstacleSlowAmount,
                    crowdAmount * config.crowdSlowAmount
                )
            );

            float targetSpeed = Mathf.Lerp(
                config.maxSpeed,
                config.minSpeed,
                Mathf.Clamp01(slowAmount)
            );

            // Góc rẽ thực tế: hướng đang chạy so với hướng cần đi.
            float actualTurnAngle = direction.sqrMagnitude > .001f
                ? Vector3.Angle(direction, best)
                : 0f;

            // Càng phải quay gấp, càng cần chạy chậm.
            float turnFactor = Mathf.Lerp(
                1f,
                .15f,
                Mathf.InverseLerp(20f, 120f, actualTurnAngle)
            );

            float turnSpeedLimit = config.maxSpeed * turnFactor;

            // Khi gần waypoint, giảm tốc để có thể rẽ vào tâm.
            float distance = context.PathGuide.GetSteeringDistance();

            float approachSpeedLimit =
                distance * Mathf.Max(.1f, config.directionSmooth) * .5f;

            // Không đi quá khoảng cách còn lại trong một bước cập nhật.
            float stepSpeedLimit =
                distance / Mathf.Max(.001f, deltaTime);

            float speedLimit = Mathf.Min(
                turnSpeedLimit,
                Mathf.Min(approachSpeedLimit, stepSpeedLimit)
            );

            targetSpeed = Mathf.Min(targetSpeed, speedLimit);

            speed = Mathf.MoveTowards(
                speed,
                targetSpeed,
                config.acceleration * deltaTime
            );

            // Áp giới hạn ngay để quán tính giảm tốc không làm lướt qua.
            speed = Mathf.Min(speed, speedLimit);
        }

        private void UpdateDirection(
    Vector3 targetDirection,
    float deltaTime)
        {
            if (direction.sqrMagnitude <= .001f)
            {
                direction = targetDirection;
                return;
            }

            Vector3 before = direction;

            float blend =
                1f - Mathf.Exp(
                    -context.Config.directionSmooth *
                    deltaTime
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

            float change = Vector3.Angle(
                before,
                targetDirection
            );

            if (change >=
                context.Config.debugTurnWarningAngle)
            {
                HumanMovementDebug.Log(
                    context,
                    $"MOTOR TURN | " +
                    $"Angle={change:F1}° | " +
                    $"Before={before} | " +
                    $"Target={targetDirection} | " +
                    $"After={direction}"
                );
            }

            float clearance =
                context.Sensor.GetClearance(direction);

            if (clearance <= .02f)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"MOTOR Direction bị obstacle | " +
                    $"Clearance={clearance:F3} | " +
                    $"Current={direction} | " +
                    $"Fallback={targetDirection}"
                );

                direction = targetDirection;
            }
        }

        private void ApplyMovement(float deltaTime)
        {
            if (direction.sqrMagnitude <= .001f)
            {
                HumanMovementDebug.Warning(
                    context,
                    "MOTOR direction ZERO"
                );

                return;
            }

            if (speed <= .001f)
            {
                return;
            }

            float wanted = speed * deltaTime;

            float allowed =
                context.Sensor.GetAllowedDistance(
                    direction,
                    wanted
                );

            if (allowed <= .001f)
            {
                blockedFrames++;

                HumanMovementDebug.DrawBlocked(context);

                if (blockedFrames == 1 ||
                    blockedFrames % 10 == 0)
                {
                    HumanMovementDebug.Warning(
                        context,
                        $"MOTOR BLOCKED | " +
                        $"Frames={blockedFrames} | " +
                        $"Speed={speed:F2} | " +
                        $"Wanted={wanted:F3} | " +
                        $"Allowed={allowed:F3} | " +
                        $"Direction={direction}"
                    );
                }

                return;
            }

            blockedFrames = 0;

            HumanMovementDebug.DrawMovement(
                context,
                direction
            );

            context.Transform.position +=
                direction * allowed;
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