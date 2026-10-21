using UnityEngine;

namespace BusPuzzle3D
{
    public class CarDrivingAwayState : ICarMoveState
    {
        private enum Phase
        {
            PullOut,
            WaitReverseBrake, // Chờ Animation Event trước khi tiến đi.
            DriveAway
        }

        private Phase currentPhase;

        private Vector3 pullOutStartPos;
        private Quaternion pullOutStartRot;

        private float pullOutDistance;
        private float pullOutCurveDistance;
        private float pullOutAngle;
        private float pullOutTravelled;
        private float pullOutTimer;
        private float reverseTopSpeed;
        private float reverseAcceleration;
        private float accelerationTime;
        private float accelerationDistance;
        private float cruiseTime;
        private float brakeTime;
        private float driveAwayTimer;

        public void Enter(CarLocalMovement car)
        {
            currentPhase = Phase.PullOut;

            pullOutStartPos = car.transform.position;
            pullOutStartRot = car.transform.rotation;

            float variation = Mathf.Max(0f, car.pullOutDistanceRandom);
            float offset = variation > 0f ? Random.Range(-variation, variation) : 0f;
            pullOutCurveDistance = Mathf.Max(0f, car.pullOutDistance + offset);
            pullOutDistance = pullOutCurveDistance + Mathf.Max(0f, car.pullOutStraightDistance);
            pullOutAngle = car.turnAngle;

            pullOutTravelled = 0f;
            pullOutTimer = 0f;
            reverseTopSpeed = Mathf.Max(.01f, car.pullOutSpeed);
            // Giữ nguyên điểm kết thúc; dành tối đa 20% quãng lùi cho phanh.
            brakeTime = Mathf.Min(Mathf.Max(.01f, car.pullOutBrakeDuration),
                .4f * pullOutDistance / reverseTopSpeed);
            reverseAcceleration = Mathf.Max(.01f, car.reverseAcceleration);

            // Giải D = v²/(2a) + v*tPhanh/2 để giữ đúng gia tốc,
            // đồng thời nối liên tục quãng tăng tốc và quãng phanh.
            float halfBrakeTime = .5f * brakeTime;
            float denominator = Mathf.Sqrt(halfBrakeTime * halfBrakeTime
                + 2f * pullOutDistance / reverseAcceleration) + halfBrakeTime;
            reverseTopSpeed = Mathf.Min(reverseTopSpeed,
                denominator > 0f ? 2f * pullOutDistance / denominator : 0f);
            float brakeDistance = .5f * reverseTopSpeed * brakeTime;
            accelerationTime = reverseTopSpeed / reverseAcceleration;
            accelerationDistance = .5f * reverseTopSpeed * accelerationTime;
            cruiseTime = reverseTopSpeed > 0f
                ? Mathf.Max(0f, (pullOutDistance - accelerationDistance - brakeDistance) / reverseTopSpeed)
                : 0f;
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
                UpdateWaitReverseBrake(car);
            }
            else
            {
                UpdateDriveAway(car);
            }
        }

        private void UpdatePullOut(CarLocalMovement car)
        {
            // Tính theo thời gian tuyệt đối để frame dài không bỏ qua điểm bắt đầu phanh.
            pullOutTimer += Mathf.Max(0f, GameSpeed.DeltaTime);
            float endTime = accelerationTime + cruiseTime + brakeTime;
            if (pullOutDistance <= .00001f || pullOutTimer >= endTime)
            {
                pullOutTravelled = pullOutDistance;
                car.ResetSpeed();
            }
            else if (pullOutTimer < accelerationTime)
            {
                car.ResetSpeed(reverseAcceleration * pullOutTimer);
                pullOutTravelled = .5f * reverseAcceleration * pullOutTimer * pullOutTimer;
            }
            else if (pullOutTimer < accelerationTime + cruiseTime)
            {
                car.ResetSpeed(reverseTopSpeed);
                pullOutTravelled = accelerationDistance + reverseTopSpeed * (pullOutTimer - accelerationTime);
            }
            else
            {
                float remainingTime = endTime - pullOutTimer;
                float deceleration = reverseTopSpeed / brakeTime;
                car.ResetSpeed(deceleration * remainingTime);
                pullOutTravelled = pullOutDistance - .5f * deceleration * remainingTime * remainingTime;
            }

            float curveTravelled = Mathf.Min(pullOutTravelled, pullOutCurveDistance);
            float progress = pullOutCurveDistance > .00001f
                ? curveTravelled / pullOutCurveDistance : 1f;

            float angle = pullOutAngle * Mathf.Deg2Rad;
            float sweptAngle = angle * progress;

            Vector3 localOffset;

            if (Mathf.Abs(angle) < .0001f)
            {
                localOffset = Vector3.back * curveTravelled;
            }
            else
            {
                float radius = pullOutCurveDistance / angle;
                float halfSin = Mathf.Sin(sweptAngle * .5f);

                localOffset = new Vector3( -2f * radius * halfSin * halfSin, 0f, -radius * Mathf.Sin(sweptAngle));
            }

            // Hết cung quay thì giữ góc và tiếp tục lùi theo hướng xe lúc đó.
            float straightTravelled = Mathf.Max(0f, pullOutTravelled - pullOutCurveDistance);
            localOffset += Quaternion.Euler(0f, pullOutAngle, 0f) * Vector3.back * straightTravelled;
            car.transform.SetPositionAndRotation( pullOutStartPos + pullOutStartRot * localOffset, pullOutStartRot * Quaternion.Euler(0f, pullOutAngle * progress, 0f));

            if (pullOutDistance > .00001f && pullOutTimer < endTime)
                return;

            // Cuối cùng của pull out: Chuyển sang Phase chờ và chạy ReverseBrake
            currentPhase = Phase.WaitReverseBrake;
            car.OwnerCar.TurnOnDepartureLights();
            car.OwnerCar.Visual?.ReverseBrake();
            car.ResetSpeed(); // Dừng xe lại trong lúc phanh
        }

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

        public void Exit(CarLocalMovement car) { }
    }
}
