using UnityEngine;

namespace BusPuzzle3D
{
    public class CarDrivingAwayState : ICarMoveState
    {
        private enum Phase { PullOut, DriveAway }
        private Phase currentPhase;

        private Vector3 pullOutTargetPos;
        private Quaternion pullOutTargetRot;
        private float driveAwayTimer;

        public void Enter(CarLocalMovement car)
        {
            currentPhase = Phase.PullOut;
            driveAwayTimer = 0f;

            pullOutTargetPos = car.transform.position - car.transform.forward * car.pullOutDistance;
            pullOutTargetRot = car.transform.rotation * Quaternion.Euler(0, car.turnAngle, 0);
        }

        public void UpdateState(CarLocalMovement car)
        {
            if (currentPhase == Phase.PullOut)
            {
                car.transform.position = Vector3.MoveTowards(car.transform.position, pullOutTargetPos, car.pullOutSpeed * Time.deltaTime);
                car.transform.rotation = Quaternion.Slerp(car.transform.rotation, pullOutTargetRot, car.rotationSpeed * Time.deltaTime);

                bool posReached = Vector3.Distance(car.transform.position, pullOutTargetPos) < 0.1f;
                bool rotReached = Quaternion.Angle(car.transform.rotation, pullOutTargetRot) < 2f;

                if (posReached && rotReached)
                {
                    currentPhase = Phase.DriveAway;
                }
                
            }
            else if (currentPhase == Phase.DriveAway)
            {
                car.transform.position += car.transform.forward * car.driveAwaySpeed * Time.deltaTime;

                driveAwayTimer += Time.deltaTime;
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