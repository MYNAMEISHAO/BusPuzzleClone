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
        private Vector3 scanTravel;
        private float scanReactionDistance;
        public float ActualSpeed => context != null ? context.Motor.ActualSpeed : 0f;
        private HumanMovementMotor cachedMotor;
        public float MaxSpeed
        {
            get
            {
                if (context != null) return Mathf.Max(.1f, context.Motor.maxSpeed);
                if (cachedMotor == null) cachedMotor = GetComponent<HumanMovementMotor>();
                return cachedMotor != null ? Mathf.Max(.1f, cachedMotor.maxSpeed) : .1f;
            }
        }

        public void Initialize(TileHuman owner)
        {
            HumanAvoidanceJobs.EnsureCreated();
            context ??= new HumanMovementContext(transform, this);
            context.Initialize(owner);
            context.Sensor.SetTrackingMovement(false);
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
            context.Sensor.SetTrackingMovement(true);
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
            context.Motor.BeginSimulationStep();
            context.Motor.ApplyCrowdPush(deltaTime);
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);

            if (escapeRemaining > 0f)
            {
                context.Motor.MoveEscape(avoidanceDirection, escapeRemaining, deltaTime);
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
            scanTravel = travel;
            scanReactionDistance = Mathf.Max(.02f, reactionDistance);
            scanSearchDirections = initialAvoidance;
            HumanAvoidanceJobs.Enqueue(this, scanVersion, context, desired, heading, context.Sensor.Neighbours);
        }

        internal SpherecastCommand CreateForwardCommand() => context.Sensor.CreateForwardCommand(scanTravel, scanProbeDistance);

        internal void CommitEscapeDistance(float moved)
        {
            escapeRemaining = moved > .00001f ? Mathf.Max(0f, escapeRemaining - moved) : 0f;
            if (escapeRemaining <= .001f) escapeRemaining = 0f;
        }

        internal void CancelPendingScan(int version)
        {
            if (version != scanVersion || !scanPending) return;
            scanPending = false;
            cooldownRemaining = 0f;
            needsInitialAvoidance = true;
        }

        private Vector3 scanSide, scanBest;
        private readonly Vector3[] sideCandidates = new Vector3[4];
        private int directionProbeStart, sideProbeStart;
        private bool scanReadyToMove;

        private bool IsScanValid(int version) => version == scanVersion && scanPending
            && isActiveAndEnabled && isRunning && context.Human != null && !context.Human.IsBoarding
            && !context.Human.HasBoarded && context.Target != null && context.Target.IsParked;

        internal void PrepareDirectionProbes(int version, HumanAvoidanceJobs.Result result,
            Unity.Collections.NativeArray<float> crowd, int start, int count, RaycastHit forwardHit, HumanPhysicsBatch probes)
        {
            if (!IsScanValid(version)) return;
            scanReadyToMove = false;
            scanSearchDirections |= context.Sensor.ResolveForwardCommand(forwardHit, scanTravel, scanProbeDistance) < scanReactionDistance;
            context.Sensor.ApplyCrowdResult(result, crowd, start, count);
            context.Motor.SetCrowdPush(result.Push, Mathf.Max(.01f, avoidanceCooldown) + scanDeltaTime);
            scanSide = result.Side;
            directionProbeStart = -1;
            if (!scanSearchDirections) return;
            int samples = Mathf.Max(5, context.Steering.sampleCount);
            for (int i = 0; i < samples; i++)
            {
                int index = probes.Add(context.Sensor, context.Steering.SampleDirection(scanDesired, i),
                    Mathf.Max(.01f, context.Sensor.ScaledLookAhead), true);
                if (i == 0) directionProbeStart = index;
            }
        }

        internal void PrepareSideProbes(int version, HumanPhysicsBatch directions, HumanPhysicsBatch sides)
        {
            if (!IsScanValid(version)) return;
            scanBest = scanSearchDirections ? context.Steering.FindBestDirection(scanDesired, directions, directionProbeStart) : scanDesired;
            if (scanBest.sqrMagnitude <= .000001f)
            {
                Vector3 current = context.Motor.Direction.sqrMagnitude > .000001f ? context.Motor.Direction : scanDesired;
                if (context.Sensor.TryFindOverlapStep(current, out Vector3 escape))
                {
                    avoidanceDirection = escape;
                    escapeRemaining = Mathf.Max(.01f, context.Sensor.ScaledOverlapEscapeStep);
                    scanPending = false;
                    return;
                }
                scanBest = scanDesired;
            }
            else context.Sensor.ResetOverlapWait();
            scanReadyToMove = true;
            sideProbeStart = -1;
            if (scanSide.sqrMagnitude < .000001f || context.Steering.separationWeight <= 0f) return;
            float distance = HumanMovementMath.FlatDistance(context.Motor.Position, context.Target.ApproachPosition);
            float boardingRadius = context.Target.magnet != null ? context.Target.magnet.CaptureRadius : 0f;
            float fade = Mathf.InverseLerp(boardingRadius, boardingRadius + Mathf.Max(.01f, context.Sensor.ScaledSeparationRadius), distance);
            Vector3 mixed = scanBest * Mathf.Max(.01f, context.Steering.targetWeight)
                + scanSide * context.Steering.separationWeight * fade;
            float angle = Mathf.Clamp(Vector3.SignedAngle(scanBest, mixed, Vector3.up),
                -Mathf.Min(35f, context.Steering.maxAngle), Mathf.Min(35f, context.Steering.maxAngle));
            if (Mathf.Abs(angle) < .001f) return;
            sideProbeStart = sides.Add(context.Sensor, context.Motor.PreviewDirection(scanBest, scanDeltaTime), scanProbeDistance, false);
            for (int i = 0; i < 4; i++)
            {
                Vector3 candidate = Quaternion.AngleAxis(angle, Vector3.up) * scanBest;
                sideCandidates[i] = candidate;
                sides.Add(context.Sensor, candidate, scanProbeDistance, false);
                sides.Add(context.Sensor, context.Motor.PreviewDirection(candidate, scanDeltaTime), scanProbeDistance, false);
                angle *= .5f;
            }
        }

        internal void FinishAvoidanceScan(int version, HumanPhysicsBatch sides)
        {
            if (!IsScanValid(version) || !scanReadyToMove) return;
            scanPending = false;
            avoidanceDirection = scanBest;
            if (sideProbeStart >= 0)
            {
                float required = Mathf.Min(scanProbeDistance, Mathf.Max(.02f, sides[sideProbeStart]));
                for (int i = 0; i < 4; i++)
                    if (sides[sideProbeStart + 1 + i * 2] >= required && sides[sideProbeStart + 2 + i * 2] >= required)
                    { avoidanceDirection = sideCandidates[i]; break; }
            }
            MoveDuringCooldown(scanDesired, scanProbeDistance, scanDeltaTime);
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
            context?.Sensor.SetTrackingMovement(false);
            isRunning = false;
            needsInitialAvoidance = false;
            ResetAvoidance();
            if (context == null) return;
            context.Motor.Stop();
            context.ClearTarget();
        }

        public void Shutdown()
        {
            context?.Sensor.SetTrackingMovement(false);
            isRunning = false;
            needsInitialAvoidance = false;
            ResetAvoidance();
            context?.Reset();
        }
    }
}
