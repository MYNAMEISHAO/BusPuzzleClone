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
                HumanMovementDebug.Warning(
                    context,
                    "CanMove = FALSE"
                );

                Stop();
                return;
            }

            if (TryArrive())
            {
                HumanMovementDebug.Log(
                    context,
                    "Arrive -> Magnet"
                );

                return;
            }

            Vector3 desired = context.PathGuide.GetDesiredDirection();

            if (desired.sqrMagnitude <= .001f)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PathGuide trả Vector3.zero"
                );

                HumanMovementDebug.DrawBlocked(context);

                context.Motor.Brake(deltaTime);
                return;
            }

            HumanMovementDebug.DrawDesired(
                context,
                desired
            );

            Vector3 previous = context.Motor.Direction;

            HumanMovementDebug.DrawPrevious(
                context,
                previous
            );

            Vector3 direction = context.Steering.FindBestDirection(
                desired,
                out float clearance,
                out int nearbyHumans
            );

            if (direction.sqrMagnitude <= .001f)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"Steering ZERO | desired={desired} | " +
                    $"clearance={clearance:F2} | " +
                    $"nearby={nearbyHumans}"
                );

                HumanMovementDebug.DrawBlocked(context);

                context.Motor.Brake(deltaTime);
                return;
            }

            HumanMovementDebug.DrawSteering(
                context,
                direction
            );

            float changeAngle = previous.sqrMagnitude > .001f
                ? Vector3.Angle(previous, direction)
                : 0f;

            if (changeAngle >= context.Config.debugTurnWarningAngle)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"ĐỔI HƯỚNG {changeAngle:F1}° | " +
                    $"Desired={desired} | " +
                    $"Previous={previous} | " +
                    $"Steering={direction} | " +
                    $"Clearance={clearance:F2} | " +
                    $"Nearby={nearbyHumans}"
                );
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