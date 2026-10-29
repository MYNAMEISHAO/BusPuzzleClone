using UnityEngine;
public partial class CarVisual : MonoBehaviour
{
    public void Shake(bool fromLeft)
    {
        if (!CanAnimate() || ownerCar == null || ownerCar.Line == null) return;
        // Finish any Block displacement before its animation is interrupted.
        carMovement?.EndBlockMovement();
        samplingBlockMovement = blockInputLocked = blockMovedAway = false;
        brakeRequested = brakeInputLocked = false;
        scaleParkingSway = false;
        targetLean = 0f;
        ResetTriggers();
        carAnimator.SetBool(GlobalStringConfig.ANIM_BOOL_SHAKE_LEFT_HASH, fromLeft);
        carAnimator.SetTrigger(GlobalStringConfig.ANIM_SHAKE_HASH);
    }

    public void Rumbling()
    {
        if (!CanAnimate()) return;
        scaleParkingSway = false;
        brakeRequested = false;
        brakeInputLocked = false;
        ResetTriggers();
        // Restart on every boarding event, including while Rumbling is already playing.
        carAnimator.Play(GlobalStringConfig.ANIM_RUMBLING_HASH, 0, 0f);
    }

    public void BeginParkingApproach()
    {
        StopBlockForMovement();
        lastTurnLean = 0f;
        peakParkingTurnSpeed = 0f;
        trackingParkingTurn = true;
        scaleParkingSway = false;
    }

    public void StopBlockForMovement()
    {
        bool leavingBlock = IsBlocking;
        samplingBlockMovement = false;
        blockInputLocked = false;
        if (leavingBlock && CanAnimate())
        {
            ResetTriggers();
            carAnimator.CrossFadeInFixedTime(GlobalStringConfig.ANIM_IDLE, .15f, 0, 0f);
            if (leanPivot != null) leanPivot.localPosition = Vector3.zero;
        }
    }

    public void UpdateTurnLean(float yawDelta, bool driving)
    {
        float turnSpeed = driving && GameSpeed.DeltaTime > .00001f
            ? Mathf.Abs(yawDelta) / GameSpeed.DeltaTime : 0f;
        if (trackingParkingTurn) peakParkingTurnSpeed = Mathf.Max(peakParkingTurnSpeed, turnSpeed);
        targetLean = 0f;
        if (!driving || Mathf.Abs(yawDelta) <= .01f) return;
        targetLean = Mathf.Sign(yawDelta) * baseTurnLeanAngle * GetSwingMultiplier(turnSpeed).z;
        // Preserve the turn side even if this tier disables Z tilt.
        lastTurnLean = targetLean != 0f ? targetLean : Mathf.Sign(yawDelta);
    }

    private Vector3 GetSwingMultiplier(float turnSpeed)
    {
        float smallLimit = Mathf.Max(0f, smallSwingAngle);
        float normalLimit = Mathf.Max(smallLimit, normalSwingAngle);
        turnSpeed = Mathf.Clamp(turnSpeed, 0f, Mathf.Max(normalLimit, bigSwingAngle));
        return turnSpeed < smallLimit ? smallSwingParkingMultiplier
            : turnSpeed < normalLimit ? normalSwingParkingMultiplier : bigSwingParkingMultiplier;
    }

    public void Parking()
    {
        ownerCar?.PlayLockBrake();
        trackingParkingTurn = false;
        selectedParkingMultiplier = GetSwingMultiplier(peakParkingTurnSpeed);
        scaleParkingSway = true;
        targetLean = 0f;
        if (!CanAnimate()) return;
        brakeRequested = false;
        brakeInputLocked = false;
        ResetTriggers();
        // Positive Z leans left -> Parking; negative Z leans right -> ParkingReverse.
        carAnimator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, lastTurnLean < 0f);
        carAnimator.SetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }

}
