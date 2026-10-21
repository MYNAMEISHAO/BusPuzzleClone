using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanVisual : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker BakedMarker = new Unity.Profiling.ProfilerMarker("Human.Visual.BakedAnimation");
        private static readonly Unity.Profiling.ProfilerMarker ShadowMarker = new Unity.Profiling.ProfilerMarker("Human.Visual.BoardingShadow");
#endif
        private enum VisualState
        {
            None,
            Idle,
            Run,
            Boarding
        }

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

#if UNITY_EDITOR
        [ContextMenu("Enable Animator Preview (Edit Mode)")]
        private void EnableAnimatorPreview()
        {
            if (Application.isPlaying || UnityEditor.AnimationMode.InAnimationMode()) return;
            if (animator != null) SetPreviewEnabled(animator, true);
            if (sourceRenderer != null) SetPreviewEnabled(sourceRenderer, true);
            if (bakedRenderer != null) SetPreviewEnabled(bakedRenderer, false);
        }

        [ContextMenu("Validate Baked Animation Profile")]
        private void ValidateBakedProfile()
        {
            if (animationProfile == null) { Debug.LogError("Assign Animation Profile on HumanVisual.", this); return; }
            if (!animationProfile.ValidateFor(bakedAnimation, out string error)) Debug.LogError(error, this);
            else Debug.Log("Baked animation profile is valid.", this);
        }

        private static void SetPreviewEnabled(Component component, bool enabled)
        {
            UnityEditor.Undo.RecordObject(component, "Enable Human Animator Preview");
            if (component is Behaviour behaviour) behaviour.enabled = enabled;
            else if (component is Renderer renderer) renderer.enabled = enabled;
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            UnityEditor.EditorUtility.SetDirty(component);
        }
