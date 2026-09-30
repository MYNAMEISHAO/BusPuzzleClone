using UnityEngine;

[DisallowMultipleComponent]
public class CarVisual : MonoBehaviour
{
    [SerializeField] private Animator carAnimator;
    private float baseAnimatorSpeed = 1f;
    private bool brakeRequested;
    [SerializeField, Range(0f, 15f)] private float turnLeanAngle = 7f;
    [SerializeField, Min(.1f)] private float turnLeanSpeed = 12f;
    [Header("Block")]
    [Tooltip("Multiplier for the Block animation's local Z displacement. 1 keeps the original distance.")]
    [SerializeField] private float distanceMultiplier = 1f;
    private static readonly int BlockHash = Animator.StringToHash("Block");
    private Vector3 bodyRestPosition;
    private BusPuzzle3D.Car ownerCar;
    private BusPuzzle3D.Car blockImpactTarget;
    private bool blockImpactPending;
    // Peak forward displacement in the Block clip (frame 14 at 60 fps).
    private const float BlockImpactTime = 14f / 60f;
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

    private void Awake()
    {
        ownerCar = GetComponentInParent<BusPuzzle3D.Car>();
        if (carAnimator == null) carAnimator = GetComponentInChildren<Animator>(true);
        if (carAnimator != null) baseAnimatorSpeed = carAnimator.speed;
        if (carAnimator != null)
        {
            // A separate parent keeps procedural roll independent of animated local rotation.
            Transform body = carAnimator.transform;
            bodyRestRotation = body.localRotation;
            bodyRestPosition = body.localPosition;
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
        if (blockImpactPending && CanAnimate())
        {
            AnimatorStateInfo state = carAnimator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == BlockHash && state.normalizedTime * state.length >= BlockImpactTime)
            {
                blockImpactPending = false;
                var line = ownerCar != null ? ownerCar.Line : null;
                int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
                if (distanceMultiplier > 0f && index > 0 && blockImpactTarget != null
                    && blockImpactTarget.isActiveAndEnabled && blockImpactTarget.Line == line
                    && line.Cars[index - 1] == blockImpactTarget)
                {
                    blockImpactTarget.Visual?.Brake(true);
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
            if (CanAnimate() && IsStateActive(BlockHash))
            {
                float animatedZ = carAnimator.transform.localPosition.z - bodyRestPosition.z;
                leanPivot.localPosition = leanPivot.localRotation * Vector3.forward * (animatedZ * (distanceMultiplier - 1f));
            }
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
        if (CanAnimate() && IsStateActive(BlockHash))
        {
            ResetTriggers();
            carAnimator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
            if (leanPivot != null) leanPivot.localPosition = Vector3.zero;
        }
        lastTurnLean = 0f;
        peakParkingTurnSpeed = 0f;
        trackingParkingTurn = true;
        scaleParkingSway = false;
    }

    public void UpdateTurnLean(float yawDelta, bool driving)
    {
        if (trackingParkingTurn && driving && GameSpeed.DeltaTime > .00001f)
            peakParkingTurnSpeed = Mathf.Max(peakParkingTurnSpeed, Mathf.Abs(yawDelta) / GameSpeed.DeltaTime);
        targetLean = driving && Mathf.Abs(yawDelta) > .01f ? Mathf.Sign(yawDelta) * turnLeanAngle : 0f;
        if (targetLean != 0f) lastTurnLean = targetLean;
    }

    public void Parking()
    {
        trackingParkingTurn = false;
        float smallLimit = Mathf.Max(0f, smallSwingAngle);
        float normalLimit = Mathf.Max(smallLimit, normalSwingAngle);
        float turnSpeed = Mathf.Min(peakParkingTurnSpeed, Mathf.Max(normalLimit, bigSwingAngle));
        selectedParkingMultiplier = turnSpeed < smallLimit ? smallSwingParkingMultiplier
            : turnSpeed < normalLimit ? normalSwingParkingMultiplier : bigSwingParkingMultiplier;
        string swingLevel = turnSpeed < smallLimit ? "Small" : turnSpeed < normalLimit ? "Normal" : "Big";
        Debug.Log($"[Parking Swing] {name} (ID: {GetInstanceID()}) | {swingLevel} | Peak turn speed: {peakParkingTurnSpeed:F1} deg/s | Multiplier: {selectedParkingMultiplier}", this);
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
        if (!CanAnimate()) return;
        scaleParkingSway = false;
        brakeRequested = false;
        targetLean = 0f;
        ResetTriggers();
        var line = ownerCar != null ? ownerCar.Line : null;
        int index = line != null ? line.Cars.IndexOf(ownerCar) : -1;
        blockImpactTarget = index > 0 ? line.Cars[index - 1] : null;
        blockImpactPending = index >= 0;
        carAnimator.Play(BlockHash, 0, 0f);
    }

    public void Brake(bool restart = false)
    {
        if (!CanAnimate() || (!restart && IsBraking)) return;
        scaleParkingSway = false;
        brakeRequested = true;
        ResetTriggers();
        if (restart) carAnimator.Play(GlobalStringConfig.ANIM_BRAKE_HASH, 0, 0f);
        else carAnimator.SetTrigger(GlobalStringConfig.ANIM_BRAKE_HASH);
    }
    public void ResetAnimations()
    {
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
