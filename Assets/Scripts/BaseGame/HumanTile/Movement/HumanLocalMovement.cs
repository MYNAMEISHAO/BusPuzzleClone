using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [SerializeField] private HumanMovementConfig config = new HumanMovementConfig();
        private HumanMovementContext context;
        private bool isRunning;

        public void Initialize(TileHuman owner)
        {
            config ??= new HumanMovementConfig();
            context ??= new HumanMovementContext(transform, config);
            context.Initialize(owner);
            isRunning = false;
        }

        public bool StartMove(Car car)
        {
            if (context.Human == null || car == null || car.magnet == null || !car.IsParked) return false;
            context.SetTarget(car);
            context.PathGuide.Start();
            context.Motor.Start();
            isRunning = true;
            if (context.Human.x == 6 && context.Human.y == 0)
                Debug.Log("[MoveProbe] StartMove thành công", this);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!isRunning) return;
            if (context.Target == null || !context.Target.IsParked)
            {
                Stop();
                return;
            }
            if (context.Target.magnet != null && context.Target.magnet.IsWithinRange(context.Human))
            {
                if (context.Target.magnet.TryAttract(context.Human)) return;
            }
            Vector3 desired = context.PathGuide.GetDesiredDirection();
            bool probe = context.Human.x == 6
          && context.Human.y == 0
          && Time.frameCount % 60 == 0;
            if (desired.sqrMagnitude <= .000001f)
            {
                context.Motor.Stop();
                return;
            }
            Vector3 direction = context.Steering.FindBestDirection(desired, out float clearance, out int nearbyHumans);
            if (direction.sqrMagnitude <= .000001f)
            {
                context.Motor.Stop();
                return;
            }
            Vector3 before = transform.position;

            context.Motor.Move(
                direction, desired, clearance, nearbyHumans, deltaTime);

            if (probe)
            {
                Debug.Log(context.Human.name + 
                    $" [MoveProbe] deltaTime={deltaTime}, " +
                    $"movedImmediately={Vector3.Distance(before, transform.position):F6}",
                    this);
            }
        }

        public void Stop()
        {
            isRunning = false;
            if (context == null) return;
            context.Motor.Stop();
            context.ClearTarget();
        }

        public void Shutdown()
        {
            isRunning = false;
            context?.Reset();
        }
    }
}
