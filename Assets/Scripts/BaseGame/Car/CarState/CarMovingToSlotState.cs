using UnityEngine;

namespace BusPuzzle3D
{
    public class CarMovingToSlotState : ICarMoveState
    {
        private const int Samples = 64;
        private readonly float[] lengths = new float[Samples + 1];
        private Vector3 start, control1, control2, entry, destination;
        private Quaternion destinationRotation;
        private float curveLength, straightLength, travelled;
        private bool brakeSoundPlayed;

        public void Enter(CarLocalMovement car)
        {
            brakeSoundPlayed = false;
            if (car.TargetSlot == null) return;
            car.OwnerCar?.Visual?.BeginParkingApproach();
            BuildRoute(car);

            // Reset vận tốc về 0 để bắt đầu tăng tốc từ lúc xuất phát
            car.ResetSpeed(20f);
        }

        private void BuildRoute(CarLocalMovement car)
        {
            start = car.transform.position;
            destination = car.TargetSlot.transform.position;
            destinationRotation = car.TargetSlot.transform.rotation;
            Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
            Vector3 slotForward = Vector3.ProjectOnPlane(car.TargetSlot.transform.forward, Vector3.up).normalized;
            float distance = Vector3.Distance(start, destination);
            straightLength = Mathf.Min(Mathf.Max(0f, car.parkingStraightDistance), distance * .4f);
            entry = destination - slotForward * straightLength;
            float handle = Mathf.Max(.01f, Vector3.Distance(start, entry) * Mathf.Clamp(car.parkingCurveBend, .1f, 1f));
            control1 = start + forward * handle;
            control2 = entry - slotForward * handle;
            lengths[0] = 0f;
            Vector3 previous = start;
            for (int i = 1; i <= Samples; i++)
            {
                Vector3 point = Position((float)i / Samples);
                lengths[i] = lengths[i - 1] + Vector3.Distance(previous, point);
                previous = point;
            }
            curveLength = lengths[Samples];
            travelled = 0f;
        }

        public void UpdateState(CarLocalMovement car)
        {
            if (car.TargetSlot == null) return;
            // Slots may be rearranged while a car is approaching. Preserve the current heading.
            if ((car.TargetSlot.transform.position - destination).sqrMagnitude > .0001f
                || Quaternion.Angle(car.TargetSlot.transform.rotation, destinationRotation) > .1f)
                BuildRoute(car);

            float total = curveLength + straightLength;
            
            // SỬ DỤNG StepDistance ĐỂ TÍNH QUÃNG ĐƯỜNG CÓ GIA TỐC
            travelled = Mathf.Min(total, travelled + car.StepDistance(car.parkingSpeed));

            Vector3 previousForward = car.transform.forward;
            if (travelled < curveLength)
            {
                int sample = 1;
                while (sample < Samples && lengths[sample] < travelled) sample++;
                float fraction = Mathf.InverseLerp(lengths[sample - 1], lengths[sample], travelled);
                float t = (sample - 1 + fraction) / Samples;
                Vector3 heading = Tangent(t);
                heading.y = 0f;
                car.transform.position = Position(t);
                // Head follows the curve tangent; independent rotation smoothing would cause sliding.
                if (heading.sqrMagnitude > .000001f) car.transform.rotation = Quaternion.LookRotation(heading);
            }
            else
            {
                float t = straightLength > .00001f ? (travelled - curveLength) / straightLength : 1f;
                car.transform.SetPositionAndRotation(Vector3.Lerp(entry, destination, t), destinationRotation);
            }
            car.OwnerCar?.Visual?.UpdateTurnLean(Vector3.SignedAngle(previousForward, car.transform.forward, Vector3.up), true);
            if (!brakeSoundPlayed && total - travelled <= Mathf.Max(0f, car.parkingBrakeSoundDistance))
            {
                brakeSoundPlayed = true;
                AudioManager.Instance.PlayCarBrake();
            }
            if (travelled < total) return;

            car.transform.SetPositionAndRotation(destination, destinationRotation);
            car.ResetSpeed(); // Reset tốc độ về 0 khi đã đỗ hẳn vào ô
            car.ChangeState(null);
            car.OwnerCar?.Visual?.Parking();
            car.OnArrivalCallback?.Invoke();
        }

        private Vector3 Position(float t)
        {
            float u = 1f - t;
            return u * u * u * start + 3f * u * u * t * control1
                + 3f * u * t * t * control2 + t * t * t * entry;
        }

        private Vector3 Tangent(float t)
        {
            float u = 1f - t;
            return 3f * u * u * (control1 - start) + 6f * u * t * (control2 - control1)
                + 3f * t * t * (entry - control2);
        }

        public void Exit(CarLocalMovement car) { }
    }
}