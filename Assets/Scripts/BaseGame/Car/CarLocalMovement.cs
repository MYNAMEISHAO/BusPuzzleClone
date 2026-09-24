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

        [Header("Hiệu ứng Rời đi (Drive Away)")]
        public float pullOutDistance = 2.5f;
        public float pullOutSpeed = 8f;
        public float driveAwaySpeed = 20f;
        [Tooltip("90 = Rẽ Phải, -90 = Rẽ Trái")]
        public float turnAngle = -90f;

        [Header("Hiệu ứng Báo lỗi (Đâm xe)")]
        public float bumpDistance = 0.8f; // Quãng đường nhích lên
        public float bumpSpeed = 20f;

        [Header("Cảm biến chống đè xe")]
        [SerializeField] private float brakeDistance = 2.5f;
        [SerializeField] private float carWidth = 1.0f;
        [SerializeField] private LayerMask carLayer;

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
            currentState?.UpdateState(this);
            bool driving = currentState is CarInQueueState || currentState is CarMovingToSlotState || currentState is CarDrivingAwayState;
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
            var line = OwnerCar != null ? OwnerCar.Line : null;
            if (line == null) return;
            int index = line.Cars.IndexOf(OwnerCar);
            if (index > 0) line.Cars[index - 1].Visual?.Brake();
        }

        public bool IsPathBlocked()
        {
            float scaledDistance = brakeDistance * transform.lossyScale.z;
            float scaledWidth = carWidth * transform.lossyScale.x;

            Vector3 sensorOrigin = transform.position + Vector3.up * 0.5f;
            Vector3 halfExtents = new Vector3(scaledWidth / 2f, 0.5f, 0.1f);

            if (Physics.BoxCast(sensorOrigin, halfExtents, transform.forward, out RaycastHit hit, transform.rotation, scaledDistance, carLayer))
            {
                Car carAhead = hit.collider.GetComponentInParent<Car>();
                if (carAhead != null && carAhead != OwnerCar && !carAhead.IsParked)
                {
                    return true;
                }
            }
            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (currentState == null || currentState is CarDrivingAwayState) return;

            float scaledDistance = brakeDistance * transform.lossyScale.z;
            float scaledWidth = carWidth * transform.lossyScale.x;

            Vector3 sensorOrigin = transform.position + Vector3.up * 0.5f;
            Vector3 center = sensorOrigin + transform.forward * (scaledDistance / 2f);
            Vector3 size = new Vector3(scaledWidth, 1f, scaledDistance);

            Gizmos.color = new Color(1, 0, 0, 0.3f);
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(center, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.matrix = oldMatrix;
        }
#endif
    }
}