using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace BusPuzzle3D
{
    [RequireComponent(typeof(LevelScreenLayout))]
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
        [field: SerializeField]
        public CarContainer Cars { get; private set; }
        private bool initialized;
        private Camera view;
        private CancellationTokenSource dispatchCancellation;
        [SerializeField, Min(0f), Tooltip("Delay in game seconds between dispatch waves.")]
        private float dispatchWaveDelay = .1f;
        [SerializeField, Min(0f), Tooltip("Target game seconds from the first dispatch group to the last in a wave. The per-frame cap takes priority.")]
        private float timeToDispatchAWave = .2f;
        [SerializeField, Min(1), Tooltip("Maximum dispatch attempts in one frame. Larger waves are spread across frames without changing their order.")]
        private int maxHumanDispatchInFrame = 5;
        private bool dispatchRequested;
        private readonly List<KeyValuePair<TileHuman, Car>> dispatchWave = new List<KeyValuePair<TileHuman, Car>>();
        private readonly Dictionary<Car, int> dispatchSeats = new Dictionary<Car, int>();
        private readonly List<Car> allCars = new List<Car>();
        private readonly List<Car> clearCarBuffer = new List<Car>();

        public IReadOnlyList<Car> AllCars => allCars;

        private void Awake()
        {
            Instance = this;
        }
        public void OnInit(LevelData data)
        {
            if (Humans == null ||
                Cars == null ||
                CarLines == null ||
                WaitSlots == null)
            {
                throw new InvalidOperationException(
                    "Level cần Humans, Cars, CarLines và WaitSlots.");
            }
            ClearLevel();
            view = Camera.main;
            if (!TryGetComponent<LevelScreenLayout>(out var screenLayout)) screenLayout = gameObject.AddComponent<LevelScreenLayout>();
            screenLayout.Apply(this, view);
            WaitSlots.OnInit(data.maxSlot);
            Humans.OnInit(data);
            foreach (var lineData in data.lines)
            {
                if (lineData.cars.Length == 0)
                    continue;

                CarLine line = SimplePool.Spawn<CarLine>( GlobalPrefabConfig.Instance.CarLinePrefab, CarLines.transform);

                line.OnInit(lineData);
                CarLines.Add(line);
            }
            view = Camera.main;
            Humans.PrepareNavigationBounds(this);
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
            Car clickedCar = ComponentCache.CarOwner(hit.collider);
            if (clickedCar != null && clickedCar.Line != null
                && CarLines.Lines.Contains(clickedCar.Line) && clickedCar.Line.Cars.Contains(clickedCar) && clickedCar.OwnsCollider(hit.collider)) TrySelectCar(clickedCar);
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
            // Unlock when Block has returned to its starting position.
            if (car.Visual != null && !car.Visual.CanAcceptClick()) return false;
            if (!car.isFirstRow)
            {
                car.RejectMove();
                return true;
            }
            WaitSlot slot = WaitSlots.GetFreeForCar(car);
            if (slot == null)
            {
                car.RejectMove();
                return false;
            }
            CarLine line = car.Line;
            if (!line.RemoveFront(car))
            {
                return false;
            }
            slot.Take(car);
            CarLines.RemoveEmpty();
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
            if (dispatchCancellation != null) return;
            dispatchCancellation = new CancellationTokenSource();
            DispatchRoutineAsync(dispatchCancellation).Forget();
        }
        private async UniTask DispatchRoutineAsync(CancellationTokenSource owner)
        {
            try
            {
                await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                var wave = dispatchWave;
                var seats = dispatchSeats;
                while (dispatchRequested && initialized && GameManager.Instance.IsState(GameState.Play))
                {
                    dispatchRequested = false;
                    wave.Clear();
                    seats.Clear();
                    TileHuman[,] grid = Humans.Grid;
                    if (grid == null) break;

                    // Freeze eligibility before departures open new cells. Lower rows, then left.
                    foreach (WaitSlot slot in WaitSlots.Slots)
                        if (slot != null && CanSearchCar(slot.Car)) Humans.NavigationGrid.Include(slot.Car.ApproachPosition);
                    Humans.Pathfinder.SynchronizeChanges();
                    for (int y = 0; y < grid.GetLength(1); y++)
                    {
                        for (int x = 0; x < grid.GetLength(0); x++)
                        {
                            TileHuman human = grid[x, y];
                            if (human == null || !human.CanDispatch) continue;
                            foreach (WaitSlot slot in WaitSlots.Slots)
                            {
                                Car car = slot != null ? slot.Car : null;
                                if (!CanSearchCar(car) || human.color != car.color) continue;
                                if (!seats.TryGetValue(car, out int available)) available = car.AvailableSeats;
                                if (available <= 0 || !human.CanDispatchTo(car)) continue;
                                wave.Add(new KeyValuePair<TileHuman, Car>(human, car));
                                seats[car] = available - 1;
                                break;
                            }
                        }
                    }

                    int blockingVersion = Humans.NavigationGrid.BlockingVersion;
                    bool departed = false;
                    int frameLimit = Mathf.Max(1, maxHumanDispatchInFrame);
                    int groupCount = (wave.Count + frameLimit - 1) / frameLimit;
                    float groupInterval = groupCount > 1 ? Mathf.Max(0f, timeToDispatchAWave) / (groupCount - 1) : 0f;
                    float elapsed = 0f;
                    int nextCandidate = 0;
                    int groupIndex = 0;
                    // Keep the snapshot fixed. Humans unlocked by this wave belong to the next wave.
                    while (nextCandidate < wave.Count)
                    {
                        if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                        {
                            wave.Clear();
                            seats.Clear();
                            return;
                        }
                        if (elapsed >= groupIndex * groupInterval)
                        {
                            int end = Mathf.Min(nextCandidate + frameLimit, wave.Count);
                            while (nextCandidate < end)
                            {
                                if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                                {
                                    wave.Clear();
                                    seats.Clear();
                                    return;
                                }
                                var candidate = wave[nextCandidate++];
                                if (candidate.Key == null || !CanSearchCar(candidate.Value)) continue;
                                departed |= candidate.Key.BeginRunFromWave(candidate.Value, blockingVersion);
                            }
                            groupIndex++;
                        }
                        if (nextCandidate >= wave.Count) break;
                        // Never catch up multiple groups in one frame, even at zero duration or low FPS.
                        await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                        elapsed += GameSpeed.DeltaTime;
                    }
                    if (!departed) break;
                    dispatchRequested = true;
                    float remaining = Mathf.Max(0f, dispatchWaveDelay);
                    // Always yield once, even when the configured delay is zero.
                    do
                    {
                        await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                        if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                        {
                            return;
                        }
                        remaining -= GameSpeed.DeltaTime;
                    } while (remaining > 0f);
                }
                wave.Clear();
                seats.Clear();
                CheckGameState();
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            finally
            {
                // A cancelled task must not clear the replacement task.
                if (ReferenceEquals(dispatchCancellation, owner))
                {
                    dispatchCancellation = null;
                    dispatchWave.Clear();
                    dispatchSeats.Clear();
                }
                owner.Dispose();
            }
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
            TryDetectImmediateJam();
        }
        public void ClearLevel()
        {
            StopDispatch();
            initialized = false;
            Humans?.ClearHumans();
            Cars?.ClearCars();
            CarLines?.ClearLines();
            WaitSlots?.OnInit();
            ComponentCache.ClearColliderOwners();

        }
        private void StopDispatch()
        {
            dispatchRequested = false;
            if (dispatchCancellation != null)
            {
                dispatchCancellation.Cancel();
            }
            dispatchCancellation = null;
            dispatchWave.Clear();
            dispatchSeats.Clear();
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
