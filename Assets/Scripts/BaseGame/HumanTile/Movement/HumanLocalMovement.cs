using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [SerializeField] private HumanMovementConfig config = new HumanMovementConfig();

        private HumanMovementContext context;
        private bool isRunning;

        public bool IsRunning => isRunning;
        public Vector3 Velocity => context != null ? context.Motor.Velocity : Vector3.zero;

        private void Awake()
        {
            config ??= new HumanMovementConfig();
            context = new HumanMovementContext(transform, config);
        }

        public void Initialize(TileHuman owner)
        {
            context.Initialize(owner);
            isRunning = false;
        }

        public bool StartMove(Car car)
        {
            if (context.Human == null) return false;
            if (car == null) return false;
            if (!car.IsParked) return false;

            context.SetTarget(car);
            context.PathGuide.Start();
            context.Motor.Start();

            isRunning = true;

            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!isRunning) return;

            if (!CanMove())
            {
                Stop();
                return;
            }

            if (TryArrive())
            {
                return;
            }

            Vector3 desired = context.PathGuide.GetDesiredDirection();

            if (desired.sqrMagnitude <= .001f)
            {
                context.Motor.Brake(deltaTime);
                return;
            }

            Vector3 direction = context.Steering.FindBestDirection(
                desired,
                out float clearance,
                out int nearbyHumans
            );

            if (direction.sqrMagnitude <= .001f)
            {
                context.Motor.Brake(deltaTime);
                return;
            }

            context.Motor.Move(
                direction,
                desired,
                clearance,
                nearbyHumans,
                deltaTime
            );
        }

        private bool CanMove()
        {
            if (context.Human == null) return false;
            if (context.Target == null) return false;
            if (!context.Target.IsParked) return false;

            return true;
        }

        private bool TryArrive()
        {
            if (context.Target == null) return false;
            if (context.Target.magnet == null) return false;
            if (!context.Target.magnet.IsWithinRange(context.Human)) return false;

            Stop();

            context.Human.Arrive();

            return true;
        }

        public void Stop()
        {
            isRunning = false;

            if (context == null) return;

            context.Motor.Stop();
            context.ClearTarget();
        }

        public void SuspendForBoarding()
        {
            Stop();
        }

        public void Shutdown()
        {
            isRunning = false;

            if (context == null) return;

            context.Reset();
        }
    }
}