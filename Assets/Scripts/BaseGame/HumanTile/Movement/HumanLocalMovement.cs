using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [SerializeField] private HumanMovementConfig config = new HumanMovementConfig();
        private HumanMovementContext context;
        private bool isRunning;
        private Vector3 avoidanceDirection;
        private float cooldownRemaining;
        private float escapeRemaining;
        private bool needsInitialAvoidance;

        public void Initialize(TileHuman owner)
        {
            config ??= new HumanMovementConfig();
            context ??= new HumanMovementContext(transform, config);
            context.Initialize(owner);
            ResetAvoidance();
            isRunning = false;
            needsInitialAvoidance = false;
        }

        public bool StartMove(Car car)
        {
            if (context == null || context.Human == null || car == null || car.magnet == null || !car.IsParked) return false;
            context.SetTarget(car);
            context.PathGuide.Start();
            context.Motor.Start();
            ResetAvoidance();
            // Evaluate on the first movement tick, after every member of the wave has entered RunState.
            needsInitialAvoidance = true;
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

            if (escapeRemaining > 0f)
            {
                Vector3 before = transform.position;
                context.Motor.MoveEscape(avoidanceDirection, escapeRemaining, deltaTime);
                float moved = Vector3.Distance(before, transform.position);
                escapeRemaining = moved > .00001f ? Mathf.Max(0f, escapeRemaining - moved) : 0f;
                // The simulated step is complete (or a new obstacle blocked it); resume normal routing.
                if (escapeRemaining <= .001f) { escapeRemaining = 0f; cooldownRemaining = 0f; }
                return;
            }

            Vector3 desired = context.PathGuide.GetDesiredDirection();
            if (desired.sqrMagnitude <= .000001f)
            {
                context.Motor.Stop();
                ResetAvoidance();
                return;
            }

            float nextStep = (context.Motor.Speed + Mathf.Max(0f, config.acceleration) * deltaTime) * deltaTime;
            float reactionDistance = Mathf.Max(nextStep, context.Motor.Speed * Mathf.Max(0f, config.forwardReactionTime));
            float probeDistance = Mathf.Max(.05f, Mathf.Max(config.lookAhead, reactionDistance));

            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
                MoveDuringCooldown(desired, probeDistance, deltaTime);
                return;
            }

            Vector3 travel = context.Motor.PreviewDirection(desired, deltaTime);
            bool initialAvoidance = needsInitialAvoidance;
            needsInitialAvoidance = false;
            if (!initialAvoidance)
            {
                float allowed = context.Sensor.GetMovementAllowedDistance(travel, probeDistance);
                if (allowed >= Mathf.Max(.02f, reactionDistance))
                {
                    context.Sensor.ResetOverlapWait();
                    context.Motor.Move(desired, desired, Mathf.Clamp01(allowed / probeDistance), 0, deltaTime, allowed);
                    return;
                }
            }

            Vector3 best = context.Steering.FindBestDirection(desired, out _);
            if (best.sqrMagnitude <= .000001f)
            {
                Vector3 current = context.Motor.Direction.sqrMagnitude > .000001f ? context.Motor.Direction : desired;
                if (context.Sensor.TryFindOverlapStep(current, out Vector3 escape))
                {
                    avoidanceDirection = escape;
                    escapeRemaining = Mathf.Max(.01f, config.overlapEscapeStep);
                    cooldownRemaining = Mathf.Max(0f, config.avoidanceCooldown);
                    return;
                }
                best = desired;
            }
            else context.Sensor.ResetOverlapWait();
            avoidanceDirection = best;
            // Both outcomes start the same cooldown immediately, including recovery with no overlap.
            cooldownRemaining = Mathf.Max(0f, config.avoidanceCooldown);
            MoveDuringCooldown(desired, probeDistance, deltaTime);
        }

        private void MoveDuringCooldown(Vector3 desired, float probeDistance, float deltaTime)
        {
            Vector3 travel = context.Motor.PreviewDirection(avoidanceDirection, deltaTime);
            // Do not run crowd avoidance or overlap checks during cooldown.
            // Keep static collision/grid checks so continuing cannot cross a wall.
            float allowed = context.Sensor.GetAllowedDistance(travel, probeDistance);
            context.Motor.Move(avoidanceDirection, desired, Mathf.Clamp01(allowed / probeDistance),
                0, deltaTime, allowed);
        }

        private void ResetAvoidance()
        {
            avoidanceDirection = Vector3.zero;
            cooldownRemaining = 0f;
            escapeRemaining = 0f;
            context?.Sensor.ResetOverlapWait();
        }

        public void Stop()
        {
            isRunning = false;
            needsInitialAvoidance = false;
            ResetAvoidance();
            if (context == null) return;
            context.Motor.Stop();
            context.ClearTarget();
        }

        public void Shutdown()
        {
            isRunning = false;
            needsInitialAvoidance = false;
            ResetAvoidance();
            context?.Reset();
        }
    }
}
