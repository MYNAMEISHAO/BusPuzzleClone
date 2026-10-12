using UnityEngine;

namespace BusPuzzle3D
{
    public class CarDrivingAwayState : ICarMoveState
    {
        private enum Phase
        {
            PullOut,
            WaitReverseBrake, // Thêm Phase mới để chờ anim phanh
            DriveAway
        }

        private Phase currentPhase;

        private Vector3 pullOutStartPos;
        private Quaternion pullOutStartRot;

        private float pullOutDistance;
        private float pullOutAngle;
        private float pullOutTravelled;
        private float driveAwayTimer;

        public void Enter(CarLocalMovement car)
        {
            currentPhase = Phase.PullOut;

            pullOutStartPos = car.transform.position;
            pullOutStartRot = car.transform.rotation;

            pullOutDistance = Mathf.Max(0f, car.pullOutDistance);
            pullOutAngle = car.turnAngle;

            pullOutTravelled = 0f;
            driveAwayTimer = 0f;

            // Bắt đầu lùi từ trạng thái đứng yên.
            car.ResetSpeed();
        }

        public void UpdateState(CarLocalMovement car)
        {
            if (currentPhase == Phase.PullOut)
            {
                UpdatePullOut(car);
            }
            else if (currentPhase == Phase.WaitReverseBrake)
            {
                UpdateWaitReverseBrake(car); // Gọi hàm chờ anim
            }
            else
            {
                UpdateDriveAway(car);
            }
        }

        private void UpdatePullOut(CarLocalMovement car)
        {
            pullOutTravelled = Mathf.Min(
                pullOutDistance,
                pullOutTravelled + car.StepDistance(car.pullOutSpeed));

            float progress = pullOutDistance > .00001f
                ? pullOutTravelled / pullOutDistance
                : 1f;

            float angle = pullOutAngle * Mathf.Deg2Rad;
            float sweptAngle = angle * progress;

            Vector3 localOffset;

            if (Mathf.Abs(angle) < .0001f)
            {
                localOffset = Vector3.back * pullOutTravelled;
            }
            else
            {
                float radius = pullOutDistance / angle;
                float halfSin = Mathf.Sin(sweptAngle * .5f);

                localOffset = new Vector3(
                    -2f * radius * halfSin * halfSin,
                    0f,
                    -radius * Mathf.Sin(sweptAngle));
            }

            car.transform.SetPositionAndRotation(
                pullOutStartPos + pullOutStartRot * localOffset,
                pullOutStartRot *
                Quaternion.Euler(0f, pullOutAngle * progress, 0f));

            if (progress < 1f)
                return;

            // Cuối cùng của pull out: Chuyển sang Phase chờ và chạy ReverseBrake
            currentPhase = Phase.WaitReverseBrake;
            car.OwnerCar.Visual?.ReverseBrake();
            car.ResetSpeed(); // Dừng xe lại trong lúc phanh
        }

        // Thêm hàm này để xử lý Phase chờ sự kiện Animation
        private void UpdateWaitReverseBrake(CarLocalMovement car)
        {
            // Kiểm tra xem Animation Event đã được gọi (IsReadyToLeave = true) chưa
            bool isReady = car.OwnerCar.Visual == null || car.OwnerCar.Visual.IsReadyToLeave;

            if (isReady)
            {
                // Khi Event được kích hoạt, chuyển sang phóng đi
                currentPhase = Phase.DriveAway;
                car.ResetSpeed(); // Đổi từ lùi sang tiến: bắt đầu tăng tốc tiến từ 0.
            }
        }

        private void UpdateDriveAway(CarLocalMovement car)
        {
            float step = car.StepDistance(car.driveAwaySpeed);

            car.transform.position += car.transform.forward * step;

            driveAwayTimer += GameSpeed.DeltaTime;

            if (driveAwayTimer < 3f)
                return;

            // Kết thúc state trước callback có thể trả xe về pool.
            var onComplete = car.OnDriveAwayDone;
            car.ChangeState(null);
            onComplete?.Invoke();
        }

        public void Exit(CarLocalMovement car)
        {
        }
    }
}