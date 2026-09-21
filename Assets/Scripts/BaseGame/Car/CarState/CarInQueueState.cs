using UnityEngine;

namespace BusPuzzle3D
{
    public class CarInQueueState : ICarMoveState
    {
        public void Enter(CarLocalMovement car) { }

        public void UpdateState(CarLocalMovement car)
        {
            if (car.IsPathBlocked()) return;

            car.transform.localPosition = Vector3.MoveTowards(
                car.transform.localPosition,
                car.TargetLocalPosition,
                car.queueSpeed * Time.deltaTime
            );

            if (Vector3.Distance(car.transform.localPosition, car.TargetLocalPosition) < 0.001f)
            {
                car.transform.localPosition = car.TargetLocalPosition;
                car.ChangeState(null); // Về trạng thái nghỉ (Idle)
            }
        }

        public void Exit(CarLocalMovement car) { }
    }
}