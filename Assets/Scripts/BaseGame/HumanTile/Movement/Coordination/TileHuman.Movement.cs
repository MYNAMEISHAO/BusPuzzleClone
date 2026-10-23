using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        public bool CanDispatchTo(Car car)
        {
            // [FLOW FIELD UPDATE]: Dùng TryGetFlowDirection thay vì HasPath của A*
            return CanStartForCar(car) && owner.Pathfinder.TryGetFlowDirection(this, transform.position, car.ApproachPosition, out _);
        }

        private bool CanStartForCar(Car car)
        {
            return isActiveAndEnabled && CanDispatch && car != null
                && car.isActiveAndEnabled && car.color == color && car.IsParked
                && car.AvailableSeats > 0 && owner != null
                && owner.Pathfinder != null && owner.NavigationGrid != null && car.magnet != null;
        }

        // Only the frozen wave may reuse eligibility. Departures remove walls and
        // cannot invalidate a route; a newly blocked cell requires a fresh check.
        internal bool BeginRunFromWave(Car car, int blockingVersion)
        {
            if (!CanStartForCar(car)) return false;
            if (owner.NavigationGrid.BlockingVersion != blockingVersion &&
                !owner.Pathfinder.TryGetFlowDirection(this, transform.position, car.ApproachPosition, out _)) return false;
            if (!car.TryReserveSeat(this)) return false;
            TargetCar = car;
            isClear = true;
            ChangeState(RunState);
            owner.OnDispatched(this);
            return true;
        }

        public void StartMovement()
        {
            if (movement == null || TargetCar == null) return;
            movement.StartMove(TargetCar);
        }

        public void TickMovement()
        {
            if (IsBoarding || HasBoarded || TargetCar == null || movement == null) return;
            movement.Tick(GameSpeed.FixedDeltaTime);
        }

        public void StopMovement()
        {
            if (movement == null) return;
            movement.Stop();
        }

        public void ChangeState(IHumanState state)
        {
            if (CurrentState == state) return;
            CurrentState?.Exit(this);
            CurrentState = state;
            owner?.UpdateNavigation(this);
            CurrentState?.Enter(this);
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
            if (humanName != null)
            {
                humanName.SetRunning(state == RunState && !HasBoarded);
            }
        }

        private void OnEnable()
        {
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
        }

        internal void ManualFixedUpdate()
        {
            if (IsBoarding)
            {
                TickBoarding(GameSpeed.FixedDeltaTime);
                return;
            }
            CurrentState?.Tick(this);
        }

        public void SetIdleLayer() => SetHumanLayer(GlobalStringConfig.LAYER_WALL);

        public void SetRunningLayer() => SetHumanLayer(GlobalStringConfig.LAYER_HUMAN);

        private void SetHumanLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0) return;
            gameObject.layer = layer;
            CacheReferences();
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] == null) continue;

                cachedColliders[i].gameObject.layer = layer;
            }
        }

    }
}
