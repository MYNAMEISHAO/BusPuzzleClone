using UnityEngine;

namespace BusPuzzle3D
{
    public class CarDrivingAwayState : ICarMoveState
    {
        private enum Phase { PullOut, DriveAway }
        private Phase currentPhase;

        private Vector3 pullOutStartPos;
        private Quaternion pullOutStartRot;
        private AnimationCurve pullOutCurve;
        private float pullOutDistance;
        private float pullOutAngle;
        private float pullOutTime;
        private float pullOutProgress;
        private float driveAwayTimer;

        public void Enter(CarLocalMovement car)
        {
            currentPhase = Phase.PullOut;
            driveAwayTimer = 0f;
            pullOutTime = 0f;
            pullOutProgress = 0f;

            pullOutStartPos = car.transform.position;
            pullOutStartRot = car.transform.rotation;
            pullOutDistance = Mathf.Max(0f, car.pullOutDistance);
            pullOutAngle = car.turnAngle;
            pullOutCurve = GlobalCurveConfig.Instance.CarPullOutCurve;
        }

        public void UpdateState(CarLocalMovement car)
        {
            if (currentPhase == Phase.PullOut)
            {
                // Distance is arc length; speed sets the duration before curve easing.
                pullOutTime = pullOutDistance > 0f
                    ? Mathf.Clamp01(pullOutTime + Mathf.Max(0f, car.pullOutSpeed) * GameSpeed.DeltaTime / pullOutDistance)
                    : 1f;

                float progress = pullOutCurve != null && pullOutCurve.length > 0
                    ? Mathf.Clamp01(pullOutCurve.Evaluate(pullOutTime))
                    : pullOutTime;
                // Do not let an overshooting or decreasing curve send the car forward.
                pullOutProgress = pullOutTime >= 1f ? 1f : Mathf.Max(pullOutProgress, progress);

                float angle = pullOutAngle * Mathf.Deg2Rad;
                float sweptAngle = angle * pullOutProgress;
                Vector3 localOffset;
                if (Mathf.Abs(angle) < 0.0001f)
                {
                    localOffset = Vector3.back * (pullOutDistance * pullOutProgress);
                }
                else
                {
                    float radius = pullOutDistance / angle;
                    // Integral of -forward: the car's nose stays opposite the path tangent.
                    float halfSin = Mathf.Sin(sweptAngle * 0.5f);
                    localOffset = new Vector3(
                        -2f * radius * halfSin * halfSin,
                        0f,
                        -radius * Mathf.Sin(sweptAngle));
                }

                car.transform.SetPositionAndRotation(
                    pullOutStartPos + pullOutStartRot * localOffset,
                    pullOutStartRot * Quaternion.Euler(0f, pullOutAngle * pullOutProgress, 0f));

                if (pullOutTime >= 1f)
                {
                    car.OwnerCar?.Visual?.Rumbling();
                    currentPhase = Phase.DriveAway;
                }
            }
            else if (currentPhase == Phase.DriveAway)
            {
                car.transform.position += car.transform.forward * car.driveAwaySpeed * GameSpeed.DeltaTime;

                driveAwayTimer += GameSpeed.DeltaTime;
                if (driveAwayTimer >= 3f)
                {
                    car.OnDriveAwayDone?.Invoke();
                    car.ChangeState(null);
                }
            }
        }

        public void Exit(CarLocalMovement car) { }
    }
}
