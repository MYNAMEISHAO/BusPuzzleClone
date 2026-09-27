using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [SerializeField] private HumanMovementConfig config = new HumanMovementConfig();
        private HumanMovementContext context;
        private bool isRunning;
        private bool turning;
        private Vector3 avoidanceDirection;
        private float turnElapsed;
        private float cooldownRemaining;
        private float blockedElapsed;
        private float retryRemaining;

        public void Initialize(TileHuman owner)
        {
            config ??= new HumanMovementConfig();
            context ??= new HumanMovementContext(transform, config);
            context.Initialize(owner);
            ResetAvoidance();
            isRunning = false;
        }

        public bool StartMove(Car car)
        {
            if (context == null || context.Human == null || car == null || car.magnet == null || !car.IsParked) return false;
            context.SetTarget(car);
            context.PathGuide.Start();
            context.Motor.Start();
            ResetAvoidance();
            isRunning = true;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!isRunning || deltaTime <= 0f) return;
            if (context.Target == null || !context.Target.IsParked)
            {
                Stop();
                return;
            }
            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human)
                && context.Target.magnet.TryAttract(context.Human)) return;

            Vector3 desired = context.PathGuide.GetDesiredDirection();
            if (desired.sqrMagnitude <= .000001f)
            {
                context.Motor.Stop();
                ResetAvoidance();
                return;
            }

            bool outside = IsOutsideHumanArea();
            retryRemaining = Mathf.Max(0f, retryRemaining - deltaTime);
            if (!outside)
            {
                turning = false;
                cooldownRemaining = 0f;
                retryRemaining = 0f;
            }
            Vector3 best = desired;
            if (turning)
            {
                turnElapsed += deltaTime;
                best = avoidanceDirection;
                if (Vector3.Angle(context.Motor.Direction, avoidanceDirection) <= 10f
                    || turnElapsed >= Mathf.Max(.05f, config.avoidanceTurnTimeout))
                {
                    turning = false;
                    cooldownRemaining = Mathf.Max(0f, config.avoidanceCooldown);
                }
            }
            else if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
                avoidanceDirection = Vector3.RotateTowards(avoidanceDirection, desired,
                    Mathf.Max(1f, config.returnTurnSpeed) * Mathf.Deg2Rad * deltaTime, 0f).normalized;
                best = avoidanceDirection;
            }

            // Probe the exact smoothed direction that the motor will use this tick.
            Vector3 travel = context.Motor.PreviewDirection(best, deltaTime);
            float nextStep = (context.Motor.Speed + Mathf.Max(0f, config.acceleration) * deltaTime) * deltaTime;
            float reactionDistance = Mathf.Max(nextStep, context.Motor.Speed * Mathf.Max(0f, config.forwardReactionTime));
            float probeDistance = Mathf.Max(.05f, Mathf.Max(config.lookAhead, reactionDistance));
            float allowed = context.Sensor.GetMovementAllowedDistance(travel, probeDistance);
            bool danger = allowed < Mathf.Max(.02f, reactionDistance);
            blockedElapsed = danger ? blockedElapsed + deltaTime : 0f;
            bool committed = turning || cooldownRemaining > 0f;
            bool emergencyRetry = blockedElapsed >= Mathf.Max(.05f, config.blockedRetryDelay);
            int nearbyHumans = 0;

            if (danger && retryRemaining <= 0f && (!committed || emergencyRetry))
            {
                best = context.Steering.FindBestDirection(desired, out _, out nearbyHumans);
                retryRemaining = outside ? Mathf.Max(.05f, config.blockedRetryDelay) : 0f;
                blockedElapsed = 0f;
                if (best.sqrMagnitude <= .000001f)
                {
                    // Brake without erasing the heading; retry is bounded outside the grid.
                    context.Motor.Brake();
                    return;
                }
                if (outside)
                {
                    avoidanceDirection = best;
                    turning = true;
                    turnElapsed = 0f;
                    cooldownRemaining = 0f;
                }
                travel = context.Motor.PreviewDirection(best, deltaTime);
                // The old result cannot be reused after choosing a different direction.
                allowed = context.Sensor.GetMovementAllowedDistance(travel, probeDistance);
            }

            float clearance = Mathf.Clamp01(allowed / probeDistance);
            context.Motor.Move(best, desired, clearance, nearbyHumans, deltaTime, allowed);
        }

        private bool IsOutsideHumanArea()
        {
            var owner = context.Human.Owner;
            if (owner == null || owner.Grid == null || owner.NavigationGrid == null) return false;
            Vector2Int cell = owner.NavigationGrid.WorldToCell(transform.position);
            // One-cell margin avoids toggling the commitment at the edge of the crowd.
            return cell.x < -1 || cell.y < -1
                || cell.x > owner.Grid.GetLength(0) || cell.y > owner.Grid.GetLength(1);
        }

        private void ResetAvoidance()
        {
            turning = false;
            avoidanceDirection = Vector3.zero;
            turnElapsed = cooldownRemaining = blockedElapsed = retryRemaining = 0f;
        }

        public void Stop()
        {
            isRunning = false;
            ResetAvoidance();
            if (context == null) return;
            context.Motor.Stop();
            context.ClearTarget();
        }

        public void Shutdown()
        {
            isRunning = false;
            ResetAvoidance();
            context?.Reset();
        }
    }
}
