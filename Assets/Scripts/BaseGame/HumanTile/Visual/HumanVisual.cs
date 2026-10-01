using UnityEngine;

namespace BusPuzzle3D
{
    [DefaultExecutionOrder(100)]
    public sealed class HumanVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private TileHuman human;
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
            animationRate = 1f;
            hasSamples = false;
            ResetVisualOffset();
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
            ChangeAnim(running ? GlobalStringConfig.ANIM_RUN : GlobalStringConfig.ANIM_IDLE);
            float targetRate = running && movement != null
                ? Mathf.Clamp(movement.ActualSpeed / movement.MaxSpeed, .15f, 1.5f) : 1f;
            animationRate = Mathf.Lerp(animationRate, targetRate,
                1f - Mathf.Exp(-GameSpeed.DeltaTime / Mathf.Max(.01f, animationSpeedSmooth)));
            // Keep blend timing stable; synchronize the run cycle once the blend finishes.
            animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier
                * (animator.IsInTransition(0) ? 1f : animationRate);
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
            animator.ResetTrigger(GlobalStringConfig.ANIM_RUN);
            animator.ResetTrigger(GlobalStringConfig.ANIM_IDLE);
            if (currentAnim == null) animator.Play(animName, 0, 0f);
            else animator.CrossFadeInFixedTime(animName, animationBlendDuration, 0, 0f);
            currentAnim = animName;
        }
    }
}
