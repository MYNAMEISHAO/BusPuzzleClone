using UnityEngine;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HumanMovementMotor), typeof(HumanAvoidanceSensor), typeof(HumanSteeringSolver))]
    [RequireComponent(typeof(HumanPathGuide))]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker TickMarker = new Unity.Profiling.ProfilerMarker("Human.Movement.Tick");
#endif
        private HumanMovementContext context;
        private bool isRunning;
        private int version;
        private HumanMovementMotor cachedMotor;
        private HumanOrcaMath.StuckTracker stuck;
        internal bool BypassOrcaWhileStuck => stuck.Bypass;
        public float ActualSpeed => context != null ? context.Motor.ActualSpeed : 0f;
        internal bool CanReachBoardingApproach(Vector3 target)
        {
            var grid = context?.Human?.Owner?.NavigationGrid;
            if (!isRunning || grid == null) return false;
            float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);
            return grid.CanTraverseRadius(context.Motor.Position, target, context.Human, radius);
        }
        public float MaxSpeed
        {
            get
            {
                if (context != null) return context.Motor.EffectiveMaxSpeed;
                if (cachedMotor == null) cachedMotor = GetComponent<HumanMovementMotor>();
                return cachedMotor != null ? cachedMotor.EffectiveMaxSpeed : .1f;
            }
        }
        public void Initialize(TileHuman owner)
        {
            stuck = default;
            HumanAvoidanceJobs.EnsureCreated();
            context ??= new HumanMovementContext(transform, this);
            context.Initialize(owner);
            isRunning = false;
            version++;
            context.Sensor.SetTrackingMovement(false);
        }
        public bool StartMove(Car car)
        {
            if (context == null || car == null || car.magnet == null || !car.IsParked) return false;
            context.SetTarget(car);
            stuck = default;
            context.PathGuide.ResetPath();
            context.Motor.BeginMove();
            version++;
            isRunning = true;
            context.Sensor.SetTrackingMovement(true);
            return true;
        }
        public void Tick(float deltaTime)
        {
#if ENABLE_PROFILER
            using var profileScope = TickMarker.Auto();
#endif
            if (!isRunning || deltaTime <= 0f) return;
            if (context.Target == null || !context.Target.IsParked) { Stop(); return; }
            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human)
                && context.Target.magnet.TryAttract(context.Human)) return;
            context.Motor.BeginSimulationStep();
            // Waypoint advancement is independent of avoidance scheduling.
            Vector3 desired = context.PathGuide.GetDesiredDirection();
            float distance = context.PathGuide.GetSteeringDistance();

            Vector3 preferred = context.Motor.BuildPreferredVelocity(desired, distance, deltaTime);
            preferred = Vector3.ClampMagnitude(preferred, Mathf.Max(0f, distance) / deltaTime);

            var grid = context.Human.Owner?.NavigationGrid;
            if (grid != null)
            {
                Vector3 position = context.Motor.Position;
                Vector2Int cell = grid.WorldToCell(position);
                stuck.Tick(new Unity.Mathematics.float2(position.x, position.z),
                    new Unity.Mathematics.int2(cell.x, cell.y), preferred.sqrMagnitude > .0001f,
                    deltaTime, context.Steering.stuckTimeout, Mathf.Max(.001f, context.Sensor.AgentRadius * .03f));
            }
            else stuck = default;
            HumanAvoidanceJobs.Enqueue(this, version, context, preferred, deltaTime);
        }
        internal void ApplyOrca(int generation, Vector3 velocity, float dt)
        {
            if (generation != version || !isRunning || !isActiveAndEnabled || context.Human.IsBoarding
                || context.Human.HasBoarded || context.Target == null || !context.Target.IsParked) return;
            context.Motor.MoveOrca(velocity, dt);
        }
        public void Stop()
        {
            stuck = default;
            version++;
            isRunning = false;
            context?.Sensor.SetTrackingMovement(false);
            context?.Motor.Stop();
            context?.ClearTarget();
        }
        public void Shutdown() { Stop(); context?.Reset(); }
        private void OnDisable() => stuck = default;

    }
}
