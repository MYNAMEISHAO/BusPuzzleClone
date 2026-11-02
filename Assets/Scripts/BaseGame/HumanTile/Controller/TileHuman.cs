using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker RangeMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.CheckRange");

        private static readonly Unity.Profiling.ProfilerMarker BoardBeginMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Begin");

        private static readonly Unity.Profiling.ProfilerMarker BoardCompleteMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Complete");

#endif
        public int x { get; private set; }

        public int y { get; private set; }

        public int color { get; private set; }

        public bool isClear { get; private set; }

        public bool HasBoarded { get; private set; }

        public bool IsBoarding => CurrentState == JumpState && !JumpState.IsRevealJump;

        public bool PlayBoardingJump { get; private set; }

        internal float BoardingEntrySpeed => movement != null ? movement.ActualSpeed : 0f;

        internal float BoardingApproachSpeed => Mathf.Max(.1f, boardingApproachSpeed);

        internal float BoardingJumpDistance => Mathf.Max(.05f, jumpDistance);

        internal float BoardingSlowdownDistance => Mathf.Max(BoardingJumpDistance, boardingSlowdownDistance);

        internal float BoardingDeceleration => Mathf.Max(.1f, boardingDeceleration);

        internal HumanLocalMovement Movement => movement;
        internal Vector2 BoardingJumpHeights => new Vector2(slowJumpHeight, fastJumpHeight);
        internal Vector2 BoardingFlightDurations => new Vector2(minimumFlightDuration, maximumFlightDuration);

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

        public float BoardingProgress => IsBoarding ? JumpState.Progress : 0f;

        public float BoardingJumpProgress => IsBoarding ? JumpState.FlightProgress : 0f;

        internal float BoardingAnticipationWeight => IsBoarding ? JumpState.AnticipationWeight : 0f;

        public bool CanDispatch => !ObstacleLocked && !isClear && !HasBoarded && !IsBoarding && CurrentState != null && CurrentState.CanDispatch && movement != null;

        internal bool ObstacleLocked { get; private set; }

        internal void SetObstacleLocked(bool locked) => ObstacleLocked = locked;

        public Car TargetCar { get; private set; }

        public TileHumanContainer Owner => owner;

        public IHumanState CurrentState { get; private set; }

        public IdleState IdleState { get; } = new IdleState();

        public RunState RunState { get; } = new RunState();

        public JumpState JumpState { get; } = new JumpState();

        internal float MinBoardingScale => minBoardingScale;

        [Header("References")]
        [SerializeField] private Transform namePoint;

        [SerializeField] private GameObject youCanvasPrefab;

        [SerializeField] private HumanLocalMovement movement;

        [SerializeField] private Renderer[] cachedRenderers;

        private HumanName humanName;

        private HumanVisual humanVisual;

        private TileHumanContainer owner;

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
            humanName.SetRunning(CurrentState != null && CurrentState.ShowsRunningName && !HasBoarded);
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

        internal System.Collections.Generic.IReadOnlyList<Renderer> CachedRenderers
        {
            get { CacheReferences(); return cachedRenderers; }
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
