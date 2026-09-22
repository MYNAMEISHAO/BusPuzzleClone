using UnityEngine;
using TW.Utility.DesignPattern;

namespace BusPuzzle3D
{
    public class TileHuman : MonoBehaviour
    {
        public int x { get; private set; }
        public int y { get; private set; }
        public int color { get; private set; }
        public int ColorIndex => color;

        public bool isClear { get; private set; }
        public bool IsReserved => TargetCar != null;
        public bool HasBoarded { get; private set; }
        public bool IsBoarding { get; private set; }
        CarMagnet boardingMagnet;
        Vector3 boardingStart, boardingScale;
        float boardingDuration, boardingHeight, boardingElapsed;
        Collider[] boardingColliders;
        bool[] colliderWasEnabled;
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
            if (youCanvasPrefab == null || namePoint == null) return;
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
            CancelBoarding();
            if (humanName != null) humanName.SetRunning(false);

            // Xóa sạch trạng thái di chuyển/NavMesh cũ từ Pool
            if (movement != null) movement.Stop();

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
            CurrentState = null;
            TargetCar = null;
            DispatchFrame = -1;
            enabled = true;

            // Khởi tạo, đảm bảo cả Agent & Obstacle bị TẮT
            movement.Initialize(this);
            ChangeState(IdleState);
        }

        public void EnableObstacleAfterBake()
        {
            if (!isClear && movement != null) movement.SetAsStationaryObstacle();
        }

        public bool CanDispatch => !isClear && !HasBoarded && CurrentState == IdleState && movement != null;

        public bool BeginRun(Car car)
        {
            if (!CanDispatch || car == null || !car.IsParked || car.AvailableSeats <= 0)
                return false;

            if (!car.TryReserveSeat(this))
                return false;

            TargetCar = car;
            isClear = true;
            gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            DispatchFrame = Time.frameCount;
            ChangeState(RunState);

            // Giao việc di chuyển NavMesh (Tắt Obstacle -> Chờ 2 frames -> Bật Agent) cho LocalMovement
            movement.StartNavMeshRun(car.ApproachPosition);
            return true;
        }

        public bool IsSurroundClearForRoute()
        {
            // Tùy chỉnh: Vì NavMeshAgent tự tìm đường, ta có thể mặc định trả về true
            // hoặc giữ logic kiểm tra Grid nếu bạn muốn chúng bị khóa mồm khi không có ô trống
            return true;
        }

        public void StopMovement()
        {
            CancelBoarding();
            movement?.Stop();
        }

        public void TickMovement()
        {
            if (IsBoarding || HasBoarded) return;
            var magnet = TargetCar != null ? TargetCar.magnet : null;
            if (magnet != null && magnet.IsWithinRange(this) && magnet.TryAttract(this)) return;

            // Logic di chuyển đã được xử lý trong Update() của HumanLocalMovement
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
            if (IsBoarding) TickBoarding(Time.fixedDeltaTime);
            else CurrentState?.Tick(this);
        }

        public bool BeginBoarding(CarMagnet magnet, float duration, float height)
        {
            if (!isActiveAndEnabled || HasBoarded || IsBoarding || CurrentState != RunState ||
                magnet == null || TargetCar == null || magnet.Owner != TargetCar ||
                !TargetCar.IsParked || !TargetCar.HasReservation(this)) return false;

            movement?.Stop();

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

        void TickBoarding(float dt)
        {
            if (boardingMagnet == null || !boardingMagnet.isActiveAndEnabled || TargetCar == null ||
                !TargetCar.isActiveAndEnabled || !TargetCar.IsParked || !TargetCar.HasReservation(this))
            {
                CancelBoarding();
                return;
            }
            boardingElapsed += dt;
            float t = Mathf.Clamp01(boardingElapsed / Mathf.Max(.01f, boardingDuration));
            float blend = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(boardingStart, boardingMagnet.Destination, blend)
                + Vector3.up * (Mathf.Sin(t * Mathf.PI) * boardingHeight);
            transform.localScale = Vector3.Lerp(boardingScale, Vector3.zero, blend);
            if (t < 1f) return;

            var car = TargetCar;
            if (!car.TryBoard(this)) { CancelBoarding(); return; }
            HasBoarded = true;
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            owner.OnBoarded(this);
            TargetCar = null;
            SimplePool.DeSpawn(gameObject);

            if (Level.Instance != null) Level.Instance.TriggerDispatchCheck();
        }

        void RestoreBoardingBody()
        {
            if (boardingColliders == null) return;
            transform.localScale = boardingScale;
            for (int i = 0; i < boardingColliders.Length; i++)
                if (boardingColliders[i] != null) boardingColliders[i].enabled = colliderWasEnabled[i];
            boardingColliders = null;
            colliderWasEnabled = null;
        }

        void CancelBoarding()
        {
            if (IsBoarding) transform.position = boardingStart;
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
        }

        void OnDisable()
        {
            CancelBoarding();
            movement?.Stop();
            if (TargetCar != null) TargetCar.CancelReservation(this);
            TargetCar = null;
            CurrentState = null;
        }

        public void Arrive()
        {
            if (TargetCar == null || HasBoarded || IsBoarding) return;
            var magnet = TargetCar.magnet;
            if (magnet != null && magnet.IsWithinRange(this)) magnet.TryAttract(this);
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