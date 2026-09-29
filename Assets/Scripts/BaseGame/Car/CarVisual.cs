using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator animator;
    private float baseAnimatorSpeed = 1f;
    private bool brakeRequested;
    [SerializeField, Range(0f, 15f)] private float turnLeanAngle = 7f;
    [SerializeField, Min(.1f)] private float turnLeanSpeed = 12f;
    private Transform leanPivot;
    private float targetLean;
    private float currentLean;
    private float lastTurnLean;
    public bool IsBraking => CanAnimate() && (brakeRequested || IsStateActive(GlobalStringConfig.ANIM_BRAKE_HASH));

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator != null) baseAnimatorSpeed = animator.speed;
        if (animator != null)
        {
            // A separate parent keeps procedural roll independent of animated local rotation.
            Transform body = animator.transform;
            leanPivot = new GameObject("Turn Lean").transform;
            leanPivot.SetParent(body.parent, false);
            leanPivot.SetSiblingIndex(body.GetSiblingIndex());
            body.SetParent(leanPivot, false);
        }
    }
    private void Update()
    {
        if (animator != null) animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
    }
    private void LateUpdate()
    {
        if (brakeRequested && CanAnimate() && IsStateActive(GlobalStringConfig.ANIM_BRAKE_HASH)) brakeRequested = false;
        if (leanPivot != null)
        {
            currentLean = Mathf.Lerp(currentLean, targetLean, 1f - Mathf.Exp(-turnLeanSpeed * GameSpeed.DeltaTime));
            leanPivot.localRotation = Quaternion.Euler(0f, 0f, currentLean);
        }
    }
    public void Rumbling()
    {
        if (!CanAnimate()) return;
        brakeRequested = false;
        ResetTriggers();
        animator.SetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
    }
    public void BeginParkingApproach()
    {
        lastTurnLean = 0f;
    }

    public void UpdateTurnLean(float yawDelta, bool driving)
    {
        targetLean = driving && Mathf.Abs(yawDelta) > .01f ? Mathf.Sign(yawDelta) * turnLeanAngle : 0f;
        if (targetLean != 0f) lastTurnLean = targetLean;
    }

    public void Parking()
    {
        targetLean = 0f;
        if (!CanAnimate()) return;
        brakeRequested = false;
        ResetTriggers();
        // Positive Z leans left -> Parking; negative Z leans right -> ParkingReverse.
        animator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, lastTurnLean < 0f);
        animator.SetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }
    public void Brake()
    {
        if (!CanAnimate() || IsBraking) return;
        brakeRequested = true;
        ResetTriggers();
        animator.SetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
    }
    public void ResetAnimations()
    {
        brakeRequested = false;
        targetLean = currentLean = lastTurnLean = 0f;
        if (leanPivot != null) leanPivot.localRotation = Quaternion.identity;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        ResetTriggers();
        animator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, false);
        if (CanAnimate()) animator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
    }
    private bool IsStateActive(int hash)
    {
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash
            || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash);
    }
    private bool CanAnimate()
    {
        return isActiveAndEnabled && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
    }
    private void ResetTriggers()
    {
        animator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        animator.ResetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }
    private void OnDisable() => ResetAnimations();
}
