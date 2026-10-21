using UnityEngine;

[DisallowMultipleComponent]
public partial class CarVisual : MonoBehaviour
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

}
