using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private TileHuman human;
        private float baseAnimatorSpeed = 1f;
        private string currentAnim;
        private RuntimeAnimatorController currentController;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null) baseAnimatorSpeed = animator.speed;
        }

        private void OnEnable()
        {
            currentAnim = null;
        }

        private void Update()
        {
            if (animator != null) animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
        }

        private void LateUpdate()
        {
            if (human == null) return;
            bool running = human.enabled && !human.HasBoarded && human.CurrentState == human.RunState;
            ChangeAnim(running ? GlobalStringConfig.ANIM_RUN : GlobalStringConfig.ANIM_IDLE);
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
            animator.ResetTrigger(GlobalStringConfig.ANIM_RUN);
            animator.ResetTrigger(GlobalStringConfig.ANIM_IDLE);
            animator.applyRootMotion = false;
            animator.SetTrigger(animName);
            currentAnim = animName;
        }
    }
}
