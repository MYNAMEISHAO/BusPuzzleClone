using UnityEngine;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanMovementMotor : MonoBehaviour
    {
        [Min(.1f)] public float maxSpeed = 5f;
        [Min(0f), Tooltip("Try to maintain this speed after avoidance only when all ORCA/Wall constraints allow it. Startup, waypoints and blocked paths may move slower or stop.")]
        public float minSpeed = .8f;
        [Min(.1f)] public float acceleration = 8f;
        [Min(.01f)] public float startupDuration = .2f;
        [Min(1f)] public float rotationSpeed = 720f;
        public float ActualSpeed { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 Direction => Velocity.sqrMagnitude > .000001f ? Velocity.normalized : context.Transform.forward;
        public float Speed => ActualSpeed;
        private HumanMovementContext context;
        private float startupElapsed, preferredSpeed;
        private int motionVersion;
        private bool hasPreparedPosition;
        private Vector3 originalPosition;
        internal Vector3 Position => context.Transform.position;
        internal void Initialize(HumanMovementContext value) => context = value;
        public void BeginMove() => Stop();
        internal void BeginSimulationStep()
        {
            originalPosition = context.Transform.position;
            hasPreparedPosition = true;
        }
        internal float PreferredSpeed(float dt)
        {
            startupElapsed = Mathf.Min(Mathf.Max(.01f, startupDuration), startupElapsed + dt);
            float t = Mathf.Clamp01(startupElapsed / Mathf.Max(.01f, startupDuration));
            float goal = Mathf.Max(.1f, maxSpeed) * t * t * (3f - 2f * t);
            preferredSpeed = Mathf.MoveTowards(preferredSpeed, goal, Mathf.Max(.1f, acceleration) * dt);
            return preferredSpeed;
        }
        internal void MoveOrca(Vector3 velocity, float dt)
        {
            velocity.y = 0f;
            float wanted = velocity.magnitude * dt;
            float allowed = wanted > .000001f ? context.Sensor.GetAllowedDistance(velocity.normalized, wanted) : 0f;
            if (allowed < wanted - .0001f) context.PathGuide.ReportBlockedStep();
            // Do not smooth the solved velocity: that can leave the ORCA feasible region.
            // Only the visible orientation is smoothed in the motion job.
            HumanUpdateManager.QueueMotion(this, motionVersion, new HumanMotionMath.Input {
                Position = Position, Velocity = velocity, Rotation = context.Transform.rotation,
                DeltaTime = dt, Allowed = allowed, RotationSpeed = rotationSpeed });
        }
        internal bool CanCommit(int version) => version == motionVersion && isActiveAndEnabled
            && context.Human != null && context.Human.isActiveAndEnabled && !context.Human.IsBoarding && !context.Human.HasBoarded
            && context.Human.CurrentState == context.Human.RunState && context.Target != null && context.Target.IsParked
            && hasPreparedPosition && (context.Transform.position - originalPosition).sqrMagnitude < .00000001f;
        internal void Commit(HumanMotionMath.Output result)
        {
            Vector3 previousVelocity = Velocity;
            float previousSpeed = ActualSpeed;

            float actualDisplacement = Vector3.Distance(
                originalPosition,
                context.Transform.position);

            hasPreparedPosition = false;
            Velocity = result.Velocity;
            ActualSpeed = Velocity.magnitude;

            if (HumanMovementDebug.IsEnabled(context))
            {
                Debug.Log(
                    $"[{name}] COMMIT | " +
                    $"Frame={Time.frameCount}, FixedTime={Time.fixedTime:F4}, " +
                    $"PreviousSpeed={previousSpeed:F6}, " +
                    $"ActualSpeed={ActualSpeed:F6}, " +
                    $"PreviousVelocity={previousVelocity.ToString("F6")}, " +
                    $"Velocity={Velocity.ToString("F6")}, " +
                    $"JobDistance={result.Distance:F6}, " +
                    $"TransformMoved={actualDisplacement:F6}, " +
                    $"Position={context.Transform.position.ToString("F6")}",
                    this);
            }
        }
        public void Stop()
        {
            motionVersion++;
            hasPreparedPosition = false;
            startupElapsed = preferredSpeed = ActualSpeed = 0f;
            Velocity = Vector3.zero;
        }
    }
}
