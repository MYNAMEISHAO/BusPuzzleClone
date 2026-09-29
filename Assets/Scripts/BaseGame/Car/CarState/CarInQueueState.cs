using UnityEngine;

namespace BusPuzzle3D
{
    public class CarInQueueState : ICarMoveState
    {
        private bool moved;

        public void Enter(CarLocalMovement car) { moved = false; }

        public void UpdateState(CarLocalMovement car)
        {
            Vector3 previousPosition = car.transform.localPosition;
            car.transform.localPosition = car.LimitQueuePosition(Vector3.MoveTowards(
                car.transform.localPosition,
                car.TargetLocalPosition,
                car.queueSpeed * GameSpeed.DeltaTime
            ));

            moved |= (car.transform.localPosition - previousPosition).sqrMagnitude > 0f;

            if (Vector3.Distance(car.transform.localPosition, car.TargetLocalPosition) < 0.001f)
            {
                car.transform.localPosition = car.TargetLocalPosition;
                if (moved && car.OwnerCar != null && car.OwnerCar.isFirstRow
                    && Level.Instance != null && Level.Instance.WaitSlots.GetFree() == null)
                    car.OwnerCar.Visual?.Brake();
                car.ChangeState(null); // Về trạng thái nghỉ (Idle)
            }
        }

        public void Exit(CarLocalMovement car) { }
    }
}
