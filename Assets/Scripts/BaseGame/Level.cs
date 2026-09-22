using System.Collections;
using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BusPuzzle3D
{
    [DefaultExecutionOrder(10000)]
    public class Level : MonoBehaviour
    {
        // Singleton để gọi sự kiện từ các script khác (như Car)
        public static Level Instance { get; private set; }

        readonly List<TileHuman> candidates = new List<TileHuman>();
        [field: SerializeField] public TileHumanContainer Humans { get; private set; }
        [field: SerializeField] public CarLineContainer CarLines { get; private set; }
        [field: SerializeField] public WaitSlotContainer WaitSlots { get; private set; }

        [SerializeField] private LevelNavMesh navigation;
        bool initialized;
        public string Message { get; private set; } = "Select a front car";
        public int Size { get; private set; }
        Camera view;
        private Coroutine dispatchCoroutine;
        private void Awake()
        {
            Instance = this;
        }
        public void OnInit(LevelData data)
        {
            StopDispatch();
            initialized = false;
            if (Humans == null || CarLines == null || WaitSlots == null) throw new System.InvalidOperationException("Level needs authored containers.");
            Size = data.size;
            Message = "Select a front car";
            candidates.Clear();

            // 1 & 2. Tắt Agent/Obstacle cũ (xử lý ngầm trong ClearHumans) và dọn level
            Humans.ClearHumans();
            WaitSlots.OnInit(data.maxSlot);
            CarLines.ClearLines();

            // 3. Gỡ dữ liệu NavMesh cũ
            if (navigation == null) navigation = GetComponent<LevelNavMesh>();
            if (navigation == null) navigation = gameObject.AddComponent<LevelNavMesh>();
            navigation.Release();

            // 4. Load dữ liệu mới, spawn người và xe (Human lúc này Agent/Obstacle đều ĐANG TẮT)
            Humans.OnInit(data);
            foreach (var d in data.lines)
            {
                if (d.cars.Length == 0) continue;
                CarLine line = SimplePool.Spawn<CarLine>(GlobalPrefabConfig.Instance.CarLinePrefab, CarLines.transform.position, null);
                line.OnInit(d);
                CarLines.Add(line);
            }

            // 5. Build NavMesh trống cho level mới dựa trên tọa độ grid
            navigation.Build(this);

            // 6. Chờ 1 frame để tọa độ Transform đồng bộ, sau đó bật Carving cho toàn bộ Human
            StartCoroutine(DelayEnableCarvingRoutine());

            view = Camera.main;
            initialized = true;
        }
        private IEnumerator DelayEnableCarvingRoutine()
        {
            yield return null; // Đồng bộ Transform vật lý
            foreach (var human in Humans.Grid)
            {
                if (human != null && human.gameObject.activeInHierarchy)
                {
                    human.EnableObstacleAfterBake();
                }
            }
        }
        private void SetHumanObstacles(bool value)
        {
            foreach (var human in Humans.Grid)
            {
                if (human == null || !human.gameObject.activeInHierarchy)
                    continue;

                var obstacle = human.GetComponent<UnityEngine.AI.NavMeshObstacle>();

                if (obstacle != null)
                    obstacle.enabled = value;
            }
        }

        private IEnumerator EnableHumanObstaclesNextFrame()
        {
            // Cho Unity/NavMesh hoàn tất registration của NavMeshData cũ/mới.
            yield return null;

            SetHumanObstacles(true);
        }
        void Update()
        {
            if (!initialized || !GameManager.Instance.IsState(GameState.Play) || view == null) return;
            Vector2 pos;
            bool clicked;
#if ENABLE_INPUT_SYSTEM
            clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            pos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                clicked = true;
                pos = Touchscreen.current.primaryTouch.position.ReadValue();
            }
#else
            clicked = Input.GetMouseButtonDown(0); 
            pos = Input.mousePosition;
#endif
            if (!clicked) return;
            if (Physics.Raycast(view.ScreenPointToRay(pos), out var hit, 500))
            {
                foreach (var line in CarLines.Lines)
                    foreach (var car in line.Cars)
                        if (car.OwnsCollider(hit.collider)) { TrySelectCar(car); return; }
            }
        }
        public bool TrySelectCar(Car car)
        {
            if (!initialized || !GameManager.Instance.IsState(GameState.Play) || car == null || car.Line == null)
            {
                return false;
            }
            if (!car.isFirstRow)
            {
                Message = "Only the front car can move";
                car.RejectMove();
                return true;
            }
            var slot = WaitSlots.GetFree();
            if (slot == null)
            {
                Message = "Waiting area is full";
                return false;
            }
            var line = car.Line;
            if (!line.RemoveFront(car))
            {                
                return false;
            }
            slot.Take(car);
            CarLines.RemoveEmpty();
            Message = "Collecting matching humans";
            return true;
        }
        public void TriggerDispatchCheck()
        {
            if (!initialized || Humans == null || !GameManager.Instance.IsState(GameState.Play))
                return;
            if (dispatchCoroutine == null)
            {
                dispatchCoroutine = StartCoroutine(DispatchRoutine());
            }
        }

        private IEnumerator DispatchRoutine()
        {
            yield return null;
            bool dispatchedInThisLoop;
            List<KeyValuePair<TileHuman, Car>> currentWave = new List<KeyValuePair<TileHuman, Car>>();
            do
            {
                dispatchedInThisLoop = false;
                currentWave.Clear();
                Humans.CollectEligible(candidates);
                foreach (var slot in WaitSlots.Slots)
                {
                    var car = slot.Car;
                    if (car == null || !car.IsParked || car.AvailableSeats <= 0) continue;
                    int seatsToFill = car.AvailableSeats;
                    foreach (var human in candidates)
                    {
                        if (seatsToFill <= 0) break; 
                        if (human.color != car.color) continue; 

                        bool alreadyInWave = false;
                        foreach (var pair in currentWave)
                        {
                            if (pair.Key == human) { alreadyInWave = true; break; }
                        }
                        if (alreadyInWave) continue;
                        if (human.IsSurroundClearForRoute())
                        {
                            currentWave.Add(new KeyValuePair<TileHuman, Car>(human, car));
                            seatsToFill--;
                        }
                    }
                }
                if (currentWave.Count > 0)
                {
                    foreach (var pair in currentWave)
                    {
                        TileHuman human = pair.Key;
                        Car targetCar = pair.Value;
                        if (human.BeginRun(targetCar))
                        {
                            Humans.OnDispatched();
                            dispatchedInThisLoop = true;
                        }
                    }
                    yield return new WaitForSeconds(0.4f);
                }

            } while (dispatchedInThisLoop);
            dispatchCoroutine = null;
            CheckGameState();
        }

        private void CheckGameState()
        {
            if (!initialized || !GameManager.Instance.IsState(GameState.Play)) return;
            if (Humans.Remaining == 0 && WaitSlots.IsEmpty && CarLines.Lines.Count == 0)
            {
                GameManager.Instance.WinGame();
            }
            else if (Humans.RunningCount == 0 && WaitSlots.GetFree() == null && WaitSlots.Slots.TrueForAll(s => s.Car == null || s.Car.IsParked))
            {
                GameManager.Instance.LoseGame();
                Message = "JAM - no matching human has an exit";
            }
            else if (Humans.RunningCount > 0)
            {
                Message = Humans.RunningCount + " humans running to reserved seats";
            }
        }
        // =========================================================================
        public void ClearLevel()
        {
            StopDispatch();
            initialized = false;
            Humans?.ClearHumans();
            CarLines?.ClearLines();
            WaitSlots?.OnInit();
            navigation?.Release();
        }

        void StopDispatch()
        {
            if (dispatchCoroutine != null) StopCoroutine(dispatchCoroutine);
            dispatchCoroutine = null;
        }

        void OnDisable() { StopDispatch(); initialized = false; }

        public void StopGameplay()
        {
            StopDispatch();
            Humans?.StopAllRunningHumans();
        }
    }
}

