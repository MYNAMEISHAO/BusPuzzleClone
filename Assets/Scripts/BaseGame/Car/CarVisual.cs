using System;
using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator animator;
    private float baseAnimatorSpeed = 1f;
    private bool brakeRequested;
    private bool jumpRequested;
    private Action jumpCompleted;

    // Include the pending trigger: Animator may not evaluate it until later this frame.
    public bool IsBraking => CanAnimate() && (brakeRequested || IsBrakeStateActive());
    public bool IsJumping { get; private set; }

    private bool IsBrakeStateActive()
    {
        int brakeHash = GlobalStringConfig.ANIM_BRAKE_HASH;
        return IsStateActive(brakeHash);
    }

    private void Update()
    {
        if (animator != null) animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
    }

    private void LateUpdate()
    {
        if (brakeRequested && CanAnimate() && IsBrakeStateActive()) brakeRequested = false;
        if (!IsJumping) return;
        if (jumpRequested)
        {
            // Give Animator one evaluation before checking the requested state.
            jumpRequested = false;
            return;
        }
        if (CanAnimate() && IsStateActive(GlobalStringConfig.ANIM_JUMP_HASH))
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != GlobalStringConfig.ANIM_JUMP_HASH || state.normalizedTime < 1f || animator.IsInTransition(0)) return;
        }
        IsJumping = false;
        Action completed = jumpCompleted;
        jumpCompleted = null;
        completed?.Invoke();
    }

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator != null) baseAnimatorSpeed = animator.speed;
    }

    public void Rumbling(bool reverse = false)
    {
        if (!CanAnimate() || IsJumping) return;
        brakeRequested = false;
        ResetTriggers();
        animator.SetBool(GlobalStringConfig.ANIM_RUMBLING_REVERSE_HASH, reverse);
        animator.SetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
    }

    public void Brake()
    {
        if (!CanAnimate() || IsBraking || IsJumping) return;
        brakeRequested = true;
        ResetTriggers();
        animator.SetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
    }

    public void Jump()
    {
        Jump(null);
    }

    public void Jump(Action onComplete)
    {
        if (IsJumping)
        {
            jumpCompleted += onComplete;
            return;
        }
        if (!CanAnimate() || !animator.HasState(0, GlobalStringConfig.ANIM_JUMP_HASH))
        {
            onComplete?.Invoke();
            return;
        }
        brakeRequested = false;
        ResetTriggers();
        jumpCompleted = onComplete;
        jumpRequested = true;
        IsJumping = true;
        animator.Play(GlobalStringConfig.ANIM_JUMP_HASH, 0, 0f);
    }

    public void Tilted()
    {
        if (!CanAnimate() || IsJumping || !animator.HasState(0, GlobalStringConfig.ANIM_TILTED_HASH)) return;
        brakeRequested = false;
        ResetTriggers();
        // Restart immediately, even if the previous human's Tilted is still playing.
        animator.Play(GlobalStringConfig.ANIM_TILTED_HASH, 0, 0f);
    }

    public void ResetAnimations()
    {
        brakeRequested = false;
        jumpRequested = false;
        IsJumping = false;
        jumpCompleted = null;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        ResetTriggers();
        animator.SetBool(GlobalStringConfig.ANIM_RUMBLING_REVERSE_HASH, false);
        if (CanAnimate()) animator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
    }

    private bool IsStateActive(int hash)
    {
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash);
    }

    private bool CanAnimate()
    {
        return isActiveAndEnabled && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
    }

    private void ResetTriggers()
    {
        animator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_JUMP_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_TILTED_HASH);
    }

    private void OnDisable()
    {
        ResetAnimations();
    }
}
