using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator carAnimator;
    private float baseAnimatorSpeed = 1f;
    private bool brakeRequested;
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
    private int blockStartFrame;
    private BusPuzzle3D.Car ownerCar;
    private BusPuzzle3D.Car blockImpactTarget;
    private bool blockImpactPending;
    // Peak key in the current Block clip (frame 12 at 60 fps).
    private const float BlockImpactTime = 12f / 60f;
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
    public bool IsBlocking => samplingBlockMovement || (CanAnimate() && IsStateActive(BlockHash));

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
                carMovement?.ApplyBlockMovement(carAnimator.GetFloat(MoveCurveHash) * distanceMultiplier);
            else if (Time.frameCount > blockStartFrame)
            {
                samplingBlockMovement = false;
                carMovement?.EndBlockMovement();
                blockImpactPending = false;
                blockImpactTarget = null;
            }
        }
        if (blockImpactPending && CanAnimate())
        {
            AnimatorStateInfo state = carAnimator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == BlockHash && state.normalizedTime * state.length >= BlockImpactTime)
            {
                blockImpactPending = false;
                if (ownerCar != null) EffectManager.Instance.PlayCarHit(ownerCar.HitPoint);
                var line = ownerCar != null ? ownerCar.Line : null;
                int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
                if (distanceMultiplier > 0f && index > 0 && blockImpactTarget != null
                    && blockImpactTarget.isActiveAndEnabled && blockImpactTarget.Line == line
                    && line.Cars[index - 1] == blockImpactTarget)
                {
                    blockImpactTarget.Visual?.BrakeOnRearImpact();
                    AudioManager.Instance.PlayCarCrash();
                }
                else if (index == 0 && blockImpactTarget == null)
                {
                    AudioManager.Instance.PlayCarCrash();
                }
                blockImpactTarget = null;
            }
        }
        if (brakeRequested && CanAnimate() && IsStateActive(GlobalStringConfig.ANIM_BRAKE_HASH)) brakeRequested = false;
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
    public void Rumbling()
    {
        if (!CanAnimate()) return;
        scaleParkingSway = false;
        brakeRequested = false;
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
        ResetTriggers();
        // Positive Z leans left -> Parking; negative Z leans right -> ParkingReverse.
        carAnimator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, lastTurnLean < 0f);
        carAnimator.SetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }
    public void Block()
    {
        // Pending impact also covers repeated clicks before Animator evaluates the new state.
        if (!CanAnimate() || samplingBlockMovement || blockImpactPending || IsStateActive(BlockHash)) return;
        scaleParkingSway = false;
        brakeRequested = false;
        targetLean = 0f;
        ResetTriggers();
        var line = ownerCar != null ? ownerCar.Line : null;
        int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
        blockImpactTarget = index > 0 ? line.Cars[index - 1] : null;
        blockImpactPending = index >= 0;
        carMovement?.BeginBlockMovement();
        samplingBlockMovement = true;
        blockStartFrame = Time.frameCount;
        carAnimator.Play(BlockHash, 0, 0f);
    }

    private void BrakeOnRearImpact()
    {
        if (!CanAnimate() || brakeRequested || blockImpactPending || carAnimator.IsInTransition(0)) return;
        if (!carAnimator.GetCurrentAnimatorStateInfo(0).IsName(GlobalStringConfig.ANIM_IDLE)) return;
        Brake();
    }

    public void Brake()
    {
        if (!CanAnimate() || IsBraking) return;
        scaleParkingSway = false;
        brakeRequested = true;
        ResetTriggers();
        carAnimator.SetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
    }
    public void ResetAnimations()
    {
        samplingBlockMovement = false;
        carMovement?.EndBlockMovement();
        blockImpactPending = false;
        blockImpactTarget = null;
        trackingParkingTurn = scaleParkingSway = false;
        peakParkingTurnSpeed = 0f;
        selectedParkingMultiplier = Vector3.one;
        brakeRequested = false;
        targetLean = currentLean = lastTurnLean = 0f;
        if (leanPivot != null)
        {
            leanPivot.localRotation = Quaternion.identity;
            leanPivot.localPosition = Vector3.zero;
        }
        if (carAnimator == null || carAnimator.runtimeAnimatorController == null) return;
        ResetTriggers();
        carAnimator.SetBool(GlobalStringConfig.ANIM_PARKING_REVERSE_HASH, false);
        if (CanAnimate()) carAnimator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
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
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_RUMBLING_HASH);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
        carAnimator.ResetTrigger(GlobalStringConfig.ANIM_PARKING_HASH);
    }
    private void OnDisable() => ResetAnimations();
}
