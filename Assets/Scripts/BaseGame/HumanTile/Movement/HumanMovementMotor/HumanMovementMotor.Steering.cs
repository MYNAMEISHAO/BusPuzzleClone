using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanMovementMotor : MonoBehaviour
    {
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

    }
}
