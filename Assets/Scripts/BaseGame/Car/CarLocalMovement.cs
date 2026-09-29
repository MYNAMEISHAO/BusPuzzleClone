using UnityEngine;
using System;

namespace BusPuzzle3D
{
    public class CarLocalMovement : MonoBehaviour
    {
        [Header("Tốc độ các trạng thái")]
        public float queueSpeed = 10f;
        public float parkingSpeed = 8f;
        public float rotationSpeed = 10f;

        [Header("Đường cong vào bãi")]
        [Min(.1f), Tooltip("Độ dài tay lái của đường cong, theo tỷ lệ khoảng cách tới bãi.")]
        public float parkingCurveBend = .4f;
        [Min(0f), Tooltip("Khoảng đi thẳng theo hướng slot trước khi dừng, tính bằng world unit.")]
        public float parkingStraightDistance = 1.5f;

        [Header("Hiệu ứng Rời đi (Drive Away)")]
        public float pullOutDistance = 2.5f;
        public float pullOutSpeed = 8f;
        public float driveAwaySpeed = 20f;
        [Tooltip("90 = Rẽ Phải, -90 = Rẽ Trái")]
        public float turnAngle = -90f;

        [Header("Hiệu ứng Báo lỗi (Đâm xe)")]
        [Min(0f), Tooltip("Quãng nhích lên cố định trước khi phanh và lùi, dùng khi xe bị từ chối đi.")]
        public float bumpDistance = 0.8f;
        public float bumpSpeed = 20f;

        private EffectManager effects;
        private bool wasMoving;
        private Vector3 previousPosition;
        private ICarMoveState currentState; // Trạng thái hiện tại

        // Thuộc tính để các State có thể truy cập
        public WaitSlot TargetSlot { get; set; }
        public Vector3 TargetLocalPosition { get; set; }
        public Action OnArrivalCallback { get; set; }
        public Action OnDriveAwayDone { get; set; }
        public Car OwnerCar { get; private set; }

        public void Initialize(Car owner)
        {
            ChangeState(null);
            OwnerCar = owner;
            wasMoving = false;
            effects = EffectManager.Instance;
            effects.StopCarSmoke(transform);
        }

        public void ChangeState(ICarMoveState newState)
        {
            currentState?.Exit(this);
            currentState = newState;
            currentState?.Enter(this);
        }

        public void MoveInQueue(Vector3 localPos)
        {
            // Bỏ qua nếu xe đang chạy ra bãi hoặc đang rời đi
            if (currentState is CarMovingToSlotState || currentState is CarDrivingAwayState) return;

            TargetLocalPosition = localPos;
            ChangeState(new CarInQueueState());
        }

        public void MoveTo(WaitSlot slot, Action onArrival)
        {
            TargetSlot = slot;
            OnArrivalCallback = onArrival;
            ChangeState(new CarMovingToSlotState());
        }

        public void DriveAway(Action onComplete)
        {
            OnDriveAwayDone = onComplete;
            ChangeState(new CarDrivingAwayState());
        }
        public void Bump()
        {
            if (OwnerCar != null && OwnerCar.Visual != null && OwnerCar.Visual.IsBraking) return;
            if (currentState is CarBumpState || currentState is CarMovingToSlotState || currentState is CarDrivingAwayState) return;

            ChangeState(new CarBumpState());
        }
        private void Update()
        {
            Vector3 previousForward = transform.forward;
            currentState?.UpdateState(this);
            bool driving = currentState is CarInQueueState || currentState is CarMovingToSlotState || currentState is CarDrivingAwayState;
            OwnerCar?.Visual?.UpdateTurnLean(Vector3.SignedAngle(previousForward, transform.forward, Vector3.up), driving);
            bool moving = isActiveAndEnabled && driving && (transform.position - previousPosition).sqrMagnitude > 0.0000001f;
            if (moving && !wasMoving) AudioManager.Instance.PlayCarDrive();
            wasMoving = moving;
            if (effects != null) effects.SetCarMoving(transform, moving);
            previousPosition = transform.position;
        }

        private void OnDisable()
        {
            wasMoving = false;
            if (effects != null) effects.StopCarSmoke(transform);
        }

        // The rejected-move animation models an impact without physics collision callbacks.
        public void PlayBumpImpact()
        {
            OwnerCar?.Visual?.Brake();
        }

        // Only cars still belonging to the same queue constrain forward movement.
        public Vector3 LimitQueuePosition(Vector3 wanted)
        {
            CarLine line = OwnerCar != null ? OwnerCar.Line : null;
            if (line == null || wanted.z <= transform.localPosition.z) return wanted;
            int index = line.Cars.IndexOf(OwnerCar);
            if (index <= 0) return wanted;
            Car ahead = line.Cars[index - 1];
            if (ahead == null || ahead.Line != line) return wanted;
            BoxCollider ownBody = GetComponent<BoxCollider>();
            BoxCollider frontBody = ahead.GetComponent<BoxCollider>();
            float limit;
            if (ownBody != null && frontBody != null)
            {
                float ownFront = ProjectBoxEdge(ownBody, line.transform, true) - transform.localPosition.z;
                float frontRear = ProjectBoxEdge(frontBody, line.transform, false);
                limit = frontRear - ownFront - .01f;
            }
            else limit = ahead.transform.localPosition.z - line.CarSpacing;
            // Never move backwards to repair an existing overlap during a forward step.
            wanted.z = Mathf.Min(wanted.z, Mathf.Max(transform.localPosition.z, limit));
            return wanted;
        }

        private static float ProjectBoxEdge(BoxCollider box, Transform line, bool front)
        {
            Vector3 half = box.size * .5f;
            float center = line.InverseTransformPoint(box.transform.TransformPoint(box.center)).z;
            float radius = Mathf.Abs(line.InverseTransformVector(box.transform.TransformVector(Vector3.right * half.x)).z)
                + Mathf.Abs(line.InverseTransformVector(box.transform.TransformVector(Vector3.up * half.y)).z)
                + Mathf.Abs(line.InverseTransformVector(box.transform.TransformVector(Vector3.forward * half.z)).z);
            return center + (front ? radius : -radius);
        }
    }
}
