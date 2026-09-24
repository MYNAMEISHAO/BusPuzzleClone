using UnityEngine;

namespace BusPuzzle3D
{
    public class CarMovingToSlotState : ICarMoveState
    {
        public void Enter(CarLocalMovement car) { }

        public void UpdateState(CarLocalMovement car)
        {
            if (car.TargetSlot == null) return;

            Vector3 targetPos = car.TargetSlot.transform.position;
            Vector3 moveDir = (targetPos - car.transform.position).normalized;

            if (moveDir != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDir);
                car.transform.rotation = Quaternion.Slerp(car.transform.rotation, targetRotation, car.rotationSpeed * GameSpeed.DeltaTime);
            }

            if (!car.IsPathBlocked())
            {
                car.transform.position = Vector3.MoveTowards(car.transform.position, targetPos, car.parkingSpeed * GameSpeed.DeltaTime);
                if ((car.transform.position - targetPos).sqrMagnitude < .0001f)
                {
                    car.transform.localPosition = Vector3.zero;
                    car.transform.localRotation = Quaternion.identity;

                    car.OnArrivalCallback?.Invoke();
                    car.ChangeState(null); // Đỗ xong -> Idle
                }
            }
        }

        public void Exit(CarLocalMovement car) { }
    }
}