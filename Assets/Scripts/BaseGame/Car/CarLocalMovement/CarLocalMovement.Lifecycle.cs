using System;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class CarLocalMovement : MonoBehaviour
    {
        public void MoveTo(WaitSlot slot, Action onArrival)
        {
            blockMovementActive = false;
            TargetSlot = slot;
            OnArrivalCallback = onArrival;
            ChangeState(new CarMovingToSlotState());
        }

        public void DriveAway(Action onComplete)
        {
            blockMovementActive = false;
            OnDriveAwayDone = onComplete;
            ChangeState(new CarDrivingAwayState());
        }

        public void Bump()
        {
            if (currentState is CarMovingToSlotState ||
                currentState is CarDrivingAwayState)
            {
                return;
            }

            OwnerCar?.Visual?.Block();
        }

        public void BeginBlockMovement()
        {
            ResetSpeed();

            blockOrigin = transform.localPosition;
            blockDirection = transform.localRotation * Vector3.forward;
            blockMovementActive = true;
        }

        public void ApplyBlockMovement(float distance)
        {
            if (blockMovementActive)
            {
                transform.localPosition = blockOrigin + blockDirection * distance;
            }
        }

        public void EndBlockMovement()
        {
            if (!blockMovementActive)
                return;

            transform.localPosition = blockOrigin;
            blockMovementActive = false;
            ResetSpeed();
        }

        private void Update()
        {
            OwnerCar?.TickHiddenColor(GameSpeed.DeltaTime);
            Vector3 previousForward = transform.forward;

            if (!blockMovementActive)
                currentState?.UpdateState(this);

            bool driving = currentState is CarInQueueState || currentState is CarMovingToSlotState || currentState is CarDrivingAwayState;

            OwnerCar?.Visual?.UpdateTurnLean( Vector3.SignedAngle( previousForward, transform.forward, Vector3.up), driving);

            bool moving = isActiveAndEnabled && driving && (transform.position - previousPosition).sqrMagnitude > .0000001f;

            if (effects != null)
            {
                effects.SetCarMoving( transform, OwnerCar != null ? OwnerCar.SmokePoint : null, moving);
            }

            previousPosition = transform.position;
        }

        public void StopForPool()
        {
            blockMovementActive = false;

            OnArrivalCallback = null;
            OnDriveAwayDone = null;

            ChangeState(null);

            TargetSlot = null;
            TargetLocalPosition = Vector3.zero;
            ResetSpeed();

            if (effects != null)
                effects.StopCarSmoke(transform);
        }

        private void OnDisable()
        {
            StopForPool();
        }

    }
}
