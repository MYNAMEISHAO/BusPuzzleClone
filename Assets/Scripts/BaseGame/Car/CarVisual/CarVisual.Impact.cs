using UnityEngine;
public partial class CarVisual : MonoBehaviour
{
    public void Block()
    {
        // Pending impact also covers repeated clicks before Animator evaluates the new state.
        if (!CanAnimate() || !CanAcceptClick()) return;
        scaleParkingSway = false;
        brakeRequested = false;
        brakeInputLocked = false;
        targetLean = 0f;
        ResetTriggers();
        var line = ownerCar != null ? ownerCar.Line : null;
        int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
        blockImpactTarget = index > 0 ? line.Cars[index - 1] : null;
        blockImpactPending = index >= 0;
        carMovement?.BeginBlockMovement();
        samplingBlockMovement = true;
        blockInputLocked = true;
        blockMovedAway = false;
        blockStartFrame = Time.frameCount;
        carAnimator.Play(BlockHash, 0, 0f);
    }

    // Called by the Block clip's Animation Event on this Animator GameObject.
    public void OnBlockImpact()
    {
        if (!blockImpactPending || !CanAnimate() || ownerCar == null) return;
        blockImpactPending = false;
        // Animation Events run before LateUpdate: place the root before spawning VFX.
        if (samplingBlockMovement)
            carMovement?.ApplyBlockMovement(carAnimator.GetFloat(MoveCurveHash) * distanceMultiplier);
        var line = ownerCar.Line;
        int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
        if (distanceMultiplier > 0f && index > 0 && blockImpactTarget != null
            && blockImpactTarget.isActiveAndEnabled && blockImpactTarget.Line == line
            && line.Cars[index - 1] == blockImpactTarget)
        {
            blockImpactTarget.Visual?.BrakeOnRearImpact();
            ownerCar.PlayLockBrake();
            EffectManager.Instance.PlayCarHit(ownerCar.HitPoint);
            AudioManager.Instance.PlayCarCrash();
        }
        else if (index == 0 && blockImpactTarget == null)
        {
            ownerCar.PlayLockBrake();
            EffectManager.Instance.PlayCarHit(ownerCar.HitPoint);
            AudioManager.Instance.PlayCarCrash();
        }
        blockImpactTarget = null;
    }

    private void BrakeOnRearImpact()
    {
        if (!CanAnimate() || blockImpactPending || IsBlocking) return;
        AnimatorStateInfo current = carAnimator.GetCurrentAnimatorStateInfo(0);
        if (!current.IsName(GlobalStringConfig.ANIM_IDLE)
            && current.shortNameHash != GlobalStringConfig.ANIM_BRAKE_HASH) return;
        if (carAnimator.IsInTransition(0))
        {
            AnimatorStateInfo next = carAnimator.GetNextAnimatorStateInfo(0);
            if (!next.IsName(GlobalStringConfig.ANIM_IDLE)
                && next.shortNameHash != GlobalStringConfig.ANIM_BRAKE_HASH) return;
        }
        scaleParkingSway = false;
        brakeRequested = false;
        brakeInputLocked = false;
        ResetTriggers();
        // Each rear impact restarts Brake, even during Brake or its exit blend.
        carAnimator.Play(GlobalStringConfig.ANIM_BRAKE_HASH, 0, 0f);
        ownerCar?.PlayLockBrake();
    }

    public void Brake()
    {
        if (!CanAnimate() || !CanAcceptClick()) return;
        scaleParkingSway = false;
        brakeRequested = true;
        brakeInputLocked = true;
        IsReadyToLeave = false;
        ResetTriggers();
        // Restart even while Brake is still playing or blending out.
        carAnimator.Play(GlobalStringConfig.ANIM_BRAKE_HASH, 0, 0f);
    }

    public void OnBrakeInputUnlocked()
    {
        brakeInputLocked = false;
    }

    // Animation Event on Brake at 0.25 seconds.
    public void ReverseBrake()
    {
        if (!CanAnimate()) return;

        scaleParkingSway = false;
        brakeRequested = true;
        brakeInputLocked = true;

        IsReadyToLeave = false; // Reset cờ chờ

        ResetTriggers();
        // Gọi thẳng state anim mới, Animator sẽ tự lo phần ngóc đầu xe
        carAnimator.Play(GlobalStringConfig.ANIM_BRAKE_REVERSE_HASH, 0, 0f);
    }

    public void OnReadyToLeave()
    {
        IsReadyToLeave = true;
    }

}
