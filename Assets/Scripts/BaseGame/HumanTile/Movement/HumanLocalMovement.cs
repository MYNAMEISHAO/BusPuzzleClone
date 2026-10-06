using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HumanMovementMotor), typeof(HumanAvoidanceSensor), typeof(HumanSteeringSolver))]
    [RequireComponent(typeof(HumanPathGuide))]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [Tooltip("Shared interval for forward avoidance and lateral separation checks.")]
        [Min(0f)] public float avoidanceCooldown = .1f;
        public bool debugMovement;
        public string debugHumanName;
        private HumanMovementContext context;
        private bool isRunning;
        private Vector3 avoidanceDirection;
        private Vector3 cachedDesiredDirection;
        private float cooldownRemaining;
        private float escapeRemaining;
        private bool needsInitialAvoidance;
        private int scanVersion;
        private bool scanPending;
        private Vector3 scanDesired;
        private float scanDeltaTime, scanProbeDistance;
        private bool scanSearchDirections;
        public float ActualSpeed => context != null ? context.Motor.ActualSpeed : 0f;
        public float MaxSpeed => context != null ? Mathf.Max(.1f, context.Motor.maxSpeed) : Mathf.Max(.1f, GetComponent<HumanMovementMotor>().maxSpeed);

        public void Initialize(TileHuman owner)
        {
            HumanAvoidanceJobs.EnsureCreated();
            context ??= new HumanMovementContext(transform, this);
            context.Initialize(owner);
            ResetAvoidance();
            isRunning = false;
            needsInitialAvoidance = false;
        }

        public bool StartMove(Car car)
        {
            if (context == null || context.Human == null || car == null || car.magnet == null || !car.IsParked) return false;
            context.SetTarget(car);
            context.PathGuide.ResetPath();
            context.Motor.BeginMove();
            ResetAvoidance();
            // Evaluate on the first movement tick, after every member of the wave has entered RunState.
            needsInitialAvoidance = true;
            isRunning = true;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!isRunning || deltaTime <= 0f || scanPending) return;
            if (context.Target == null || !context.Target.IsParked)
            {
                Stop();
                return;
            }
            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human)
                && context.Target.magnet.TryAttract(context.Human)) return;
            // Once per movement tick, including avoidance cooldown/escape ticks.
            context.Motor.ApplyCrowdPush(deltaTime);
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);

            if (escapeRemaining > 0f)
            {
                Vector3 before = transform.position;
                context.Motor.MoveEscape(avoidanceDirection, escapeRemaining, deltaTime);
                float moved = Vector3.Distance(before, transform.position);
                escapeRemaining = moved > .00001f ? Mathf.Max(0f, escapeRemaining - moved) : 0f;
                // The simulated step is complete (or a new obstacle blocked it); resume normal routing.
                if (escapeRemaining <= .001f) escapeRemaining = 0f;
                return;
            }

            float nextStep = (context.Motor.Speed + Mathf.Max(0f, context.Motor.acceleration) * deltaTime) * deltaTime;
            float reactionDistance = Mathf.Max(nextStep, context.Motor.Speed * Mathf.Max(0f, context.Sensor.forwardReactionTime));
            float probeDistance = Mathf.Max(.05f, Mathf.Max(context.Sensor.ScaledLookAhead, reactionDistance));
            if (cooldownRemaining > 0f && !needsInitialAvoidance)
            {
                if (cachedDesiredDirection.sqrMagnitude > .000001f)
                    MoveDuringCooldown(cachedDesiredDirection, probeDistance, deltaTime);
                return;
            }

            // Share one scan clock for path guidance, forward avoidance and lateral separation.
            cooldownRemaining = Mathf.Max(.01f, avoidanceCooldown);
            Vector3 desired = context.PathGuide.GetDesiredDirection();
            cachedDesiredDirection = desired;
            if (desired.sqrMagnitude <= .000001f)
            {
                context.Motor.Stop();
                avoidanceDirection = Vector3.zero;
                needsInitialAvoidance = false;
                return;
            }

            Vector3 travel = context.Motor.PreviewDirection(desired, deltaTime);
            bool initialAvoidance = needsInitialAvoidance;
            needsInitialAvoidance = false;
            Vector3 heading = context.Motor.Direction.sqrMagnitude > .000001f ? context.Motor.Direction : desired;
            context.Sensor.BeginAvoidanceScan();
            scanPending = true;
            scanDesired = desired;
            scanDeltaTime = deltaTime;
            scanProbeDistance = probeDistance;
            scanSearchDirections = initialAvoidance || context.Sensor.GetMovementAllowedDistance(travel, probeDistance)
                < Mathf.Max(.02f, reactionDistance);
            HumanAvoidanceJobs.Enqueue(this, scanVersion, context, desired, heading, scanSearchDirections, context.Sensor.Neighbours);
        }

        internal void CancelPendingScan(int version)
        {
            if (version != scanVersion || !scanPending) return;
            scanPending = false;
            cooldownRemaining = 0f;
            needsInitialAvoidance = true;
        }

        internal void FinishAvoidanceScan(int version, HumanAvoidanceJobs.Result result,
            Unity.Collections.NativeArray<float> crowd, int start, int count)
        {
            if (version != scanVersion || !scanPending) return;
            scanPending = false;
            if (!isActiveAndEnabled || !isRunning || context.Human == null || context.Human.IsBoarding
                || context.Human.HasBoarded || context.Target == null || !context.Target.IsParked) return;
            context.Sensor.ApplyCrowdResult(result, crowd, start, count);
            context.Motor.SetCrowdPush(result.Push, Mathf.Max(.01f, avoidanceCooldown) + scanDeltaTime);
            Vector3 desired = scanDesired;
            float deltaTime = scanDeltaTime;
            float probeDistance = scanProbeDistance;
            Vector3 sideSeparation = result.Side;
            if (!scanSearchDirections)
            {
                context.Sensor.ResetOverlapWait();
                avoidanceDirection = ApplySideSeparation(desired, sideSeparation, probeDistance, deltaTime);
                MoveDuringCooldown(desired, probeDistance, deltaTime);
                return;
            }

            Vector3 best = context.Steering.FindBestDirection(desired);
            if (best.sqrMagnitude <= .000001f)
            {
                Vector3 current = context.Motor.Direction.sqrMagnitude > .000001f ? context.Motor.Direction : desired;
                if (context.Sensor.TryFindOverlapStep(current, out Vector3 escape))
                {
                    avoidanceDirection = escape;
                    escapeRemaining = Mathf.Max(.01f, context.Sensor.ScaledOverlapEscapeStep);
                    return;
                }
                best = desired;
            }
            else context.Sensor.ResetOverlapWait();
            avoidanceDirection = ApplySideSeparation(best, sideSeparation, probeDistance, deltaTime);
            MoveDuringCooldown(desired, probeDistance, deltaTime);
        }

        private Vector3 ApplySideSeparation(Vector3 heading, Vector3 separation, float probeDistance, float deltaTime)
        {
            if (separation.sqrMagnitude < .000001f || context.Steering.separationWeight <= 0f) return heading;
            float distance = HumanMovementMath.FlatDistance(transform.position, context.Target.ApproachPosition);
            float boardingRadius = context.Target.magnet != null ? context.Target.magnet.CaptureRadius : 0f;
            float fade = Mathf.InverseLerp(boardingRadius, boardingRadius + Mathf.Max(.01f, context.Sensor.ScaledSeparationRadius), distance);
            Vector3 mixed = heading * Mathf.Max(.01f, context.Steering.targetWeight)
                + separation * context.Steering.separationWeight * fade;
            float angle = Mathf.Clamp(Vector3.SignedAngle(heading, mixed, Vector3.up),
                -Mathf.Min(35f, context.Steering.maxAngle), Mathf.Min(35f, context.Steering.maxAngle));
            // Reduce lateral steering if either its intended or smoothed heading meets a wall.
            float baseline = context.Sensor.GetAllowedDistance(context.Motor.PreviewDirection(heading, deltaTime), probeDistance);
            float required = Mathf.Min(probeDistance, Mathf.Max(.02f, baseline));
            for (int i = 0; i < 4; i++)
            {
                Vector3 candidate = Quaternion.AngleAxis(angle, Vector3.up) * heading;
                if (context.Sensor.GetAllowedDistance(candidate, probeDistance) >= required
                    && context.Sensor.GetAllowedDistance(context.Motor.PreviewDirection(candidate, deltaTime), probeDistance) >= required)
                    return candidate;
                angle *= .5f;
            }
            return heading;
        }

        private void MoveDuringCooldown(Vector3 desired, float probeDistance, float deltaTime)
        {
            Vector3 travel = context.Motor.PreviewDirection(avoidanceDirection, deltaTime);
            // Do not run crowd avoidance or overlap checks during cooldown.
            // Keep static collision/grid checks so continuing cannot cross a wall.
            float allowed = context.Sensor.GetCachedMovementDistance(travel, probeDistance);
            context.Motor.Move(avoidanceDirection, desired, Mathf.Clamp01(allowed / probeDistance),
                deltaTime, allowed);
        }

        private void ResetAvoidance()
        {
            scanVersion++;
            scanPending = false;
            avoidanceDirection = Vector3.zero;
            cachedDesiredDirection = Vector3.zero;
            cooldownRemaining = 0f;
            escapeRemaining = 0f;
            context?.Sensor.ResetOverlapWait();
            context?.Sensor.ResetMovementCast();
            context?.Motor.ClearCrowdPush();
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
