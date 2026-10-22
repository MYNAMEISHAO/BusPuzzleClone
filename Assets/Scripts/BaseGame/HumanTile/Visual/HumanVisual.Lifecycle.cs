using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanVisual : MonoBehaviour
    {
        private void Awake()
        {
            if (human == null)
                human = GetComponentInParent<TileHuman>();

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (human != null)
                movement = human.GetComponent<HumanLocalMovement>();

            if (idleFloatPivot != null)
            {
                pivotBaseLocalPosition = idleFloatPivot.localPosition;
                pivotBaseLocalScale = idleFloatPivot.localScale;
            }

            if (animator != null)
            {
                baseAnimatorSpeed = animator.speed;
                animator.applyRootMotion = false;
            }
            ConfigureBakedMode();
        }

        private void ConfigureBakedMode()
        {
            bakedActive = useBakedAnimation && bakedFilter != null && bakedRenderer != null && sourceRenderer != null
                && bakedPlayer.Bind(bakedAnimation, animationProfile, bakedFilter);
            if (bakedRenderer != null) bakedRenderer.enabled = bakedActive;
            if (sourceRenderer != null) sourceRenderer.enabled = !bakedActive;
            if (bakedActive && animator != null) animator.enabled = false;
        }

        private void OnEnable() => ResetAnimations();

        private void OnDisable()
        {
            bakedPlayer.Reset();
            ResetBoardingShadow();
            HumanUpdateManager.Remove(this);

            ResetFloat();

            if (animator != null)
            {
                // Chuẩn bị cho lần sử dụng tiếp theo từ pool.
                animator.enabled = !bakedActive;
                animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            }

            currentState = VisualState.None;
            currentController = null;
            appliedSpeed = float.NaN;
        }
    }
}
