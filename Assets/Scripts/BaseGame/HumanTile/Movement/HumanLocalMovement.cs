using UnityEngine;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HumanMovementMotor), typeof(HumanAvoidanceSensor), typeof(HumanSteeringSolver))]
    [RequireComponent(typeof(HumanPathGuide))]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        public bool debugMovement;
        public string debugHumanName;
        private HumanMovementContext context;
        private bool isRunning;
        private int version;
        private HumanMovementMotor cachedMotor;
        private HumanOrcaMath.StuckTracker stuck;
        internal bool BypassOrcaWhileStuck => stuck.Bypass;
        public float ActualSpeed => context != null ? context.Motor.ActualSpeed : 0f;
        public float MaxSpeed
        {
            get
            {
                if (context != null) return Mathf.Max(.1f, context.Motor.maxSpeed);
                if (cachedMotor == null) cachedMotor = GetComponent<HumanMovementMotor>();
                return cachedMotor != null ? cachedMotor.maxSpeed : .1f;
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
            if (!isRunning || deltaTime <= 0f) return;
            if (context.Target == null || !context.Target.IsParked) { Stop(); return; }
            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human)
                && context.Target.magnet.TryAttract(context.Human)) return;
            context.Motor.BeginSimulationStep();
            // Waypoint advancement is independent of avoidance scheduling.
            Vector3 desired = context.PathGuide.GetDesiredDirection();
            Vector3 preferred = desired * context.Motor.PreferredSpeed(deltaTime);
            float distance = context.PathGuide.GetSteeringDistance();
            preferred = Vector3.ClampMagnitude(preferred, Mathf.Max(0f, distance) / deltaTime);
            if (HumanMovementDebug.IsEnabled(context))
            {
                Debug.Log(
                    $"[{name}][INPUT] " +
                    $"Frame={Time.frameCount}, FixedTime={Time.fixedTime:F4}, " +
                    $"Desired={desired.ToString("F4")}, " +
                    $"PreferredSpeed={preferred.magnitude:F6}, " +
                    $"SteeringDistance={distance:F6}, " +
                    $"ActualSpeedPreviousStep={context.Motor.ActualSpeed:F6}",
                    this);
            }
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
    
         
        private bool hasLoggedNavigation;
        private bool lastLoggedNarrow;
        private bool lastLoggedStuck;
        private Vector2Int lastLoggedCell;

        internal void LogNavigationState(bool narrow, bool stuck)
        {
            if (!debugMovement || context?.Human?.Owner?.NavigationGrid == null)
            {
                hasLoggedNavigation = false;
                return;
            }

            var cell = context.Human.Owner.NavigationGrid
                .WorldToCell(context.Motor.Position);

            bool stateChanged = !hasLoggedNavigation
                || narrow != lastLoggedNarrow
                || stuck != lastLoggedStuck;

            bool activeCellChanged = (narrow || stuck) && cell != lastLoggedCell;

            if (!stateChanged && !activeCellChanged)
                return;

            Debug.Log(
                $"[Human {name} | ID={context.HumanId}] " +
                $"Ô hiện tại={cell} | Ngõ hẹp={narrow} | Kẹt={stuck} | " +
                $"ORCA={(narrow || stuck ? "TẮT" : "BẬT")}",
                this);

            hasLoggedNavigation = true;
            lastLoggedCell = cell;
            lastLoggedNarrow = narrow;
            lastLoggedStuck = stuck;
        }
    }
}
