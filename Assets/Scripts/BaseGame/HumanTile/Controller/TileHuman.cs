using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker RangeMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.CheckRange");

        private static readonly Unity.Profiling.ProfilerMarker BoardBeginMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Begin");

        private static readonly Unity.Profiling.ProfilerMarker BoardTickMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Tick");

        private static readonly Unity.Profiling.ProfilerMarker BoardCompleteMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Complete");

#endif
        public int x { get; private set; }

        public int y { get; private set; }

        public int color { get; private set; }

        public bool isClear { get; private set; }

        public bool HasBoarded { get; private set; }

        public bool IsBoarding { get; private set; }

        public bool PlayBoardingJump { get; private set; }

        internal float BoardingEntrySpeed => movement != null ? movement.ActualSpeed : 0f;

        internal float BoardingApproachSpeed => Mathf.Max(.1f, boardingApproachSpeed);

        internal float BoardingJumpDistance => Mathf.Max(.05f, jumpDistance);

        internal float BoardingSlowdownDistance => Mathf.Max(BoardingJumpDistance, boardingSlowdownDistance);

        internal float BoardingDeceleration => Mathf.Max(.1f, boardingDeceleration);

        // Giữ độ cao thay đổi theo tốc độ, dùng tốc độ tối đa hiện tại làm mốc.
        private float BoardingSpeedBlend => Mathf.Clamp01(BoardingEntrySpeed / Mathf.Max(.1f, movement != null ? movement.MaxSpeed : 1f));

        internal bool IsWithinBoardingRange(CarMagnet magnet)
        {
#if ENABLE_PROFILER
            using var profileScope = RangeMarker.Auto();
#endif
            if (!isActiveAndEnabled || IsBoarding || HasBoarded || magnet == null)
                return false;

            Vector3 delta = transform.position - magnet.transform.position;
            delta.y = 0f;

            float distance = BoardingJumpDistance;
            return delta.sqrMagnitude <= distance * distance;
        }

        public float BoardingProgress => IsBoarding
            ? Mathf.Clamp01(boardingElapsed / Mathf.Max(.01f, boardingDuration)) : 0f;

        public float BoardingJumpProgress => IsBoarding
            ? Mathf.Clamp01((boardingElapsed - boardingAnticipationDuration) / Mathf.Max(.01f, boardingFlightDuration)) : 0f;

        internal float BoardingAnticipationWeight => !IsBoarding || boardingAnticipationDuration <= 0f ? 0f
            : boardingElapsed < boardingAnticipationDuration
                ? Mathf.SmoothStep(0f, 1f, boardingElapsed / boardingAnticipationDuration)
                : 1f - Mathf.SmoothStep(0f, 1f, (boardingElapsed - boardingAnticipationDuration) / Mathf.Min(.1f, boardingFlightDuration * .25f));

        public bool CanDispatch => !isClear && !HasBoarded && !IsBoarding && CurrentState == IdleState && movement != null;

        public Car TargetCar { get; private set; }

        public TileHumanContainer Owner => owner;

        public IHumanState CurrentState { get; private set; }

        public IdleState IdleState { get; } = new IdleState();

        public RunState RunState { get; } = new RunState();

        [Header("References")]
        [SerializeField] private Transform namePoint;

        [SerializeField] private GameObject youCanvasPrefab;

        [SerializeField] private HumanLocalMovement movement;

        [SerializeField] private Renderer[] cachedRenderers;

        private HumanName humanName;

        private HumanVisual humanVisual;

        private TileHumanContainer owner;

        private CarMagnet boardingMagnet;

        private Vector3 boardingStart;

        private Vector3 boardingScale;

        private float boardingDuration;

        private float boardingAnticipationDuration;

        private float boardingFlightDuration;

        private float boardingHeight;

        private float boardingStartSlope;

        [SerializeField, Min(.1f)]
        private float boardingSlowdownDistance = 4f;

        [SerializeField, Min(.05f)]
        private float jumpDistance = 2f;

        [SerializeField, Min(.05f)]
        private float slowJumpHeight = 1f;

        [SerializeField, Min(.05f)]
        private float fastJumpHeight = 1.5f;

        [SerializeField, Min(.1f)]
        private float boardingDeceleration = 4f;

        [SerializeField, Min(.05f)]
        private float minimumFlightDuration = .15f;

        [SerializeField, Min(.05f)]
        private float maximumFlightDuration = .8f;

        [SerializeField, Min(.1f)]
        [Tooltip("Tốc độ mong muốn tối thiểu khi giảm tốc trong vùng tiếp cận xe. ORCA vẫn được phép giảm thấp hơn để tránh va chạm.")]
        private float boardingApproachSpeed = 2f;

        [Tooltip("Minimum size while boarding, relative to the size before jumping. 1 disables shrinking.")]
        [SerializeField, Range(0.01f, 1f)] private float minBoardingScale = .3f;

        private float boardingElapsed;

        private Collider[] cachedColliders;

        private Collider[] boardingColliders;

        private bool[] colliderWasEnabled;

        public void SelectAsYou()
        {
            if (humanName != null) return;
            if (youCanvasPrefab == null || namePoint == null) return;
            GameObject canvas = Instantiate(youCanvasPrefab, namePoint, false);
            HumanName[] names = canvas.GetComponents<HumanName>();
            humanName = names.Length > 0 ? names[0] : canvas.AddComponent<HumanName>();
            humanName.Initialize(namePoint);
            humanName.SetRunning(CurrentState == RunState && !HasBoarded);
        }

        private void CacheReferences()
        {
            if (cachedRenderers == null || cachedRenderers.Length == 0)
            {
                cachedRenderers = ComponentCache.Collect<Renderer>(transform);
            }
            if (cachedColliders == null || cachedColliders.Length == 0)
            {
                cachedColliders = ComponentCache.Collect<Collider>(transform);
            }
        }

        public void ResetBeforeDespawn()
        {
            ChangeState(IdleState);
            if (humanVisual != null)
            {
                humanVisual.ResetAnimations();
            }
        }

    }
}
