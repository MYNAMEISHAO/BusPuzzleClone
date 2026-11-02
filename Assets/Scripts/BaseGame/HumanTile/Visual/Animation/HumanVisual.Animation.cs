using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanVisual : MonoBehaviour
    {
#if UNITY_EDITOR
        [ContextMenu("Enable Animator Preview (Edit Mode)")]
        private void EnableAnimatorPreview()
        {
            if (Application.isPlaying || UnityEditor.AnimationMode.InAnimationMode()) return;
            if (animator != null) SetPreviewEnabled(animator, true);
            if (sourceRenderer != null) SetPreviewEnabled(sourceRenderer, true);
            if (bakedRenderer != null) SetPreviewEnabled(bakedRenderer, false);
        }

        [ContextMenu("Validate Baked Animation Profile")]
        private void ValidateBakedProfile()
        {
            if (animationProfile == null) { Debug.LogError("Assign Animation Profile on HumanVisual.", this); return; }
            if (!animationProfile.ValidateFor(bakedAnimation, out string error)) Debug.LogError(error, this);
            else Debug.Log("Baked animation profile is valid.", this);
        }

        private static void SetPreviewEnabled(Component component, bool enabled)
        {
            UnityEditor.Undo.RecordObject(component, "Enable Human Animator Preview");
            if (component is Behaviour behaviour) behaviour.enabled = enabled;
            else if (component is Renderer renderer) renderer.enabled = enabled;
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            UnityEditor.EditorUtility.SetDirty(component);
        }

#endif
        private float GetRunAnimationRate()
        {
            if (!IsRunning ||
                human.IsBoarding ||
                movement == null)
                return 1f;

            // Nhân vật nhỏ có bước chân ngắn hơn.
            Vector3 scale = human.transform.lossyScale;
            float size = Mathf.Max(.01f,
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));

            float referenceSpeed = runAnimationReferenceSpeed * size;

            return Mathf.Clamp(movement.ActualSpeed / referenceSpeed, 0f, 3f);
        }

        public void ResetAnimations()
        {
            ConfigureBakedMode();
            ResetFloat();

            animationNeedsEnter = true;
            currentController = null;
            animationRate = 1f;
            appliedSpeed = float.NaN;


            if (bakedActive)
            {
                ApplyStateAnimation();
                WakeUpdates();
                return;
            }

            if (animator != null &&
                animator.gameObject.activeInHierarchy &&
                animator.runtimeAnimatorController != null)
            {
                animator.enabled = true;
                animator.Rebind();

                currentController = animator.runtimeAnimatorController;
                ApplyStateAnimation();
            }

            WakeUpdates();
        }

        private HumanAnimationBehavior GetBakedBehavior()
        {
            return human.CurrentState?.AnimationBehavior(human) ?? HumanAnimationBehavior.Idle;
        }

        private void TickBakedAnimation(float dt)
        {
#if ENABLE_PROFILER
            using var profileScope = BakedMarker.Auto();
#endif
            bakedPlayer.SetBehavior(GetBakedBehavior());
            UpdateAnimationRate(dt);
            bakedPlayer.Tick(dt, animationRate, human.JumpAnimationProgress);
        }

        private void UpdateAnimationRate(float dt)
        {
            float targetRate = GetRunAnimationRate();
            float blend = 1f - Mathf.Exp(-dt / Mathf.Max(.01f, animationSpeedSmooth));
            animationRate = Mathf.Lerp(animationRate, targetRate, blend);
        }

        internal void EnterIdle()
        {
            if (bakedActive)
            {
                if (animator != null) animator.enabled = false;
                bakedPlayer.SetBehavior(HumanAnimationBehavior.Idle);
            }
            else
            {
                animator.enabled = true;
                ResetTriggers();
                animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
                animator.Play(GlobalStringConfig.HUMAN_IDLE_STATE, 0, idlePoseNormalizedTime);
                animator.Update(0f);
                animator.enabled = false;
            }

            animationRate = 1f;
            appliedSpeed = float.NaN;

            float minDelay = Mathf.Max(0f, idleStartDelayRange.x);
            float maxDelay = Mathf.Max(minDelay, idleStartDelayRange.y);

            idleDelayRemaining = Random.Range(minDelay, maxDelay);
            floatPhase = 0f;

            ResetFloat();
        }

        internal void EnterAnimatedState(bool running)
        {
            if (bakedActive)
            {
                animationRate = 1f;
                bakedPlayer.SetBehavior(GetBakedBehavior());
                return;
            }
            animator.enabled = true;
            ResetTriggers();

            animationRate = 1f;
            appliedSpeed = float.NaN;
            ApplySpeed(baseAnimatorSpeed * GameSpeed.Multiplier);

            animator.CrossFadeInFixedTime(
                running ? GlobalStringConfig.HUMAN_RUN_STATE : GlobalStringConfig.HUMAN_JUMP_STATE,
                running ? .1f : .05f, 0);

        }

        private void TickAnimatorSpeed(float dt)
        {
            if (human.IsRevealJump || (human.IsBoarding && human.PlayBoardingJump))
            {
                // Animation dùng tiến trình bay do TileHuman quản lý.
                ApplySpeed(0f);
                animator.Play(GlobalStringConfig.HUMAN_JUMP_STATE, 0, human.JumpAnimationProgress);
                return;
            }

            UpdateAnimationRate(dt);
            float rate = animator.IsInTransition(0) ? 1f : animationRate;

            ApplySpeed(baseAnimatorSpeed * GameSpeed.Multiplier * rate);
        }

        private void ResetTriggers()
        {
            animator.ResetTrigger(GlobalStringConfig.HUMAN_IDLE_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_RUN_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_JUMP_TRIGGER);
        }

        private void ApplySpeed(float speed)
        {
            if (appliedSpeed == speed)
                return;

            animator.speed = speed;
            appliedSpeed = speed;
        }

    }
}
