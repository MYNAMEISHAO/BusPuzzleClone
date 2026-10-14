using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HumanMovementMotor), typeof(HumanAvoidanceSensor), typeof(HumanSteeringSolver))]
    [RequireComponent(typeof(HumanPathGuide))]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        private HumanMovementContext context;
        private bool isRunning;
        private int version;
        private HumanMovementMotor cachedMotor;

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
            HumanAvoidanceJobs.EnsureCreated();
            context ??= new HumanMovementContext(transform, this);

            if (context.Human != null) context.Human.Owner?.Pathfinder?.Forget(context.Human);

            context.Initialize(owner);
            isRunning = false;
            version++;
            context.Sensor.SetTrackingMovement(false);
        }

        public bool StartMove(Car car)
        {
            if (context == null || car == null || car.magnet == null || !car.IsParked) return false;

            context.SetTarget(car);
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

            if (context.Target == null || !context.Target.IsParked)
            {
                Stop();
                return;
            }

            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human) && context.Target.magnet.TryAttract(context.Human)) return;

            context.Motor.BeginSimulationStep();

            Vector3 desired = context.PathGuide.GetDesiredDirection();
            Vector3 preferred = desired * context.Motor.PreferredSpeed(deltaTime);
            float distance = context.PathGuide.GetSteeringDistance();

            preferred = Vector3.ClampMagnitude(preferred, Mathf.Max(0f, distance) / deltaTime);

            HumanAvoidanceJobs.Enqueue(this, version, context, preferred, deltaTime);
        }

        internal void ApplyOrca(int generation, Vector3 velocity, float dt, Vector3 preferred, bool evaluateAvoidance)
        {
            if (generation != version || !isRunning || !isActiveAndEnabled || context.Human.IsBoarding || context.Human.HasBoarded || context.Target == null || !context.Target.IsParked) return;

            if (evaluateAvoidance) context.PathGuide.ReportAvoidance(preferred, velocity);

            context.Motor.MoveOrca(velocity, dt);
        }

        public void Stop()
        {
            version++;
            isRunning = false;
            context?.Sensor.SetTrackingMovement(false);
            context?.Motor.Stop();

            if (context?.Human != null) context.Human.Owner?.Pathfinder?.Forget(context.Human);

            context?.ClearTarget();
        }

        public void Shutdown()
        {
            Stop();
            context?.Reset();
        }

        private void OnDisable() => Stop();
    }
}