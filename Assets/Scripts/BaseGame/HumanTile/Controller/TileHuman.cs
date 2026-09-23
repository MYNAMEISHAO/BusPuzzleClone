using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHuman : MonoBehaviour
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right,
            Vector2Int.up
        };

        public int x { get; private set; }
        public int y { get; private set; }
        public int color { get; private set; }
        public int ColorIndex => color;
        public bool isClear { get; private set; }
        public bool IsReserved => TargetCar != null;
        public bool HasBoarded { get; private set; }
        public bool IsBoarding { get; private set; }
        public bool IsYou => humanName != null;
        public bool CanDispatch => !isClear && !HasBoarded && !IsBoarding && CurrentState == IdleState && movement != null;
        public int DispatchFrame { get; private set; } = -1;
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
        private TileHumanContainer owner;
        private CarMagnet boardingMagnet;
        private Vector3 boardingStart;
        private Vector3 boardingScale;
        private float boardingDuration;
        private float boardingHeight;
        private float boardingElapsed;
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
            if (cachedRenderers == null || cachedRenderers.Length == 0) cachedRenderers = ComponentCache.Collect<Renderer>(transform);
        }

        public void OnInit(int gridX, int gridY, int colorIndex, TileHumanContainer humanOwner)
        {
            CancelBoarding(false);
            if (movement != null) movement.Shutdown();
            if (humanName != null) humanName.SetRunning(false);
            x = gridX;
            y = gridY;
            color = colorIndex;
            owner = humanOwner;
            isClear = color < 0;
            HasBoarded = false;
            IsBoarding = false;
            CurrentState = null;
            TargetCar = null;
            DispatchFrame = -1;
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
            if (movement == null) movement = GetComponent<HumanLocalMovement>();
            if (movement == null) movement = gameObject.AddComponent<HumanLocalMovement>();
            enabled = true;
            movement.Initialize(this);
            ChangeState(IdleState);
        }

        public bool CanDispatchTo(Car car)
        {
            if (!CanDispatch) return false;
            if (car == null)
            {
                Debug.Log("Ko có xe");
                return false;
            }
            if (!car.IsParked) return false;
            if (car.AvailableSeats <= 0) return false;
            if (owner == null) return false;
            if (!HasGridExit())
            {
                return false;
            }
            return true;
        }

        public bool BeginRun(Car car)
        {
            if (car == null) return false;
            if (!car.IsParked) return false;
            if (!CanDispatch) return false;

            if (!car.TryReserveSeat(this))
            {
                return false;
            }

            TargetCar = car;
            isClear = true;
            DispatchFrame = Time.frameCount;

            ChangeState(RunState);

            owner.OnDispatched(this);
            owner.NotifyGridChanged();

            return true;
        }
        public void StartMovement()
        {
            if (movement == null) return;
            if (TargetCar == null) return;
            movement.StartMove(TargetCar);
        }

        private bool HasGridExit()
        {
            if (owner == null || owner.Grid == null) return false;
            Vector2Int start = new Vector2Int(x, y);
            if (!owner.IsInside(start)) return false;
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
            queue.Enqueue(start);
            visited.Add(start);
            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector2Int next = current + Directions[i];
                    if (!owner.IsRouteCell(next)) continue;
                    if (visited.Contains(next)) continue;
                    if (!CanUseGridCell(next)) continue;
                    if (!owner.IsInside(next)) return true;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            return false;
        }

        private bool CanUseGridCell(Vector2Int cell)
        {
            if (!owner.IsRouteCell(cell)) return false;
            if (!owner.IsInside(cell)) return true;
            TileHuman occupant = owner.Grid[cell.x, cell.y];
            if (occupant == null) return true;
            if (occupant == this) return true;
            return occupant.isClear;
        }

        public bool IsSurroundClearForRoute()
        {
            if (!CanDispatch) return false;
            return HasGridExit();
        }

        public void StopMovement()
        {
            CancelBoarding(false);
            if (movement != null) movement.Stop();
        }

        public void TickMovement()
        {
            if (IsBoarding) return;
            if (HasBoarded) return;
            if (TargetCar == null) return;
            if (TargetCar.magnet == null) return;
            if (!TargetCar.magnet.IsWithinRange(this)) return;
            TargetCar.magnet.TryAttract(this);
        }

        public void ChangeState(IHumanState state)
        {
            if (CurrentState == state) return;
            if (CurrentState != null) CurrentState.Exit(this);
            CurrentState = state;
            if (CurrentState != null) CurrentState.Enter(this);
            if (humanName != null) humanName.SetRunning(state == RunState && !HasBoarded);
        }

        private void FixedUpdate()
        {
            if (IsBoarding)
            {
                TickBoarding(Time.fixedDeltaTime);
                return;
            }
            if (CurrentState != null) CurrentState.Tick(this);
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
            if (movement != null) movement.SuspendForBoarding();
            ChangeState(IdleState);
            boardingMagnet = magnet;
            boardingStart = transform.position;
            boardingScale = transform.localScale;
            boardingDuration = duration;
            boardingHeight = height;
            boardingElapsed = 0f;
            IsBoarding = true;
            boardingColliders = ComponentCache.Collect<Collider>(transform);
            colliderWasEnabled = new bool[boardingColliders.Length];
            for (int i = 0; i < boardingColliders.Length; i++)
            {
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
            float duration = Mathf.Max(0.01f, boardingDuration);
            float t = Mathf.Clamp01(boardingElapsed / duration);
            float blend = Mathf.SmoothStep(0f, 1f, t);
            Vector3 position = Vector3.Lerp(boardingStart, boardingMagnet.Destination, blend);
            float height = Mathf.Sin(t * Mathf.PI) * boardingHeight;
            transform.position = position + Vector3.up * height;
            transform.localScale = Vector3.Lerp(boardingScale, Vector3.zero, blend);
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
            if (owner != null) owner.OnBoarded(this);
            TargetCar = null;
            if (movement != null) movement.Shutdown();
            SimplePool.DeSpawn(gameObject);
            if (Level.Instance != null) Level.Instance.TriggerDispatchCheck();
        }

        private void CancelBoarding(bool resumeMovement = true)
        {
            bool wasBoarding = IsBoarding;
            if (wasBoarding) transform.position = boardingStart;
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            if (!wasBoarding || !resumeMovement) return;
            if (!CanResumeMovement()) return;
            ChangeState(RunState);
            movement.StartMove(TargetCar);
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
            CancelBoarding(false);
            if (movement != null) movement.Shutdown();
            if (TargetCar != null) TargetCar.CancelReservation(this);
            if (owner != null) owner.OnHumanDisabled(this);
            TargetCar = null;
            CurrentState = null;
        }

        public void Arrive()
        {
            if (TargetCar == null) return;
            if (HasBoarded) return;
            if (IsBoarding) return;
            CarMagnet magnet = TargetCar.magnet;
            if (magnet == null) return;
            if (magnet.IsWithinRange(this)) magnet.TryAttract(this);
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