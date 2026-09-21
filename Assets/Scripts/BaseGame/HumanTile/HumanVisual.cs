using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent, RequireComponent(typeof(TileHuman))]
    public sealed class HumanVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        private TileHuman human;
        private string currentAnim;
        private RuntimeAnimatorController currentController;

        private void Awake()
        {
            human = GetComponent<TileHuman>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
        }

        private void OnEnable()
        {
            currentAnim = null;
        }

        private void LateUpdate()
        {
            if (human.enabled && !human.HasBoarded && human.CurrentState == human.RunState)
                OnRun();
            else
                OnIdle();
        }

        public void OnRun() => ChangeAnim(GlobalStringConfig.ANIM_RUN);

        public void OnIdle() => ChangeAnim(GlobalStringConfig.ANIM_IDLE);

        public void ChangeAnim(string animName)
        {
            if (animator == null || !animator.isActiveAndEnabled ||
                animator.runtimeAnimatorController == null || string.IsNullOrEmpty(animName))
                return;

            if (currentController != animator.runtimeAnimatorController)
            {
                currentController = animator.runtimeAnimatorController;
                currentAnim = null;
            }

            if (currentAnim == animName) return;

            // Clear pending triggers so the previous state cannot be entered later.
            animator.ResetTrigger(GlobalStringConfig.ANIM_RUN);
            animator.ResetTrigger(GlobalStringConfig.ANIM_IDLE);
            if (!string.IsNullOrEmpty(currentAnim))
                animator.ResetTrigger(currentAnim);

            animator.applyRootMotion = false;
            animator.SetTrigger(animName);
            currentAnim = animName;
        }
    }
}
