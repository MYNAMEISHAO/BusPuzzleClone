using UnityEngine;

namespace BusPuzzle3D
{
    [DefaultExecutionOrder(100)]
    public sealed class HumanVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private TileHuman human;
        [Header("Animation States")]
        [SerializeField] private string idleState = "Idle";
        [SerializeField] private string runState = "Run";
        [SerializeField] private string boardingState;
        [Tooltip("Random wait in game seconds before Idle starts. X = minimum, Y = maximum.")]
        [SerializeField] private Vector2 idleStartDelayRange = new Vector2(0f, 1f);
        [SerializeField, Min(0f)] private float animationBlendDuration = .15f;
        [SerializeField, Min(.01f)] private float animationSpeedSmooth = .1f;
        [SerializeField] private bool interpolateMovement = true;
        private HumanLocalMovement movement;
        private float baseAnimatorSpeed = 1f;
        private float animationRate = 1f;
        private string currentAnim;
        private RuntimeAnimatorController currentController;
        private Transform visualPivot;
        private Vector3 previousPosition, currentPosition;
        private Quaternion previousRotation, currentRotation;
        private bool hasSamples;
        private float idleDelayRemaining;

        private bool IsRunning => human != null && human.enabled && !human.HasBoarded
            && !human.IsBoarding && human.CurrentState == human.RunState;

        private void Awake()
        {
            if (human == null) human = GetComponentInParent<TileHuman>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (human != null) movement = human.GetComponent<HumanLocalMovement>();
            if (animator == null) return;
            baseAnimatorSpeed = animator.speed;
            animator.applyRootMotion = false;
            // The physics root stays untouched; only the rendered model is interpolated.
            if (human != null && animator.transform != human.transform
                && animator.transform.parent == human.transform
                && animator.GetComponentsInChildren<Collider>(true).Length == 0)
            {
                Transform body = animator.transform;
                visualPivot = new GameObject("Human Visual Interpolation").transform;
                visualPivot.SetParent(human.transform, false);
                visualPivot.SetSiblingIndex(body.GetSiblingIndex());
                body.SetParent(visualPivot, false);
            }
        }

        private void OnEnable()
        {
            currentAnim = null;
            idleDelayRemaining = 0f;
            animationRate = 1f;
            hasSamples = false;
            ResetVisualOffset();
        }

        public void ResetAnimations()
        {
            currentAnim = null;
            currentController = null;
            idleDelayRemaining = 0f;
            animationRate = 1f;
            hasSamples = false;
            ResetVisualOffset();

            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;

            // 2. [BÍ QUYẾT TRỊ LỖI CÙNG FRAME]: Rút phích cắm và cắm lại AnimatorController
            // Thao tác này ép cỗ máy State Machine của Unity phải khởi tạo lại từ con số 0.
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            animator.runtimeAnimatorController = null;
            animator.runtimeAnimatorController = controller;

            // 3. Trả lại tốc độ chuẩn, Update() ở frame kế tiếp sẽ tự động kích hoạt state "Idle"
            animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
        }

        private void FixedUpdate()
        {
            if (!IsRunning || !interpolateMovement || visualPivot == null)
            {
                hasSamples = false;
                return;
            }
            if (!hasSamples)
            {
                previousPosition = currentPosition = human.transform.position;
                previousRotation = currentRotation = human.transform.rotation;
                hasSamples = true;
                return;
            }
            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = human.transform.position;
            currentRotation = human.transform.rotation;
        }

        private void Update()
        {
            if (human == null || animator == null) return;
            if (movement == null) movement = human.GetComponent<HumanLocalMovement>();
            bool running = IsRunning;
            string state = human.IsBoarding && !string.IsNullOrEmpty(boardingState)
                ? boardingState : running ? runState : idleState;
            ChangeAnim(state);
            float targetRate = running && movement != null
                ? Mathf.Clamp(movement.ActualSpeed / movement.MaxSpeed, .15f, 1.5f) : 1f;
            animationRate = Mathf.Lerp(animationRate, targetRate,
                1f - Mathf.Exp(-GameSpeed.DeltaTime / Mathf.Max(.01f, animationSpeedSmooth)));
            // Keep blend timing stable; synchronize the run cycle once the blend finishes.
            animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier
                * (animator.IsInTransition(0) ? 1f : animationRate);
            if (state == idleState && idleDelayRemaining > 0f && !animator.IsInTransition(0))
            {
                idleDelayRemaining = Mathf.Max(0f, idleDelayRemaining - GameSpeed.DeltaTime);
                if (idleDelayRemaining > 0f) animator.speed = 0f;
            }
        }

        private void LateUpdate()
        {
            if (!IsRunning || !interpolateMovement || !hasSamples || visualPivot == null)
            {
                ResetVisualOffset();
                return;
            }
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Mathf.Max(.0001f, Time.fixedDeltaTime));
            visualPivot.SetPositionAndRotation(
                Vector3.Lerp(previousPosition, currentPosition, alpha),
                Quaternion.Slerp(previousRotation, currentRotation, alpha));
        }

        private void ResetVisualOffset()
        {
            if (visualPivot == null) return;
            visualPivot.localPosition = Vector3.zero;
            visualPivot.localRotation = Quaternion.identity;
        }

        private void OnDisable()
        {
            currentAnim = null;
            idleDelayRemaining = 0f;
            if (animator != null) animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            hasSamples = false;
            ResetVisualOffset();
        }

        private void ChangeAnim(string animName)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            if (currentController != animator.runtimeAnimatorController)
            {
                currentController = animator.runtimeAnimatorController;
                currentAnim = null;
            }
            if (currentAnim == animName) return;
            if (string.IsNullOrEmpty(animName) || !animator.HasState(0, Animator.StringToHash(animName))) return;
            float minDelay = Mathf.Max(0f, idleStartDelayRange.x);
            float maxDelay = Mathf.Max(minDelay, idleStartDelayRange.y);
            idleDelayRemaining = animName == idleState ? Random.Range(minDelay, maxDelay) : 0f;
            // Run/boarding must resume immediately even if Idle was waiting.
            animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            if (currentAnim == null) animator.Play(animName, 0, 0f);
            else animator.CrossFadeInFixedTime(animName, animationBlendDuration, 0, 0f);
            currentAnim = animName;
        }
    }
}
