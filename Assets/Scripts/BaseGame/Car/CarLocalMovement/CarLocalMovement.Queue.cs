using System;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class CarLocalMovement : MonoBehaviour
    {
        public void MoveInQueue(Vector3 localPos)
        {
            if (currentState is CarMovingToSlotState ||
                currentState is CarDrivingAwayState)
            {
                return;
            }

            blockMovementActive = false;
            OwnerCar?.Visual?.StopBlockForMovement();

            TargetLocalPosition = localPos;
            ChangeState(new CarInQueueState());
        }

        public Vector3 LimitQueuePosition(Vector3 wanted)
        {
            CarLine line = OwnerCar != null ? OwnerCar.Line : null;

            if (line == null || wanted.z <= transform.localPosition.z)
                return wanted;

            int index = line.Cars.IndexOf(OwnerCar);
            if (index <= 0)
                return wanted;

            Car ahead = line.Cars[index - 1];
            if (ahead == null || ahead.Line != line)
                return wanted;

            BoxCollider ownBody = OwnerCar.QueueBody;
            BoxCollider frontBody = ahead.QueueBody;
            float limit;

            if (ownBody != null && frontBody != null)
            {
                float ownFront = ProjectBoxEdge(ownBody, line.transform, true) - transform.localPosition.z;

                float frontRear = ProjectBoxEdge(frontBody, line.transform, false);

                limit = frontRear - ownFront - .01f;
            }
            else
            {
                limit = ahead.transform.localPosition.z - line.CarSpacing;
            }

            wanted.z = Mathf.Min( wanted.z, Mathf.Max(transform.localPosition.z, limit));

            return wanted;
        }

        private static float ProjectBoxEdge(
            BoxCollider box,
            Transform line,
            bool front)
        {
            Vector3 half = box.size * .5f;

            float center = line.InverseTransformPoint( box.transform.TransformPoint(box.center)).z;

            float radius =
                Mathf.Abs(line.InverseTransformVector(
                    box.transform.TransformVector(
                        Vector3.right * half.x)).z) +
                Mathf.Abs(line.InverseTransformVector( box.transform.TransformVector( Vector3.up * half.y)).z) + Mathf.Abs(line.InverseTransformVector( box.transform.TransformVector( Vector3.forward * half.z)).z);

            return center + (front ? radius : -radius);
        }

    }
}
