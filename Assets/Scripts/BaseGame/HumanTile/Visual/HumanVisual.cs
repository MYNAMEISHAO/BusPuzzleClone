using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanVisual : MonoBehaviour
    {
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
        private float runTime;
        private Mesh displayedMesh;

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
                pivotBaseLocalPosition = idleFloatPivot.localPosition;

            if (animator != null)
            {
                baseAnimatorSpeed = animator.speed;
                animator.applyRootMotion = false;
            }
            ConfigureBakedMode();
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
            bakedActive = useBakedAnimation && bakedAnimation != null && bakedAnimation.IsValid
                && bakedFilter != null && bakedRenderer != null && sourceRenderer != null;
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
            runTime = 0f;
            displayedMesh = null;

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
                return;
            }

            ReturnFloatToBase(dt);
            if (bakedActive) TickBakedAnimation(dt);
            else TickAnimatorSpeed(dt);
        }

        private void ShowMesh(Mesh mesh)
        {
            if (displayedMesh == mesh) return;
            bakedFilter.sharedMesh = mesh;
            displayedMesh = mesh;
        }

        private void TickBakedAnimation(float dt)
        {
            if (currentState == VisualState.Boarding)
            {
                var clip = bakedAnimation.Jump;
                ShowMesh(clip.Frames[clip.FrameAt(human.BoardingJumpProgress)]);
                return;
            }
            float targetRate = !human.IsBoarding && movement != null
                ? Mathf.Clamp(movement.ActualSpeed / Mathf.Max(.1f, movement.MaxSpeed), .15f, 1.5f) : 1f;
            animationRate = Mathf.Lerp(animationRate, targetRate,
                1f - Mathf.Exp(-dt / Mathf.Max(.01f, animationSpeedSmooth)));
            var run = bakedAnimation.Run;
            // GameSpeed is already included in dt. Skip samples on slow frames, never slow the clock.
            runTime = Mathf.Repeat(runTime + dt * animationRate * baseAnimatorSpeed, run.Duration);
            ShowMesh(run.Frames[run.FrameAt(runTime / run.Duration)]);
        }

        private void EnterIdle()
        {
            if (bakedActive)
            {
                if (animator != null) animator.enabled = false;
                ShowMesh(bakedAnimation.Idle);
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
                runTime = 0f;
                var clip = state == VisualState.Run ? bakedAnimation.Run : bakedAnimation.Jump;
                ShowMesh(clip.Frames[0]);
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

            if (idleFloatPivot != null)
                idleFloatPivot.localPosition = pivotBaseLocalPosition;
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

            float targetRate =
                currentState == VisualState.Run && !human.IsBoarding && movement != null
                    ? Mathf.Clamp(
                        movement.ActualSpeed /
                        Mathf.Max(0.1f, movement.MaxSpeed),
                        0.15f,
                        1.5f)
                    : 1f;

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
