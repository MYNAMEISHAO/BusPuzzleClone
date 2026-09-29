using System.Collections;
using TW.Utility.DesignPattern;
using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace BusPuzzle3D
{
    [DefaultExecutionOrder(10000)]
    public class Level : MonoBehaviour
    {
        public static Level Instance { get; private set; }
        [field: SerializeField]
        public TileHumanContainer Humans { get; private set; }
        [field: SerializeField]
        public CarLineContainer CarLines { get; private set; }
        [field: SerializeField]
        public WaitSlotContainer WaitSlots { get; private set; }
        public string Message { get; private set; } = "Select a front car";
        public int Size { get; private set; }
        private bool initialized;
        private Camera view;
        private Coroutine dispatchCoroutine;
        [SerializeField, Min(0f), Tooltip("Delay in game seconds between individual humans leaving for a car.")]
        private float humanDispatchDelay = .02f;
        [SerializeField, Min(.1f), Tooltip("Time budget for dispatch checks per frame in milliseconds; does not limit the number of departing humans.")]
        private float dispatchCheckBudgetMs = 1f;
        private bool dispatchRequested;
        private void Awake()
        {
            Instance = this;
        }
        public void OnInit(LevelData data)
        {
            StopDispatch();
            initialized = false;
            if (Humans == null || CarLines == null || WaitSlots == null)
            {
                throw new System.InvalidOperationException("Level needs authored containers.");
            }
            Size = data.size;
            Message = "Select a front car";
            Humans.ClearHumans();
            WaitSlots.OnInit(data.maxSlot);
            CarLines.ClearLines();
            Humans.OnInit(data);
            foreach (var lineData in data.lines)
            {
                if (lineData.cars.Length == 0)
                {
                    continue;
                }
                CarLine line = SimplePool.Spawn<CarLine>(GlobalPrefabConfig.Instance.CarLinePrefab, CarLines.transform);
                line.OnInit(lineData);
                CarLines.Add(line);
            }
            view = Camera.main;
            initialized = true;
        }
        private void Update()
        {
            if (!initialized)
            {
                return;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return;
            }
            TryAutoParkRemainingCars();
            if (view == null)
            {
                return;
            }
            Vector2 position;
            bool clicked;
#if ENABLE_INPUT_SYSTEM
            clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            position = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                clicked = true;
                position = Touchscreen.current.primaryTouch.position.ReadValue();
            }
#else
            clicked = Input.GetMouseButtonDown(0);
            position = Input.mousePosition;
#endif
            if (!clicked)
            {
                return;
            }
            if (EventSystem.current != null)
            {
                if (EventSystem.current.IsPointerOverGameObject())
                {
                    return; 
                }
                if (Input.touchCount > 0 && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId))
                {
                    return;
                }
            }
            Ray ray = view.ScreenPointToRay(position);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                return;
            }
            foreach (CarLine line in CarLines.Lines)
            {
                foreach (Car car in line.Cars)
                {
                    if (!car.OwnsCollider(hit.collider))
                    {
                        continue;
                    }
                    TrySelectCar(car);
                    return;
                }
            }
        }
        private void TryAutoParkRemainingCars()
        {
            int remainingCars = 0;
            foreach (CarLine line in CarLines.Lines)
            {
                remainingCars += line.Cars.Count;
            }
            if (remainingCars == 0) return;

            int freeSlots = 0;
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                if (!slot.isTaken) freeSlots++;
            }
            if (freeSlots != remainingCars) return;

            GameSpeed.SetDoubleSpeed(true);
            // Selection removes empty lines, so fetch the next front car anew.
            while (CarLines.Lines.Count > 0)
            {
                CarLine line = CarLines.Lines[0];
                if (line.Cars.Count == 0)
                {
                    CarLines.RemoveEmpty();
                    continue;
                }
                if (!TrySelectCar(line.Cars[0])) break;
            }
        }
        public bool TrySelectCar(Car car)
        {
            if (!initialized)
            {
                return false;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return false;
            }
            if (car == null)
            {
                return false;
            }
            if (car.Line == null)
            {
                return false;
            }
            if (!car.isFirstRow)
            {
                Message = "Only the front car can move";
                car.RejectMove();
                return true;
            }
            WaitSlot slot = WaitSlots.GetFree();
            if (slot == null)
            {
                Message = "Waiting area is full";
                car.Visual?.Brake();
                return false;
            }
            CarLine line = car.Line;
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
            if (!isActiveAndEnabled) return;
            if (!gameObject.activeInHierarchy) return;
            if (!initialized) return;
            if (Humans == null) return;
            if (!GameManager.Instance.IsState(GameState.Play)) return;
            if (TryDetectImmediateJam()) return;
            dispatchRequested = true;
            if (dispatchCoroutine != null) return;
            dispatchCoroutine = StartCoroutine(DispatchRoutine());
        }
        private IEnumerator DispatchRoutine()
        {
            // Let StartCoroutine assign its handle before dispatch events can request another scan.
            yield return null;
            double sliceStarted = Time.realtimeSinceStartupAsDouble;
            while (dispatchRequested && initialized && GameManager.Instance.IsState(GameState.Play))
            {
                dispatchRequested = false;
                TileHuman[,] grid = Humans.Grid;
                if (grid == null) break;
                bool restartScan = false;

                // Lowest row first, then leftmost column. Re-evaluate this priority
                // after every departure instead of continuing past newly opened routes.
                for (int y = 0; y < grid.GetLength(1) && !restartScan; y++)
                {
                    for (int x = 0; x < grid.GetLength(0) && !restartScan; x++)
                    {
                        if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                        {
                            dispatchCoroutine = null;
                            yield break;
                        }
                        TileHuman human = grid[x, y];
                        if (human == null || !human.CanDispatch) continue;
                        bool dispatched = false;
                        foreach (WaitSlot slot in WaitSlots.Slots)
                        {
                            if ((Time.realtimeSinceStartupAsDouble - sliceStarted) * 1000d >= Mathf.Max(.1f, dispatchCheckBudgetMs))
                            {
                                yield return null;
                                sliceStarted = Time.realtimeSinceStartupAsDouble;
                                if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                                {
                                    dispatchCoroutine = null;
                                    yield break;
                                }
                                // A route or parked car may have changed while yielding.
                                // Earlier cells must get priority before this candidate.
                                if (dispatchRequested)
                                {
                                    restartScan = true;
                                    break;
                                }
                            }
                            Car car = slot != null ? slot.Car : null;
                            if (!CanSearchCar(car) || human.color != car.color) continue;
                            // BeginRun checks the current route and reserves a seat immediately.
                            if (!human.BeginRun(car)) continue;
                            dispatched = true;
                            break;
                        }
                        if (!dispatched) continue;
                        restartScan = true;
                        dispatchRequested = true;

                        // No batch limit or wave pause: only space out successful departures.
                        float remaining = Mathf.Max(0f, humanDispatchDelay);
                        while (remaining > 0f)
                        {
                            yield return null;
                            if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                            {
                                dispatchCoroutine = null;
                                yield break;
                            }
                            remaining -= GameSpeed.DeltaTime;
                            sliceStarted = Time.realtimeSinceStartupAsDouble;
                        }
                    }
                }
                // Each successful departure starts a new priority scan after its delay.
            }
            dispatchCoroutine = null;
            CheckGameState();
        }

        private static bool CanSearchCar(Car car)
        {
            return car != null && car.isActiveAndEnabled && car.IsParked && car.AvailableSeats > 0;
        }

        private bool TryDetectImmediateJam()
        {
            if (Humans.RunningCount > 0 || Humans.Grid == null || Humans.Pathfinder == null) return false;
            if (WaitSlots == null || WaitSlots.Slots.Count == 0) return false;
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                Car car = slot != null ? slot.Car : null;
                // Do not declare a jam during parking, seat reservation, or departure.
                if (car == null || !car.IsParked || car.Reserved > 0 || car.Remaining <= 0) return false;
                if (car.magnet == null) return false;
            }
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                if (Humans.Pathfinder.HasAnyExit(Humans.Grid, slot.Car.color, slot.Car.ApproachPosition))
                    return false;
            }
            Message = "JAM - no matching human has an exit";
            // LoseGame starts the all-slot blink immediately; only the lose UI is delayed.
            GameManager.Instance.LoseGame();
            return true;
        }

        private void CheckGameState()
        {
            if (!initialized)
            {
                return;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return;
            }
            if (Humans.Remaining == 0 && WaitSlots.IsEmpty && CarLines.Lines.Count == 0)
            {
                GameManager.Instance.WinGame();
                return;
            }
            if (TryDetectImmediateJam()) return;
            if (Humans.RunningCount > 0)
            {
                Message = Humans.RunningCount + " humans running to reserved seats";
            }
        }
        public void ClearLevel()
        {
            StopDispatch();
            initialized = false;
            Humans?.ClearHumans();
            CarLines?.ClearLines();
            WaitSlots?.OnInit();
        }
        private void StopDispatch()
        {
            dispatchRequested = false;
            if (dispatchCoroutine != null)
            {
                StopCoroutine(dispatchCoroutine);
            }
            dispatchCoroutine = null;
        }
        private void OnDisable()
        {
            StopDispatch();
            initialized = false;
        }
        public void StopGameplay()
        {
            StopDispatch();
            Humans?.StopAllRunningHumans();
        }
    }
}
