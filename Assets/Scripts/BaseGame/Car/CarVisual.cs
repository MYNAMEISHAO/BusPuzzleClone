using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator animator;
    private bool brakeRequested;

    // Include the pending trigger: Animator may not evaluate it until later this frame.
    public bool IsBraking => CanAnimate() && (brakeRequested || IsBrakeStateActive());

    private bool IsBrakeStateActive()
    {
        int brakeHash = GlobalStringConfig.ANIM_BRAKE_HASH;
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == brakeHash ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == brakeHash);
    }

    private void LateUpdate()
    {
        if (brakeRequested && CanAnimate() && IsBrakeStateActive())
            brakeRequested = false;
    }

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
    }

    public void Rumbling(bool reverse = false)
    {
        if (!CanAnimate()) return;
        brakeRequested = false;
        animator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        animator.SetBool(GlobalStringConfig.ANIM_RUMBLING_REVERSE_HASH, reverse);
        animator.SetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
    }

    public void Brake()
    {
        if (!CanAnimate() || IsBraking) return;
        brakeRequested = true;
        animator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        animator.SetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
    }
    public void Jump()
    {

    }
    private bool CanAnimate()
    {
        return animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
    }

    private void OnDisable()
    {
        brakeRequested = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        animator.SetBool(GlobalStringConfig.ANIM_RUMBLING_REVERSE_HASH, false);
    }
}