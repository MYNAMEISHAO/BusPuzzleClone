using UnityEngine;

namespace BusPuzzle3D
{
    public class TileHuman : MonoBehaviour
    {
        public int x { get; private set; }
        public int y { get; private set; }
        public int color { get; private set; }
        public int ColorIndex => color;

        // Clear means the cell is logically vacated, including a person already dispatched and running.
        public bool isClear { get; private set; }
        public bool IsReserved => TargetCar != null;
        public bool HasBoarded { get; private set; }
        public int DispatchFrame { get; private set; } = -1;
        public Car TargetCar { get; private set; }
        public IHumanState CurrentState { get; private set; }
        public IdleState IdleState { get; } = new IdleState();
        public RunState RunState { get; } = new RunState();

        [SerializeField] private Transform namePoint;
        [SerializeField] private GameObject youCanvasPrefab;
        private HumanName humanName;
        public bool IsYou => humanName != null;

        public void SelectAsYou()
        {
            if (humanName != null) return;
            if (youCanvasPrefab == null || namePoint == null)
            {
                Debug.LogError("Assign Canvas - You and NamePoint on Human prefab.", this);
                return;
            }
            var canvas = Instantiate(youCanvasPrefab, namePoint, false);
            var names = canvas.GetComponents<HumanName>();
            humanName = names.Length > 0 ? names[0] : canvas.AddComponent<HumanName>();
            humanName.Initialize(namePoint);
            humanName.SetRunning(CurrentState == RunState && !HasBoarded);
        }

        private TileHumanContainer owner;
        [SerializeField] private HumanLocalMovement movement;
        [SerializeField] private Renderer[] cachedRenderers;

        private void CacheReferences()
        {
            if (cachedRenderers == null || cachedRenderers.Length == 0)
                cachedRenderers = ComponentCache.Collect<Renderer>(transform);
        }

        public void OnInit(int x, int y, int color, TileHumanContainer owner)
        {
            this.x = x;
            this.y = y;
            this.color = color;
            this.owner = owner;
            isClear = color < 0;
            gameObject.layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);

            if (isClear) { gameObject.SetActive(false); return; }

            CacheReferences();

            foreach (var renderer in cachedRenderers)
                if (renderer != null) renderer.sharedMaterial = GlobalColorConfig.Instance.Get(color).humanMaterial;

            if (movement == null)
            {
                var motors = GetComponents<HumanLocalMovement>();
                movement = motors.Length > 0 ? motors[0] : gameObject.AddComponent<HumanLocalMovement>();
            }

            HasBoarded = false;
            TargetCar = null;
            DispatchFrame = -1;
            enabled = true;
            movement.Initialize(this, owner.WorldCellDistance);
            ChangeState(IdleState);
        }

        public bool CanDispatch => !isClear && !HasBoarded && CurrentState == IdleState && movement != null;

        public bool BeginRun(Car car)
        {
            if (!CanDispatch || car == null || !car.IsParked || car.AvailableSeats <= 0)
                return false;

            var route = owner.BuildExitRoute(this);
            if (route == null || route.Count == 0)
                return false;
            if (!movement.TrySetRouteAndTarget(route, car))
                return false;
            if (!car.TryReserveSeat(this))
            {
                movement.Stop();
                return false;
            }
            TargetCar = car;
            isClear = true; 
            gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            DispatchFrame = Time.frameCount;
            ChangeState(RunState);
            return true;
        }
        public bool IsFrontClearForRoute()
        {
            if (movement == null) return false;
            var route = owner.BuildExitRoute(this);
            if (route == null || route.Count == 0) return false;
            return movement.IsFrontClear(route[0]);
        }
        public void StopMovement()
        {
            movement?.Stop();
        }

        public void TickMovement()
        {
            if (movement != null && movement.MoveTowards(Time.fixedDeltaTime))
            {
                Arrive();
            }
        }

        public void ChangeState(IHumanState state)
        {
            if (CurrentState == state) return;

            CurrentState?.Exit(this);
            CurrentState = state;
            CurrentState?.Enter(this);

            if (humanName != null) humanName.SetRunning(state == RunState && !HasBoarded);
        }

        void FixedUpdate()
        {
            CurrentState?.Tick(this);
        }

        public void Arrive()
        {
            if (HasBoarded || TargetCar == null) return;

            HasBoarded = true;
            var car = TargetCar;

            ChangeState(IdleState);
            owner.OnBoarded();
            car.Board(this);
            gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        public void SetEditorPreview(int gridX, int gridY, int colorIndex)
        {
            x = gridX;
            y = gridY;
            color = colorIndex;
            isClear = false;

            CacheReferences();
            foreach (var renderer in cachedRenderers)
            {
                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(colorIndex).humanMaterial;
            }
        }
#endif
    }
}
