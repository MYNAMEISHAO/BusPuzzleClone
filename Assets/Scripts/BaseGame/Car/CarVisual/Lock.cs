using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class Lock : MonoBehaviour
    {
        [SerializeField] private Transform padlock;
        [SerializeField] private Transform shackle;
        [SerializeField] private Transform chain;
        [SerializeField] private float roofOffset = .1f;
        [SerializeField, Min(.01f)] private float sizeMultiplier = .6f;
        private Vector3 shacklePosition, chainScale, prefabScale;
        private Quaternion shackleRotation, padlockRotation;
        private bool initialized;
        [SerializeField] private Animator lockAnimator;
        private static readonly int BrakeHash = Animator.StringToHash("Base Layer.Brake");
        private static readonly int IdleHash = Animator.StringToHash("Base Layer.Idle");
        private float animatorSpeed = 1f;
        [SerializeField] private Transform keyHole;
        private Renderer[] renderers;
        public Transform KeyHole => keyHole;
        public Vector3 Position => padlock != null ? padlock.position : transform.position;
        [Header("Follow car tilt")]
        [SerializeField] private Transform tiltVisual;

        [SerializeField, Min(0f)] private float yTiltMultiplier = 1f;
        [SerializeField, Min(0f)] private float zTiltMultiplier = 1f;
        [SerializeField, Min(0f)] private float tiltSmoothSpeed = 10f;

        // Bật nếu thân xe nghiêng phải bằng góc Z âm.
        [SerializeField] private bool rightTiltIsNegativeZ = true;

        private Transform carTransform;
        private Quaternion restRelativeRotation;
        private Quaternion tiltRestRotation;
        private Vector2 currentTilt;
        private bool tiltInitialized;


        private void CachePose()
        {
            if (initialized) return;
            initialized = true;
            if (lockAnimator == null) lockAnimator = GetComponentInChildren<Animator>(true);
            if (lockAnimator != null) animatorSpeed = lockAnimator.speed;
            renderers = GetComponentsInChildren<Renderer>(true);
            prefabScale = transform.localScale;
            shacklePosition = shackle.localPosition;
            shackleRotation = shackle.localRotation;
            padlockRotation = padlock.localRotation;
            chainScale = chain.localScale;
        }

        public void Initialize(Car car)
        {
            CachePose();
            if (lockAnimator != null && lockAnimator.runtimeAnimatorController != null)
            {
                lockAnimator.Rebind();
                lockAnimator.Play(IdleHash, 0, 0f);
                lockAnimator.Update(0f);
            }
            Vector3 size = car.QueueBody != null ? car.QueueBody.size : new Vector3(1.5f, 1f, 2.5f);
            transform.localPosition = car.transform.InverseTransformPoint(car.LinkAnchorPosition) + Vector3.up * roofOffset;
            transform.localScale = prefabScale * (Mathf.Min(size.x, size.z) * sizeMultiplier);
            if (car.Visual != null) transform.SetParent(car.Visual.LockMount, true);
            Show(true);
            SetProgress(0f);
            InitializeTilt(car);
        }
        private void InitializeTilt(Car car)
        {
            carTransform = car.transform;

            restRelativeRotation =
                Quaternion.Inverse(carTransform.rotation) * transform.rotation;

            if (!tiltInitialized && tiltVisual != null)
            {
                tiltRestRotation = tiltVisual.localRotation;
                tiltInitialized = true;
            }

            currentTilt = Vector2.zero;

            if (tiltVisual != null)
                tiltVisual.localRotation = tiltRestRotation;
        }

        private void LateUpdate()
        {
            if (lockAnimator != null) lockAnimator.speed = animatorSpeed * GameSpeed.Multiplier;
            if (carTransform == null || tiltVisual == null) return;

            Quaternion relativeRotation =
                Quaternion.Inverse(carTransform.rotation) * transform.rotation;

            Quaternion delta =
                Quaternion.Inverse(restRelativeRotation) * relativeRotation;

            float roll = Mathf.DeltaAngle(0f, delta.eulerAngles.z);
            float rightTilt = rightTiltIsNegativeZ ? -roll : roll;

            // Nghiêng phải: Y giảm, Z tăng.
            // Nghiêng trái: Y tăng, Z giảm.
            Vector2 targetTilt = new Vector2(
                -rightTilt * yTiltMultiplier,
                -rightTilt * zTiltMultiplier);

            float blend = 1f - Mathf.Exp(
                -tiltSmoothSpeed * Mathf.Max(0f, GameSpeed.DeltaTime));

            currentTilt = Vector2.Lerp(currentTilt, targetTilt, blend);

            tiltVisual.localRotation = tiltRestRotation
                * Quaternion.Euler(0f, currentTilt.x, currentTilt.y);
        }
        public void Show(bool visible)
        {
            CachePose();
            foreach (var item in renderers) if (item != null) item.enabled = visible;
        }

        internal void PlayBrake()
        {
            if (lockAnimator == null || !lockAnimator.isActiveAndEnabled
                || lockAnimator.runtimeAnimatorController == null) return;
            lockAnimator.speed = animatorSpeed * GameSpeed.Multiplier;
            lockAnimator.Play(BrakeHash, 0, 0f);
        }

        public void SetProgress(float progress)
        {
            CachePose();
            float t = Mathf.Clamp01(progress);
            shackle.localPosition = shacklePosition + Vector3.up * (.3f * Mathf.Clamp01(t * 2f));
            shackle.localRotation = shackleRotation * Quaternion.Euler(0f, -65f * t, 0f);
            chain.localScale = chainScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, t)));
            padlock.localRotation = padlockRotation * Quaternion.Euler(0f, 0f, -20f * t);
        }
    }
}