#endif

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
        private VisualState currentState;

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

        private void Awake()
        {
            if (human == null)
                human = GetComponentInParent<TileHuman>();

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (human != null)
                movement = human.GetComponent<HumanLocalMovement>();

            if (idleFloatPivot != null)
            {
                pivotBaseLocalPosition = idleFloatPivot.localPosition;
                pivotBaseLocalScale = idleFloatPivot.localScale;
            }

            if (animator != null)
            {
                baseAnimatorSpeed = animator.speed;
                animator.applyRootMotion = false;
            }
            ConfigureBakedMode();
        }
        private float GetRunAnimationRate()
        {
            if (currentState != VisualState.Run ||
                human.IsBoarding ||
                movement == null)
                return 1f;

            // Nhân vật nhỏ có bước chân ngắn hơn.
            Vector3 scale = human.transform.lossyScale;
            float size = Mathf.Max(.01f,
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));

            float referenceSpeed = runAnimationReferenceSpeed * size;

            return Mathf.Clamp(
                movement.ActualSpeed / referenceSpeed,
                0f,
                3f);
        }
        internal void BeginBoardingShadow()
        {
            if (shadowRenderer == null || human == null) return;
            ResetBoardingShadow();
            Transform shadow = shadowRenderer.transform;
            shadowRestPosition = shadow.localPosition;
            shadowRestScale = shadow.localScale;
            shadowGroundY = shadow.position.y;
            shadowStartY = human.transform.position.y;
            shadowWorldOffset = shadow.position - human.transform.position;
            shadowWorldSize = new Vector3(shadow.TransformVector(Vector3.right).magnitude, shadow.TransformVector(Vector3.up).magnitude, shadow.TransformVector(Vector3.forward).magnitude);
            shadowProperties ??= new MaterialPropertyBlock();
            originalShadowProperties ??= new MaterialPropertyBlock();
            shadowRenderer.GetPropertyBlock(originalShadowProperties);
            shadowRenderer.GetPropertyBlock(shadowProperties);
            Material material = shadowRenderer.sharedMaterial;
            shadowBaseColor = shadowProperties.HasColor(ShadowColor) ? shadowProperties.GetColor(ShadowColor)
                : material != null && material.HasProperty(ShadowColor) ? material.GetColor(ShadowColor) : Color.black;
            boardingShadowActive = true;
        }

        internal void UpdateBoardingShadow()
        {
#if ENABLE_PROFILER
            using var profileScope = ShadowMarker.Auto();
#endif
            if (!boardingShadowActive || shadowRenderer == null || human == null) return;
            Transform shadow = shadowRenderer.transform;
            Vector3 position = human.transform.position + shadowWorldOffset;
            position.y = shadowGroundY;
            shadow.position = position;
            float height = Mathf.Max(0f, human.transform.position.y - shadowStartY);
            float blend = Mathf.Clamp01(height / Mathf.Max(.01f, shadowHeightRange));
            float scale = Mathf.Lerp(1f, shadowMaxScale, blend);
            Transform parent = shadow.parent;
            Quaternion rotation = shadow.localRotation;
            Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
            if (parent != null) { x = parent.TransformVector(x); y = parent.TransformVector(y); z = parent.TransformVector(z); }
            shadow.localScale = new Vector3(shadowWorldSize.x * scale / Mathf.Max(.0001f, x.magnitude), shadowWorldSize.y * scale / Mathf.Max(.0001f, y.magnitude), shadowWorldSize.z / Mathf.Max(.0001f, z.magnitude));
            Color color = shadowBaseColor;
            color.a *= Mathf.Lerp(1f, shadowMinOpacity, blend);
            shadowProperties.SetColor(ShadowColor, color);
            shadowRenderer.SetPropertyBlock(shadowProperties);
        }

        internal void ResetBoardingShadow()
        {
            if (!boardingShadowActive) return;
            boardingShadowActive = false;
            if (shadowRenderer == null) return;
            shadowRenderer.transform.localPosition = shadowRestPosition;
            shadowRenderer.transform.localScale = shadowRestScale;
            shadowRenderer.SetPropertyBlock(originalShadowProperties);
        }

        private void ConfigureBakedMode()
        {
            bakedActive = useBakedAnimation && bakedFilter != null && bakedRenderer != null && sourceRenderer != null
                && bakedPlayer.Bind(bakedAnimation, animationProfile, bakedFilter);
            if (bakedRenderer != null) bakedRenderer.enabled = bakedActive;
            if (sourceRenderer != null) sourceRenderer.enabled = !bakedActive;
            if (bakedActive && animator != null) animator.enabled = false;
        }

        private void OnEnable()
        {
            ResetAnimations();
        }

        private void OnDisable()
        {
            bakedPlayer.Reset();
            ResetBoardingShadow();
            HumanUpdateManager.Remove(this);

            ResetFloat();

            if (animator != null)
            {
                // Chuẩn bị cho lần sử dụng tiếp theo từ pool.
                animator.enabled = !bakedActive;
                animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
            }

            currentState = VisualState.None;
            currentController = null;
            appliedSpeed = float.NaN;
        }

        internal void InitializeMovement(HumanLocalMovement value)
        {
            movement = value;
        }

        internal void WakeUpdates()
        {
            HumanUpdateManager.Wake(this);
        }

        public void ResetAnimations()
        {
            ConfigureBakedMode();
            ResetFloat();

            currentState = VisualState.None;
            currentController = null;
            animationRate = 1f;
            appliedSpeed = float.NaN;


            if (bakedActive)
            {
                EnterIdle();
                WakeUpdates();
                return;
            }

            if (animator != null &&
                animator.gameObject.activeInHierarchy &&
                animator.runtimeAnimatorController != null)
            {
                animator.enabled = true;
                animator.Rebind();

                currentController = animator.runtimeAnimatorController;
                EnterIdle();
            }

            WakeUpdates();
        }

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
                currentState = VisualState.None;
                appliedSpeed = float.NaN;
            }

            VisualState desired = human.IsBoarding
                ? (human.PlayBoardingJump ? VisualState.Boarding : VisualState.Run)
                : IsRunning
                    ? VisualState.Run
                    : VisualState.Idle;

            if (currentState != desired)
            {
                if (desired == VisualState.Idle)
                    EnterIdle();
                else
                    EnterAnimatedState(desired);
            }

            float dt = Mathf.Max(0f, GameSpeed.DeltaTime);

            if (currentState == VisualState.Idle)
            {
                TickIdleFloat(dt);
                if (bakedActive) TickBakedAnimation(dt);
                return;
            }

            ReturnFloatToBase(dt);
            TickBoardingSquash();
            if (bakedActive) TickBakedAnimation(dt);
            else TickAnimatorSpeed(dt);
        }

        private HumanAnimationBehavior GetBakedBehavior()
        {
            if (human.IsBoarding) return human.PlayBoardingJump ? HumanAnimationBehavior.FinalBoarding : HumanAnimationBehavior.Boarding;
            return IsRunning ? HumanAnimationBehavior.Run : HumanAnimationBehavior.Idle;
        }

        private void TickBakedAnimation(float dt)
        {
#if ENABLE_PROFILER
            using var profileScope = BakedMarker.Auto();
#endif
            bakedPlayer.SetBehavior(GetBakedBehavior());
            float targetRate = GetRunAnimationRate();
            animationRate = Mathf.Lerp(animationRate, targetRate, 1f - Mathf.Exp(-dt / Mathf.Max(.01f, animationSpeedSmooth)));
            bakedPlayer.Tick(dt, animationRate, human.BoardingJumpProgress);
        }

        private void EnterIdle()
        {
            if (bakedActive)
            {
                if (animator != null) animator.enabled = false;
                bakedPlayer.SetBehavior(HumanAnimationBehavior.Idle);
            }
            else
            {
                animator.enabled = true;
                ResetTriggers();
                animator.speed = baseAnimatorSpeed * GameSpeed.Multiplier;
                animator.Play(GlobalStringConfig.HUMAN_IDLE_STATE, 0, idlePoseNormalizedTime);
                animator.Update(0f);
                animator.enabled = false;
            }

            currentState = VisualState.Idle;
            animationRate = 1f;
            appliedSpeed = float.NaN;

            float minDelay = Mathf.Max(0f, idleStartDelayRange.x);
            float maxDelay = Mathf.Max(minDelay, idleStartDelayRange.y);

            idleDelayRemaining = Random.Range(minDelay, maxDelay);
            floatPhase = 0f;

            ResetFloat();
        }

        private void EnterAnimatedState(VisualState state)
        {
            if (bakedActive)
            {
                currentState = state;
                animationRate = 1f;
                bakedPlayer.SetBehavior(GetBakedBehavior());
                return;
            }
            animator.enabled = true;
            ResetTriggers();

            animationRate = 1f;
            appliedSpeed = float.NaN;
            ApplySpeed(baseAnimatorSpeed * GameSpeed.Multiplier);

            if (state == VisualState.Run)
            {
                animator.CrossFadeInFixedTime(
                    GlobalStringConfig.HUMAN_RUN_STATE,
                    0.1f,
                    0);
            }
            else
            {
                animator.CrossFadeInFixedTime(
                    GlobalStringConfig.HUMAN_JUMP_STATE,
                    0.05f,
                    0);
            }

            currentState = state;
        }

        private void TickIdleFloat(float dt)
        {
            if (idleFloatPivot == null || dt <= 0f)
                return;

            if (idleDelayRemaining > 0f)
            {
                float consumed = Mathf.Min(idleDelayRemaining, dt);
                idleDelayRemaining -= consumed;
                dt -= consumed;

                if (dt <= 0f)
                    return;
            }

            float period = Mathf.Max(0.1f, idleFloatPeriod);

            floatPhase = Mathf.Repeat(
                floatPhase + dt / period,
                1f);

            // 0 → độ cao tối đa → 0.
            // Bắt đầu ở vị trí gốc với vận tốc bằng 0.
            floatOffset = idleFloatHeight * 0.5f *
                (1f - Mathf.Cos(floatPhase * Mathf.PI * 2f));

            ApplyFloatPosition();
        }

        private void ReturnFloatToBase(float dt)
        {
            if (idleFloatPivot == null || floatOffset == 0f)
                return;

            float blend = 1f - Mathf.Exp(
                -dt / Mathf.Max(0.01f, floatReturnSmooth));

            floatOffset = Mathf.Lerp(floatOffset, 0f, blend);

            if (Mathf.Abs(floatOffset) < 0.0001f)
                floatOffset = 0f;

            ApplyFloatPosition();
        }

        private void ApplyFloatPosition()
        {
            idleFloatPivot.localPosition =
                pivotBaseLocalPosition + Vector3.up * floatOffset;
        }

        private void ResetFloat()
        {
            floatOffset = 0f;
            ResetBoardingSquash();

            if (idleFloatPivot != null)
                idleFloatPivot.localPosition = pivotBaseLocalPosition;
        }

        private void TickBoardingSquash()
        {
            if (idleFloatPivot == null) return;
            if (!human.IsBoarding) { ResetBoardingSquash(); return; }
            float pulse = human.BoardingAnticipationWeight;
            if (pulse <= 0f) { ResetBoardingSquash(); return; }
            float amount = pulse * (human.PlayBoardingJump ? finalBoardingSquash : boardingSquash);
            idleFloatPivot.localScale = Vector3.Scale(pivotBaseLocalScale, new Vector3(1f + amount * .3f, 1f - amount, 1f + amount * .3f));
            boardingSquashApplied = true;
        }

        internal void ResetBoardingSquash()
        {
            if (!boardingSquashApplied) return;
            if (idleFloatPivot != null) idleFloatPivot.localScale = pivotBaseLocalScale;
            boardingSquashApplied = false;
        }

        private void TickAnimatorSpeed(float dt)
        {
            if (currentState == VisualState.Boarding)
            {
                // Use the boarding clock for both animation backends, with a slightly longer Jump duration.
                ApplySpeed(0f);
                animator.Play(GlobalStringConfig.HUMAN_JUMP_STATE, 0, human.BoardingJumpProgress);
                return;
            }

            float targetRate = GetRunAnimationRate();

            float blend = 1f - Mathf.Exp(
                -dt / Mathf.Max(0.01f, animationSpeedSmooth));

            animationRate = Mathf.Lerp(
                animationRate,
                targetRate,
                blend);

            float rate = animator.IsInTransition(0)
                ? 1f
                : animationRate;

            ApplySpeed(baseAnimatorSpeed * GameSpeed.Multiplier * rate);
        }

        private void ResetTriggers()
        {
            animator.ResetTrigger(GlobalStringConfig.HUMAN_IDLE_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_RUN_TRIGGER);
            animator.ResetTrigger(GlobalStringConfig.HUMAN_JUMP_TRIGGER);
        }

        private void ApplySpeed(float speed)
        {
            if (appliedSpeed == speed)
                return;

            animator.speed = speed;
            appliedSpeed = speed;
        }
    }
}
