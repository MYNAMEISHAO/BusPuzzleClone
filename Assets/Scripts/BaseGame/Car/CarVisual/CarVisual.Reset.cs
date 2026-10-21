using UnityEngine;
public partial class CarVisual : MonoBehaviour
{
    public void ResetAnimations()
    {
        IsReadyToLeave = false;
        blockMovedAway = false;
        blockInputLocked = false;
        samplingBlockMovement = false;
        carMovement?.EndBlockMovement();
        blockImpactPending = false;
        blockImpactTarget = null;
        trackingParkingTurn = scaleParkingSway = false;
        peakParkingTurnSpeed = 0f;
        selectedParkingMultiplier = Vector3.one;
        brakeRequested = false;
        brakeInputLocked = false;
        targetLean = currentLean = lastTurnLean = 0f;
        if (leanPivot != null)
        {
            leanPivot.localRotation = Quaternion.identity;
            leanPivot.localPosition = Vector3.zero;
        }
        if (carAnimator == null || carAnimator.runtimeAnimatorController == null) return;
        if (CanAnimate())
        {
            carAnimator.Rebind();
            carAnimator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
        }
        ResetTriggers();
        carAnimator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, false);
        carAnimator.SetBool(GlobalStringConfig.ANIM_BOOL_SHAKE_LEFT_HASH, false);
        if (CanAnimate())
        {
            carAnimator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
            carAnimator.Update(0f);
        }
    }

    private bool IsStateActive(int hash)
    {
        return carAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash
            || (carAnimator.IsInTransition(0) && carAnimator.GetNextAnimatorStateInfo(0).shortNameHash == hash);
    }

    private bool CanAnimate()
    {
        return isActiveAndEnabled && carAnimator != null && carAnimator.isActiveAndEnabled && carAnimator.runtimeAnimatorController != null;
    }

    private void ResetTriggers()
    {
        blockImpactPending = false;
        blockImpactTarget = null;
        carAnimator.ResetTrigger(BlockHash);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_SHAKE_HASH);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }

    private void OnDisable() => ResetAnimations();

}
