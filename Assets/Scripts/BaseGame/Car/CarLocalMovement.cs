using UnityEngine;
using System;

namespace BusPuzzle3D
{
    public class CarLocalMovement : MonoBehaviour
    {
        [Header("Tốc độ các trạng thái")]
        public float queueSpeed = 10f;
        public float parkingSpeed = 8f;

        [Header("Đường cong vào bãi")]
        [Min(.1f), Tooltip("Độ dài tay lái của đường cong, theo tỷ lệ khoảng cách tới bãi.")]
        public float parkingCurveBend = .4f;
        [Min(0f), Tooltip("Khoảng đi thẳng theo hướng slot trước khi dừng, tính bằng world unit.")]
        public float parkingStraightDistance = 1.5f;
        [Min(0f), Tooltip("Phát tiếng phanh khi quãng đường còn lại tới điểm đỗ nhỏ hơn khoảng này (world unit).")]
        public float parkingBrakeSoundDistance = 2f;

        [Header("Hiệu ứng Rời đi (Drive Away)")]
        public float pullOutDistance = 2.5f;
        public float pullOutSpeed = 8f;
        public float driveAwaySpeed = 20f;
        [Tooltip("90 = Rẽ Phải, -90 = Rẽ Trái")]
        public float turnAngle = -90f;

        private EffectManager effects;
        private Vector3 previousPosition;
        private ICarMoveState currentState; // Trạng thái hiện tại
        private bool blockMovementActive;
        private Vector3 blockOrigin;
        private Vector3 blockDirection;

        // Thuộc tính để các State có thể truy cập
        public WaitSlot TargetSlot { get; set; }
        public Vector3 TargetLocalPosition { get; set; }
        public Action OnArrivalCallback { get; set; }
        public Action OnDriveAwayDone { get; set; }
        public Car OwnerCar { get; private set; }

        public void Initialize(Car owner)
        {
            blockMovementActive = false;
            ChangeState(null);
            OwnerCar = owner;
            TargetSlot = null;
            OnArrivalCallback = null;
            OnDriveAwayDone = null;
            previousPosition = transform.position;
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

            // Queue advancement takes priority over Block. Continue from the
            // current position instead of returning to the Block origin.
            blockMovementActive = false;
            OwnerCar?.Visual?.StopBlockForMovement();
            TargetLocalPosition = localPos;
            ChangeState(new CarInQueueState());
        }

        public void MoveTo(WaitSlot slot, Action onArrival)
        {
            // Keep the current displacement, including after reparenting to the slot.
            blockMovementActive = false;
            TargetSlot = slot;
            OnArrivalCallback = onArrival;
            ChangeState(new CarMovingToSlotState());
        }

        public void DriveAway(Action onComplete)
        {
            blockMovementActive = false;
            OnDriveAwayDone = onComplete;
            ChangeState(new CarDrivingAwayState());
        }
        public void Bump()
        {
            if (currentState is CarMovingToSlotState || currentState is CarDrivingAwayState) return;
            OwnerCar?.Visual?.Block();
        }
        public void BeginBlockMovement()
        {
            blockOrigin = transform.localPosition;
            blockDirection = transform.localRotation * Vector3.forward;
            blockMovementActive = true;
        }

        public void ApplyBlockMovement(float distance)
        {
            if (blockMovementActive)
                transform.localPosition = blockOrigin + blockDirection * distance;
        }

        public void EndBlockMovement()
        {
            if (!blockMovementActive) return;
            transform.localPosition = blockOrigin;
            blockMovementActive = false;
        }
        private void Update()
        {
            Vector3 previousForward = transform.forward;
            if (!blockMovementActive) currentState?.UpdateState(this);
            bool driving = currentState is CarInQueueState || currentState is CarMovingToSlotState || currentState is CarDrivingAwayState;
            OwnerCar?.Visual?.UpdateTurnLean(Vector3.SignedAngle(previousForward, transform.forward, Vector3.up), driving);
            bool moving = isActiveAndEnabled && driving && (transform.position - previousPosition).sqrMagnitude > 0.0000001f;
            if (effects != null) effects.SetCarMoving(transform, OwnerCar != null ? OwnerCar.SmokePoint : null, moving);
            previousPosition = transform.position;
        }

        private void OnDisable()
        {
            blockMovementActive = false;
            if (effects != null) effects.StopCarSmoke(transform);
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
