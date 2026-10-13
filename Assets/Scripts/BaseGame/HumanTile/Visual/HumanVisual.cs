using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanVisual : MonoBehaviour
    {
        private enum VisualState { None, Idle, Run, Boarding }

        [SerializeField] private Animator animator;
        [SerializeField] private TileHuman human;
        [SerializeField] private Vector2 idleStartDelayRange = new Vector2(0f, 1f);
        [SerializeField, Min(.01f)] private float animationSpeedSmooth = .1f;

        private HumanLocalMovement movement;
        private RuntimeAnimatorController currentController;
        private VisualState currentState;
        private float baseAnimatorSpeed = 1f;
        private float animationRate = 1f;
        private float idleDelayRemaining;
        private float appliedSpeed = float.NaN;

        private bool CanAnimate => animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
        private bool IsRunning => human != null && human.enabled && !human.HasBoarded && !human.IsBoarding && human.CurrentState == human.RunState;

        private void Awake()
        {
            if (human == null) human = GetComponentInParent<TileHuman>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (human != null) movement = human.GetComponent<HumanLocalMovement>();
            if (animator == null) return;
            baseAnimatorSpeed = animator.speed;
            animator.applyRootMotion = false;
        }

        private void OnEnable()
        {
            ClearVisualState();
            ResetAnimations();
            WakeUpdates();
        }

        private void OnDisable()
        {
            HumanUpdateManager.Remove(this);
            if (CanAnimate) ResetTriggers();
            if (animator != null) animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            ClearVisualState();
        }

        internal void InitializeMovement(HumanLocalMovement value) => movement = value;

        internal void WakeUpdates() => HumanUpdateManager.Wake(this);

        private void ClearVisualState()
        {
            currentState = VisualState.None;
            currentController = null;
            animationRate = 1f;
            idleDelayRemaining = 0f;
            appliedSpeed = float.NaN;
        }

        public void ResetAnimations()
        {
            if (animator == null) return;
            ClearVisualState();

            if (CanAnimate)
            {
                ResetTriggers();
                
                // 1. Rebind đưa toàn bộ Transform/Bone của Model về Pose gốc và reset Animator về Default State
                animator.Rebind();
                
                // 2. Ép nhảy ngay vào state Idle ở thời điểm 0 và cập nhật frame ngay lập tức
                animator.Play(GlobalStringConfig.HUMAN_IDLE_STATE, 0, 0f);
                animator.Update(0f);

                currentController = animator.runtimeAnimatorController;
                currentState = VisualState.Idle;
                animationRate = 1f;

                float minDelay = Mathf.Max(0f, idleStartDelayRange.x);
                float maxDelay = Mathf.Max(minDelay, idleStartDelayRange.y);
                idleDelayRemaining = Random.Range(minDelay, maxDelay);

                appliedSpeed = float.NaN;
                ApplySpeed(idleDelayRemaining > 0f ? 0f : baseAnimatorSpeed * GameSpeed.Multiplier);
            }

            WakeUpdates();
        }

        internal void ManualUpdate()
        {
            if (human == null || !CanAnimate) return;

            if (currentController != animator.runtimeAnimatorController)
            {
                currentController = animator.runtimeAnimatorController;
                currentState = VisualState.None;
                appliedSpeed = float.NaN;
            }

            bool running = IsRunning;
            VisualState desired = human.IsBoarding ? VisualState.Boarding : running ? VisualState.Run : VisualState.Idle;
            ChangeAnimation(desired);

            float targetRate = running && movement != null ? Mathf.Clamp(movement.ActualSpeed / Mathf.Max(.1f, movement.MaxSpeed), .15f, 1.5f) : 1f;
            float blend = 1f - Mathf.Exp(-GameSpeed.DeltaTime / Mathf.Max(.01f, animationSpeedSmooth));
            animationRate = Mathf.Lerp(animationRate, targetRate, blend);

            bool transitioning = animator.IsInTransition(0);
            bool idleActive = desired == VisualState.Idle && !transitioning && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == GlobalStringConfig.HUMAN_IDLE_STATE;
            float speed = baseAnimatorSpeed * GameSpeed.Multiplier * (transitioning ? 1f : animationRate);

            // Chỉ chờ khi đã vào Idle, tránh đóng băng transition từ Run.
            if (idleActive && idleDelayRemaining > 0f)
            {
                idleDelayRemaining = Mathf.Max(0f, idleDelayRemaining - GameSpeed.DeltaTime);
                if (idleDelayRemaining > 0f) speed = 0f;
            }

            bool settled = idleActive && idleDelayRemaining <= 0f && Mathf.Abs(animationRate - 1f) < .001f;

            if (settled)
            {
                animationRate = 1f;
                speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            }

            ApplySpeed(speed);
            if (settled) HumanUpdateManager.Sleep(this);
        }

        private void ChangeAnimation(VisualState state)
        {
            if (currentState == state) return;
            ResetTriggers();

            currentState = state;

            // Chuyển trực tiếp sang State bằng CrossFade để phản hồi tức thì, không bị trễ frame bởi Trigger
            if (state == VisualState.Run)
            {
                animator.CrossFadeInFixedTime(GlobalStringConfig.HUMAN_RUN_STATE, 0.1f, 0);
            }
            else if (state == VisualState.Boarding)
            {
                animator.CrossFadeInFixedTime(GlobalStringConfig.HUMAN_JUMP_STATE, 0.05f, 0);
            }
            else
            {
                animator.CrossFadeInFixedTime(GlobalStringConfig.HUMAN_IDLE_STATE, 0.1f, 0);
            }

            float minDelay = Mathf.Max(0f, idleStartDelayRange.x);
            float maxDelay = Mathf.Max(minDelay, idleStartDelayRange.y);
            idleDelayRemaining = state == VisualState.Idle ? Random.Range(minDelay, maxDelay) : 0f;

            appliedSpeed = float.NaN;
            ApplySpeed(baseAnimatorSpeed * GameSpeed.Multiplier);
        }

        private void ResetTriggers()
        {
            animator.ResetTrigger(GlobalStringConfig.HUMAN_IDLE_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_RUN_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_JUMP_TRIGGER);
        }

        private void ApplySpeed(float speed)
        {
            if (appliedSpeed == speed) return;
            animator.speed = speed;
            appliedSpeed = speed;
        }
    }
}