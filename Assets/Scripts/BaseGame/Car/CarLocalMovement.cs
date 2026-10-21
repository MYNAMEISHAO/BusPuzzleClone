using System;
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class CarLocalMovement : MonoBehaviour
    {
        [Header("Tốc độ tối đa")]
        public float queueSpeed = 10f;

        public float parkingSpeed = 8f;

        [Header("Tăng tốc")]
        [Min(.01f)]
        [Tooltip("Mức tăng tốc mỗi giây, dùng chung cho các trạng thái di chuyển.")]
        public float acceleration = 12f;

        [Min(.01f), Tooltip("Gia tốc riêng khi lùi ra khỏi slot.")]
        public float reverseAcceleration = 6f;

        // Tốc độ được điều khiển, chưa tính việc bị giới hạn bởi xe trước.
        public float CurrentSpeed { get; private set; }

        [Header("Đường cong vào bãi")]
        [Min(.1f)]
        [Tooltip("Độ dài tay lái của đường cong, theo tỷ lệ khoảng cách tới bãi.")]
        public float parkingCurveBend = .4f;

        [Min(0f)]
        [Tooltip("Khoảng đi thẳng theo hướng slot trước khi dừng.")]
        public float parkingStraightDistance = 1.5f;

        [Min(0f)]
        [Tooltip("Phát tiếng phanh khi quãng đường còn lại nhỏ hơn khoảng này.")]
        public float parkingBrakeSoundDistance = 2f;

        [Header("Rời bãi")]
        public float pullOutDistance = 2.5f;

        [Min(0f), Tooltip("Biên độ random cộng/trừ vào khoảng lùi, lấy một lần khi rời slot. 0 để tắt.")]
        public float pullOutDistanceRandom = .15f;

        [Min(0f), Tooltip("Quãng lùi thẳng thêm sau khi xe quay đủ góc, trước khi dừng. 0 để tắt.")]
        public float pullOutStraightDistance = .35f;

        public float pullOutSpeed = 8f;

        [Min(.01f), Tooltip("Thời gian phanh cuối đoạn lùi. Quãng lùi ngắn tự rút thời gian phanh để giữ đoạn phanh trong 20% quãng đường cuối.")]
        public float pullOutBrakeDuration = .12f;

        public float driveAwaySpeed = 20f;

        [Tooltip("90 = Rẽ phải, -90 = Rẽ trái")]
        public float turnAngle = -90f;

        private EffectManager effects;

        private Vector3 previousPosition;

        private ICarMoveState currentState;

        private bool blockMovementActive;

        private Vector3 blockOrigin;

        private Vector3 blockDirection;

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

            if (effects != null)
                effects.StopCarSmoke(transform);
        }

        public void ChangeState(ICarMoveState newState)
        {
            bool wasStopped = currentState == null;

            currentState?.Exit(this);
            currentState = newState;

            // Đang chạy chuyển tiếp sang trạng thái chạy:
            // giữ tốc độ để không khựng về 0.
            if (wasStopped || currentState == null)
                ResetSpeed();

            currentState?.Enter(this);
        }

        public void ResetSpeed(float initialSpeed = 0f)
        {
            CurrentSpeed = Mathf.Max(0f, initialSpeed);
        }

        // Mỗi state gọi đúng một lần trong một Update.
        // Trả về quãng đường được đi trong frame.
        public float StepDistance(float targetSpeed, bool reversing = false)
        {
            float dt = Mathf.Max(0f, GameSpeed.DeltaTime);
            if (dt <= 0f)
                return 0f;

            targetSpeed = Mathf.Max(0f, targetSpeed);
            float rate = Mathf.Max(.01f, reversing ? reverseAcceleration : acceleration);
            float initialSpeed = CurrentSpeed;

            // Tính quãng đường theo gia tốc, kể cả frame chạm tốc độ tối đa.
            float changeTime = Mathf.Min( dt, Mathf.Abs(targetSpeed - initialSpeed) / rate);

            CurrentSpeed = Mathf.MoveTowards( initialSpeed, targetSpeed, rate * dt);

            float acceleratingDistance = (initialSpeed + CurrentSpeed) * .5f * changeTime;

            float constantDistance = CurrentSpeed * (dt - changeTime);

            return acceleratingDistance + constantDistance;
        }

    }
}
