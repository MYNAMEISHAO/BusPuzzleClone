using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHuman : MonoBehaviour
    {
        public int x { get; private set; }
        public int y { get; private set; }
        public int color { get; private set; }
        public bool isClear { get; private set; }
        public bool HasBoarded { get; private set; }
        public bool IsBoarding { get; private set; }
        public bool PlayBoardingJump { get; private set; }
        public float BoardingProgress => IsBoarding
            ? Mathf.Clamp01(boardingElapsed / Mathf.Max(.01f, boardingDuration)) : 0f;
        public float BoardingJumpProgress => IsBoarding
            ? Mathf.Clamp01(boardingElapsed / Mathf.Max(.01f, boardingDuration + .1f)) : 0f;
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
        private float boardingHeight;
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

        public void OnInit(int gridX, int gridY, int colorIndex, TileHumanContainer humanOwner)
        {
            CancelBoarding(false);
            if (movement != null)
            {
                movement.Shutdown();
            }
            if (humanName != null)
            {
                humanName.SetRunning(false);
            }
            x = gridX;
            y = gridY;
            color = colorIndex;
            owner = humanOwner;
            isClear = color < 0;
            HasBoarded = false;
            IsBoarding = false;
            CurrentState = null;
            TargetCar = null;
            if (isClear)
            {
                gameObject.SetActive(false);
                return;
            }
            CacheReferences();
            foreach (Renderer renderer in cachedRenderers)
            {
                if (renderer == null) continue;
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(color).humanMaterial;
            }
            if (movement == null)
            {
                movement = GetComponent<HumanLocalMovement>();
            }
            if (movement == null)
            {
                movement = gameObject.AddComponent<HumanLocalMovement>();
            }
            enabled = true;
            movement.Initialize(this);
            ChangeState(IdleState);
            if (humanVisual == null) humanVisual = GetComponentInChildren<HumanVisual>(true);
            humanVisual?.InitializeMovement(movement);
            humanVisual?.ResetAnimations();
        }
        public void ResetBeforeDespawn()
        {
            ChangeState(IdleState);
            if (humanVisual != null)
            {
                humanVisual.ResetAnimations();
            }
        }
        public bool CanDispatchTo(Car car)
        {
            // [FLOW FIELD UPDATE]: Dùng TryGetFlowDirection thay vì HasPath của A*
            return CanStartForCar(car) && owner.Pathfinder.TryGetFlowDirection(this, transform.position, car.ApproachPosition, out _);
        }

        private bool CanStartForCar(Car car)
        {
            if (!isActiveAndEnabled) return false;
            if (!CanDispatch) return false;
            if (car == null) return false;
            if (!car.isActiveAndEnabled || car.color != color) return false;
            if (!car.IsParked) return false;
            if (car.AvailableSeats <= 0) return false;
            if (owner == null) return false;
            if (owner.Pathfinder == null) return false;
            if (owner.NavigationGrid == null) return false;
            if (car.magnet == null) return false;
            return true;
        }

        // Only the frozen wave may reuse eligibility. Departures remove walls and
        // cannot invalidate a route; a newly blocked cell requires a fresh check.
        internal bool BeginRunFromWave(Car car, int blockingVersion)
        {
            if (!CanStartForCar(car)) return false;
            if (owner.NavigationGrid.BlockingVersion != blockingVersion &&
                !owner.Pathfinder.TryGetFlowDirection(this, transform.position, car.ApproachPosition, out _)) return false;
            if (!car.TryReserveSeat(this)) return false;
            TargetCar = car;
            isClear = true;
            ChangeState(RunState);
            owner.OnDispatched(this);
            return true;
        }

        public void StartMovement()
        {
            if (movement == null) return;
            if (TargetCar == null) return;
            movement.StartMove(TargetCar);
        }

        public void TickMovement()
        {
            if (IsBoarding) return;
            if (HasBoarded) return;
            if (TargetCar == null) return;
            if (movement == null) return;
            movement.Tick(GameSpeed.FixedDeltaTime);
        }

        public void StopMovement()
        {
            if (movement == null) return;
            movement.Stop();
        }

        public void ChangeState(IHumanState state)
        {
            if (CurrentState == state) return;
            CurrentState?.Exit(this);
            CurrentState = state;
            owner?.UpdateNavigation(this);
            CurrentState?.Enter(this);
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
            if (humanName != null)
            {
                humanName.SetRunning(state == RunState && !HasBoarded);
            }
        }

        private void OnEnable()
        {
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
        }

        internal void ManualFixedUpdate()
        {
            if (IsBoarding)
            {
                TickBoarding(GameSpeed.FixedDeltaTime);
                return;
            }
            CurrentState?.Tick(this);
        }

        public void SetIdleLayer()
        {
            SetHumanLayer(GlobalStringConfig.LAYER_WALL);
        }

        public void SetRunningLayer()
        {
            SetHumanLayer(GlobalStringConfig.LAYER_HUMAN);
        }

        private void SetHumanLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0) return;
            gameObject.layer = layer;
            CacheReferences();
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] == null) continue;

                cachedColliders[i].gameObject.layer = layer;
            }
        }

        public bool BeginBoarding(CarMagnet magnet, float duration, float height)
        {
            if (!isActiveAndEnabled) return false;
            if (HasBoarded) return false;
            if (IsBoarding) return false;
            if (CurrentState != RunState) return false;
            if (magnet == null) return false;
            if (TargetCar == null) return false;
            if (magnet.Owner != TargetCar) return false;
            if (!TargetCar.IsParked) return false;
            if (!TargetCar.HasReservation(this)) return false;
            if (movement != null)
            {
                movement.Stop();
            }
            PlayBoardingJump = TargetCar.IsLastToStartBoarding(this);
            IsBoarding = true;
            ChangeState(IdleState);
            boardingMagnet = magnet;
            boardingStart = transform.position;
            boardingScale = transform.localScale;
            boardingDuration = duration;
            boardingHeight = height;
            boardingElapsed = 0f;
            humanVisual?.BeginBoardingShadow();
            CacheReferences();
            boardingColliders = cachedColliders;
            colliderWasEnabled = new bool[boardingColliders.Length];
            for (int i = 0; i < boardingColliders.Length; i++)
            {
                if (boardingColliders[i] == null) continue;

                colliderWasEnabled[i] = boardingColliders[i].enabled;
                boardingColliders[i].enabled = false;
            }
            return true;
        }

        private void TickBoarding(float deltaTime)
        {
            if (!CanContinueBoarding())
            {
                CancelBoarding();
                return;
            }
            boardingElapsed += deltaTime;
            float duration = Mathf.Max(.01f, boardingDuration);
            float t = Mathf.Clamp01(boardingElapsed / duration);
            float blend = Mathf.SmoothStep(0f, 1f, t);
            Vector3 position = Vector3.Lerp(boardingStart, boardingMagnet.Destination, blend);
            float height = Mathf.Sin(t * Mathf.PI) * boardingHeight;
            transform.position = position + Vector3.up * height;
            transform.localScale = boardingScale * Mathf.Lerp(1f, Mathf.Clamp(minBoardingScale, .01f, 1f), blend);
            humanVisual?.UpdateBoardingShadow();
            if (t < 1f) return;
            CompleteBoarding();
        }

        private bool CanContinueBoarding()
        {
            if (boardingMagnet == null) return false;
            if (!boardingMagnet.isActiveAndEnabled) return false;
            if (TargetCar == null) return false;
            if (!TargetCar.isActiveAndEnabled) return false;
            if (!TargetCar.IsParked) return false;
            if (!TargetCar.HasReservation(this)) return false;
            return true;
        }

        private void CompleteBoarding()
        {
            Car car = TargetCar;
            if (!car.TryBoard(this))
            {
                CancelBoarding();
                return;
            }
            HasBoarded = true;
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            owner?.UpdateNavigation(this);
            if (owner != null)
            {
                owner.OnBoarded(this);
            }
            TargetCar = null;
            if (movement != null)
            {
                movement.Shutdown();
            }
            SimplePool.DeSpawn(gameObject);
            if (Level.Instance != null)
            {
                Level.Instance.TriggerDispatchCheck();
            }
        }

        private void CancelBoarding(bool resumeMovement = true)
        {
            bool wasBoarding = IsBoarding;
            if (wasBoarding)
            {
                transform.position = boardingStart;
            }
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            if (!wasBoarding) return;
            if (resumeMovement && CanResumeMovement()) ChangeState(RunState);
            else owner?.UpdateNavigation(this);
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
        }

        private bool CanResumeMovement()
        {
            if (movement == null) return false;
            if (TargetCar == null) return false;
            if (!TargetCar.isActiveAndEnabled) return false;
            if (!TargetCar.IsParked) return false;
            if (!TargetCar.HasReservation(this)) return false;
            return true;
        }

        private void RestoreBoardingBody()
        {
            PlayBoardingJump = false;
            humanVisual?.ResetBoardingShadow();
            if (boardingColliders == null) return;
            transform.localScale = boardingScale;
            for (int i = 0; i < boardingColliders.Length; i++)
            {
                if (boardingColliders[i] == null) continue;
                boardingColliders[i].enabled = colliderWasEnabled[i];
            }
            boardingColliders = null;
            colliderWasEnabled = null;
        }

        private void OnDisable()
        {
            HumanUpdateManager.Remove(this);
            CancelBoarding(false);
            if (movement != null)
            {
                movement.Shutdown();
            }
            if (TargetCar != null)
            {
                TargetCar.CancelReservation(this);
            }
            if (owner != null)
            {
                owner.OnHumanDisabled(this);
            }
            TargetCar = null;
            CurrentState = null;
            humanVisual?.WakeUpdates();
        }

#if UNITY_EDITOR
        public void SetEditorPreview(int gridX, int gridY, int colorIndex)
        {
            x = gridX;
            y = gridY;
            color = colorIndex;
            isClear = false;

            CacheReferences();

            foreach (Renderer renderer in cachedRenderers)
            {
                if (renderer == null) continue;

                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(colorIndex).humanMaterial;
            }
        }
#endif
    }
}
