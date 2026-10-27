using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanVisual : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker BakedMarker = new Unity.Profiling.ProfilerMarker("Human.Visual.BakedAnimation");

        private static readonly Unity.Profiling.ProfilerMarker ShadowMarker = new Unity.Profiling.ProfilerMarker("Human.Visual.BoardingShadow");

#endif
        [Header("References")]
        [SerializeField] private Animator animator;

        [SerializeField] private TileHuman human;

        [Header("Baked Mesh Animation")]
        [SerializeField] private bool useBakedAnimation = true;

        [SerializeField] private HumanBakedAnimation bakedAnimation;

        [SerializeField] private MeshFilter bakedFilter;

        [SerializeField] private MeshRenderer bakedRenderer;

        [SerializeField] private SkinnedMeshRenderer sourceRenderer;

        private bool bakedActive;

        [SerializeField] private HumanAnimationProfile animationProfile;

        [Header("Run Animation")]
        [SerializeField, Min(.1f)]
        [Tooltip("Tốc độ di chuyển khớp với clip Run phát ở 1x, khi Human có scale 1.")]
        private float runAnimationReferenceSpeed = 5f;

        private readonly HumanBakedAnimationPlayer bakedPlayer = new HumanBakedAnimationPlayer();

        // Parent của toàn bộ model, nằm phía trên Animator.
        [SerializeField] private Transform idleFloatPivot;

        [Header("Idle Float")]
        [Tooltip("Độ nâng tối đa theo local Y của pivot.")]
        [SerializeField, Min(0f)]
        private float idleFloatHeight = 0.05f;

        [Tooltip("Thời gian một chu kỳ nâng lên rồi hạ xuống.")]
        [SerializeField, Min(0.1f)]
        private float idleFloatPeriod = 1.5f;

        [Tooltip("Thời điểm lấy pose tay chân từ clip Idle.")]
        [SerializeField, Range(0f, 1f)]
        private float idlePoseNormalizedTime = 0f;

        [SerializeField]
        private Vector2 idleStartDelayRange = new Vector2(0f, 1f);

        [Header("Transitions")]
        [Tooltip("Thời gian làm mượt độ cao khi bắt đầu chạy/boarding.")]
        [SerializeField, Min(0.01f)]
        private float floatReturnSmooth = 0.08f;

        [SerializeField, Min(0.01f)]
        private float animationSpeedSmooth = 0.1f;

        [Header("Boarding Anticipation")]
        [SerializeField, Range(0f, .5f)] private float boardingSquash = .08f;

        [SerializeField, Range(0f, .5f)] private float finalBoardingSquash = .22f;

        [Tooltip("Seconds spent standing still and squashing before flight begins.")]
        [SerializeField, Min(0f)] private float boardingAnticipationDuration = .06f;

        [Tooltip("Seconds the final passenger stands still and squashes at the minimum jump distance before jumping.")]
        [SerializeField, Min(0f)] private float finalBoardingAnticipationDuration = .14f;

        internal float GetAnticipationDuration(bool final) => Mathf.Max(0f, final ? finalBoardingAnticipationDuration : boardingAnticipationDuration);

        [Header("Boarding Shadow")]
        [SerializeField] private Renderer shadowRenderer;

        [SerializeField, Min(.01f)] private float shadowHeightRange = 3f;

        [SerializeField, Range(1f, 1.5f)] private float shadowMaxScale = 1.12f;

        [SerializeField, Range(0f, 1f)] private float shadowMinOpacity = .85f;

        private static readonly int ShadowColor = Shader.PropertyToID("_Color");

        private MaterialPropertyBlock shadowProperties, originalShadowProperties;

        private bool boardingShadowActive;

        private Vector3 shadowRestPosition, shadowRestScale, shadowWorldOffset, shadowWorldSize;

        private float shadowGroundY, shadowStartY;

        private Color shadowBaseColor;

        private HumanLocalMovement movement;

        private RuntimeAnimatorController currentController;

        private bool animationNeedsEnter = true;

        private Vector3 pivotBaseLocalPosition;

        private Vector3 pivotBaseLocalScale;

        private bool boardingSquashApplied;

        private float floatOffset;

        private float floatPhase;

        private float idleDelayRemaining;

        private float baseAnimatorSpeed = 1f;

        private float animationRate = 1f;

        private float appliedSpeed = float.NaN;

        private bool IsRunning =>
            human != null &&
            human.enabled &&
            !human.HasBoarded &&
            !human.IsBoarding &&
            human.CurrentState == human.RunState;

        internal void InitializeMovement(HumanLocalMovement value) => movement = value;

        internal void WakeUpdates() => HumanUpdateManager.Wake(this);

        internal void ManualUpdate()
        {
            // Không kiểm tra animator.isActiveAndEnabled ở đây:
            // Animator bị tắt trong Idle là hành vi chủ đích.
            if (human == null ||
                (!bakedActive && (animator == null ||
                !animator.gameObject.activeInHierarchy ||
                animator.runtimeAnimatorController == null)))
            {
                return;
            }

            if (!bakedActive && currentController != animator.runtimeAnimatorController)
            {
                currentController = animator.runtimeAnimatorController;
                animationNeedsEnter = true;
                appliedSpeed = float.NaN;
            }

            if (animationNeedsEnter)
            {
                if (human.CurrentState == null) return;
                ApplyStateAnimation();
            }

            float dt = Mathf.Max(0f, GameSpeed.DeltaTime);

            human.CurrentState?.TickAnimation(this, dt);
        }
        private void ApplyStateAnimation()
        {
            if (human != null && human.CurrentState != null)
            {
                human.CurrentState.EnterAnimation(this);
                animationNeedsEnter = false;
            }
            else
            {
                EnterIdle();
                animationNeedsEnter = true;
            }
        }
        internal void InvalidateAnimation() { animationNeedsEnter = true; WakeUpdates(); }
        internal void TickIdleAnimation(float dt)
        {
            TickIdleFloat(dt);
            if (bakedActive) TickBakedAnimation(dt);
        }
        internal void TickMovingAnimation(float dt)
        {
            ReturnFloatToBase(dt);
            TickBoardingSquash();
            if (bakedActive) TickBakedAnimation(dt);
            else TickAnimatorSpeed(dt);
        }
    }
}
