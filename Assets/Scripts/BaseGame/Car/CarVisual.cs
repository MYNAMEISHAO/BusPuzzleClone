using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator carAnimator;
    private float baseAnimatorSpeed = 1f;
    private bool brakeRequested;
    private bool brakeInputLocked;
    [UnityEngine.Serialization.FormerlySerializedAs("turnLeanAngle")]
    [Tooltip("Base turn tilt in degrees, multiplied by the Z multiplier of the current Parking swing tier.")]
    [SerializeField, Min(0f)] private float baseTurnLeanAngle = 7f;
    [SerializeField, Min(.1f)] private float turnLeanSpeed = 12f;
    [Header("Block")]
    [Tooltip("Whole-car forward distance = Block MoveCurve value multiplied by this value.")]
    [SerializeField] private float distanceMultiplier = 1f;
    private static readonly int BlockHash = Animator.StringToHash("Block");
    private static readonly int MoveCurveHash = Animator.StringToHash("MoveCurve");
    private BusPuzzle3D.CarLocalMovement carMovement;
    private bool samplingBlockMovement;
    private bool blockInputLocked;
    private bool blockMovedAway;
    private const float BlockReturnTolerance = .001f;
    private int blockStartFrame;
    private BusPuzzle3D.Car ownerCar;
    private BusPuzzle3D.Car blockImpactTarget;
    private bool blockImpactPending;
    [Header("Parking sway")]
    [Tooltip("Small: peak turn speed below this threshold, in degrees per game second.")]
    [SerializeField, Min(0f)] private float smallSwingAngle = 30f;
    [Tooltip("Normal: from Small Swing Angle up to this threshold, in degrees per game second.")]
    [SerializeField, Min(0f)] private float normalSwingAngle = 90f;
    [Tooltip("Big: from Normal Swing Angle to this cap. Higher turn speeds also use Big.")]
    [SerializeField, Min(0f)] private float bigSwingAngle = 120f;
    [Tooltip("X/Y/Z animation multipliers for Small. Zero disables an axis; negative reverses it.")]
    [SerializeField] private Vector3 smallSwingParkingMultiplier = new Vector3(.5f, 0f, 0f);
    [SerializeField] private Vector3 normalSwingParkingMultiplier = Vector3.one;
    [SerializeField] private Vector3 bigSwingParkingMultiplier = new Vector3(1.5f, 1.5f, 1.5f);
    private bool trackingParkingTurn;
    private bool scaleParkingSway;
    private float peakParkingTurnSpeed;
    private Vector3 selectedParkingMultiplier = Vector3.one;
    private Quaternion bodyRestRotation;
    private Transform leanPivot;
    private float targetLean;
    private float currentLean;
    private float lastTurnLean;
    public bool IsBraking => CanAnimate() && (brakeRequested || IsStateActive(GlobalStringConfig.ANIM_BRAKE_HASH));
    public bool IsReadyToLeave { get; private set; } // Biến cờ chờ Animation Event
    public bool IsBlocking => samplingBlockMovement || (CanAnimate() && IsStateActive(BlockHash));
    public bool CanAcceptClick()
    {
        if (CanAnimate() && brakeInputLocked) return false;
        if (!blockInputLocked) return true;
        if (!CanAnimate() || Time.frameCount <= blockStartFrame) return false;
        float curve = carAnimator.GetFloat(MoveCurveHash);
        if (Mathf.Abs(curve) > BlockReturnTolerance)
        {
            blockMovedAway = true;
            return false;
        }
        // The zero at the beginning of Block is not its return to the origin.
        if (!blockMovedAway) return false;
        blockInputLocked = false;
        samplingBlockMovement = false;
        carMovement?.EndBlockMovement();
        return true;
    }

    private void Awake()
    {
        ownerCar = GetComponentInParent<BusPuzzle3D.Car>();
        carMovement = ownerCar != null ? ownerCar.GetComponent<BusPuzzle3D.CarLocalMovement>() : null;
        if (carAnimator == null) carAnimator = GetComponentInChildren<Animator>(true);
        if (carAnimator != null) baseAnimatorSpeed = carAnimator.speed;
        if (carAnimator != null)
        {
            // A separate parent keeps procedural roll independent of animated local rotation.
            Transform body = carAnimator.transform;
            bodyRestRotation = body.localRotation;
            leanPivot = new GameObject("Turn Lean").transform;
            leanPivot.SetParent(body.parent, false);
            leanPivot.SetSiblingIndex(body.GetSiblingIndex());
            body.SetParent(leanPivot, false);
        }
    }
    private void Update()
    {
        if (carAnimator != null) carAnimator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
    }
    private void LateUpdate()
    {
        // Animator has evaluated its curve before LateUpdate. Sample an absolute
        // offset so frame rate cannot accumulate extra displacement.
        if (samplingBlockMovement)
        {
            if (CanAnimate() && IsStateActive(BlockHash))
            {
                float curve = carAnimator.GetFloat(MoveCurveHash);
                carMovement?.ApplyBlockMovement(curve * distanceMultiplier);
                if (Mathf.Abs(curve) > BlockReturnTolerance) blockMovedAway = true;
            }
            else if (Time.frameCount > blockStartFrame)
            {
                samplingBlockMovement = false;
                blockInputLocked = false;
                carMovement?.EndBlockMovement();
                blockImpactPending = false;
                blockImpactTarget = null;
            }
        }
        if (brakeRequested && CanAnimate() && IsStateActive(GlobalStringConfig.ANIM_BRAKE_HASH)) brakeRequested = false;
        // Release the lock if Brake is interrupted before its event.
        if (!IsBraking) brakeInputLocked = false;
        if (leanPivot != null)
        {
            currentLean = Mathf.Lerp(currentLean, targetLean, 1f - Mathf.Exp(-turnLeanSpeed * GameSpeed.DeltaTime));
            leanPivot.localRotation = Quaternion.Euler(0f, 0f, currentLean);
            leanPivot.localPosition = Vector3.zero;
            if (scaleParkingSway && CanAnimate()
                && (IsStateActive(GlobalStringConfig.ANIM_PARKING_HASH)
                    || IsStateActive(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH)))
            {
                // Correct through the parent so Animator's pose is never modified or accumulated.
                Quaternion animatedRotation = carAnimator.transform.localRotation;
                Vector3 tilt = (Quaternion.Inverse(bodyRestRotation) * animatedRotation).eulerAngles;
                Vector3 scaledTilt = Vector3.Scale(new Vector3(
                    Mathf.DeltaAngle(0f, tilt.x),
                    Mathf.DeltaAngle(0f, tilt.y),
                    Mathf.DeltaAngle(0f, tilt.z)), selectedParkingMultiplier);
                Quaternion scaledRotation = bodyRestRotation * Quaternion.Euler(scaledTilt);
                // Replace the remaining driving lean so weak sway really has no Y/Z tilt.
                currentLean = 0f;
                leanPivot.localRotation = scaledRotation * Quaternion.Inverse(animatedRotation);
            }
        }
    }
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
            EffectManager.Instance.PlayCarHit(ownerCar.HitPoint);
            AudioManager.Instance.PlayCarCrash();
        }
        else if (index == 0 && blockImpactTarget == null)
        {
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
