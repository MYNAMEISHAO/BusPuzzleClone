using UnityEngine;

namespace BusPuzzle3D
{
    public class CarBumpState : ICarMoveState
    {
        private enum Phase { Forward, Backward }
        private Phase currentPhase;

        private Vector3 startPos;
        private Vector3 bumpPos;

        public void Enter(CarLocalMovement car)
        {
            currentPhase = Phase.Forward;
            startPos = car.transform.localPosition;

            bumpPos = startPos + new Vector3(0, 0, car.bumpDistance);
            { /* Logging disabled. */ }
        }

        public void UpdateState(CarLocalMovement car)
        {

            if (currentPhase == Phase.Forward)
            {
                // Giật mạnh lên trước
                Vector3 wanted = Vector3.MoveTowards(car.transform.localPosition, bumpPos, car.bumpSpeed * GameSpeed.DeltaTime);
                Vector3 allowed = car.LimitQueuePosition(wanted);
                bool hitFrontCar = allowed.z < wanted.z - .00001f;
                car.transform.localPosition = allowed;

                if (hitFrontCar || Vector3.Distance(car.transform.localPosition, bumpPos) < 0.01f)
                {
                    car.PlayBumpImpact();
                    currentPhase = Phase.Backward; // Đụng rồi thì nảy lại
                }
            }
            else if (currentPhase == Phase.Backward)
            {
                // Lùi về vị trí đích (vị trí ban đầu xếp hàng)
                car.transform.localPosition = Vector3.MoveTowards(car.transform.localPosition, car.TargetLocalPosition, car.bumpSpeed * GameSpeed.DeltaTime);

                if (Vector3.Distance(car.transform.localPosition, car.TargetLocalPosition) < 0.001f)
                {
                    car.transform.localPosition = car.TargetLocalPosition;
                    car.ChangeState(null); // Hoàn thành, trở về trạng thái Idle chờ lệnh
                }
            }
        }

        public void Exit(CarLocalMovement car) { }
    }
}
