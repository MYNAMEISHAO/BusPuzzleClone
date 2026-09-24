using System.Collections;
using System.Collections.Generic;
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
        [SerializeField, Min(1)] private int maxCandidateChecksPerFrame = 10;
        private readonly List<KeyValuePair<TileHuman, Car>> dispatchWave = new List<KeyValuePair<TileHuman, Car>>();
        private readonly HashSet<TileHuman> waveHumans = new HashSet<TileHuman>();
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
                CarLine line = SimplePool.Spawn<CarLine>(GlobalPrefabConfig.Instance.CarLinePrefab, CarLines.transform.position, null);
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
            dispatchSearchDirty = true;
            if (dispatchCoroutine != null) return;
            dispatchCoroutine = StartCoroutine(DispatchRoutine());
        }
        private IEnumerator DispatchRoutine()
        {
            yield return null;
            while (initialized && GameManager.Instance.IsState(GameState.Play))
            {
                bool scanComplete = CollectDispatchWave();
                if (dispatchWave.Count == 0 && scanComplete) break;

                // The collection budget also bounds the number of dispatch attempts.
                for (int i = 0; i < dispatchWave.Count; i++)
                {
                    if (!initialized || !GameManager.Instance.IsState(GameState.Play)) break;
                    TileHuman human = dispatchWave[i].Key;
                    Car car = dispatchWave[i].Value;
                    if (human == null || car == null) continue;
                    human.BeginRun(car);
                }
                // Continue partial/failed scans next frame, without a wave delay.
                yield return null;
            }
            dispatchCoroutine = null;
            CheckGameState();
        }
        private sealed class DispatchSearch
        {
            public Car Car;
            public int Cursor;
            public int Remaining;
            public int WaveSeats;
        }

        private readonly List<DispatchSearch> dispatchSearches = new List<DispatchSearch>();
        private int nextDispatchSearch;
        private bool dispatchSearchDirty;

        private static bool CanSearchCar(Car car)
        {
            return car != null && car.isActiveAndEnabled && car.IsParked && car.AvailableSeats > 0;
        }

        // Returns true only after every eligible car has completed a full scan.
        private bool CollectDispatchWave()
        {
            dispatchWave.Clear();
            waveHumans.Clear();
            TileHuman[,] grid = Humans.Grid;
            if (grid == null || grid.Length == 0) return true;

            for (int i = dispatchSearches.Count - 1; i >= 0; i--)
            {
                Car car = dispatchSearches[i].Car;
                if (!CanSearchCar(car) || !WaitSlots.Slots.Exists(slot => slot.Car == car))
                    dispatchSearches.RemoveAt(i);
            }
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                Car car = slot.Car;
                if (!CanSearchCar(car)) continue;
                if (dispatchSearches.Exists(search => search.Car == car)) continue;
                dispatchSearches.Add(new DispatchSearch { Car = car, Remaining = grid.Length });
            }
            foreach (DispatchSearch search in dispatchSearches)
            {
                // Recheck previously blocked cells after a navigation/slot change,
                // but preserve the cursor so early cells cannot starve later ones.
                if (dispatchSearchDirty) search.Remaining = grid.Length;
                search.WaveSeats = search.Car.AvailableSeats;
            }
            dispatchSearchDirty = false;
            if (dispatchSearches.Count == 0) return true;

            int budget = Mathf.Max(1, maxCandidateChecksPerFrame);
            int width = grid.GetLength(0);
            int skippedSearches = 0;
            while (budget > 0)
            {
                nextDispatchSearch %= dispatchSearches.Count;
                DispatchSearch search = dispatchSearches[nextDispatchSearch];
                nextDispatchSearch = (nextDispatchSearch + 1) % dispatchSearches.Count;
                if (search.Remaining <= 0 || search.WaveSeats <= 0)
                {
                    if (++skippedSearches >= dispatchSearches.Count) break;
                    continue;
                }
                skippedSearches = 0;
                int cell = search.Cursor;
                search.Cursor = (cell + 1) % grid.Length;
                search.Remaining--;
                budget--;

                TileHuman human = grid[cell % width, cell / width];
                if (human == null || !human.CanDispatch) continue;
                if (human.color != search.Car.color || waveHumans.Contains(human)) continue;
                if (!human.CanDispatchTo(search.Car)) continue;
                dispatchWave.Add(new KeyValuePair<TileHuman, Car>(human, search.Car));
                waveHumans.Add(human);
                search.WaveSeats--;
            }
            foreach (DispatchSearch search in dispatchSearches)
            {
                if (search.Remaining > 0) return false;
            }
            return true;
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
            dispatchSearches.Clear();
            nextDispatchSearch = 0;
            dispatchSearchDirty = false;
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
