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
        private readonly List<TileHuman> candidates = new List<TileHuman>();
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
        [SerializeField, Min(0f)] private float dispatchWaveDelay = 0.8f;
        [SerializeField, Min(1)] private int maxHumanDispatchesPerFrame = 5;
        [SerializeField, Min(1)] private int maxHumansPerDispatchWave = 20;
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
            candidates.Clear();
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
            if (dispatchCoroutine != null) return;
            dispatchCoroutine = StartCoroutine(DispatchRoutine());
        }
        private IEnumerator DispatchRoutine()
        {
            yield return null;
            while (initialized && GameManager.Instance.IsState(GameState.Play))
            {
                CollectDispatchWave();
                if (dispatchWave.Count == 0) break;
                bool dispatched = false;
                int attemptsThisFrame = 0;
                for (int i = 0; i < dispatchWave.Count; i++)
                {
                    // Failed attempts can also run pathfinding, so budget every entry.
                    if (attemptsThisFrame >= Mathf.Max(1, maxHumanDispatchesPerFrame))
                    {
                        yield return null;
                        attemptsThisFrame = 0;
                    }
                    if (!initialized || !GameManager.Instance.IsState(GameState.Play)) break;
                    attemptsThisFrame++;
                    TileHuman human = dispatchWave[i].Key;
                    Car car = dispatchWave[i].Value;
                    if (human == null || car == null) continue;
                    if (!human.BeginRun(car)) continue;
                    dispatched = true;
                }
                if (!dispatched || !initialized || !GameManager.Instance.IsState(GameState.Play)) break;
                if (dispatchWaveDelay > 0f)
                {
                    yield return new WaitForSeconds(dispatchWaveDelay);
                }
                else
                {
                    yield return null;
                }
            }
            dispatchCoroutine = null;
            CheckGameState();
        }
        private void CollectDispatchWave()
        {
            dispatchWave.Clear();
            waveHumans.Clear();
            Humans.CollectEligible(candidates);
            int waveLimit = Mathf.Max(1, maxHumansPerDispatchWave);

            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                Car car = slot.Car;
                if (car == null) continue;
                if (!car.IsParked) continue;
                if (car.AvailableSeats <= 0) continue;
                int availableSeats = car.AvailableSeats;
                foreach (TileHuman human in candidates)
                {
                    if (availableSeats <= 0) break;
                    if (human == null) continue;
                    if (human.color != car.color) continue;
                    if (waveHumans.Contains(human)) continue;
                    if (!human.CanDispatchTo(car)) continue;

                    dispatchWave.Add(new KeyValuePair<TileHuman, Car>(human, car));
                    waveHumans.Add(human);
                    availableSeats--;
                    if (dispatchWave.Count >= waveLimit) return;
                }
            }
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
            if (Humans.RunningCount == 0 && WaitSlots.GetFree() == null && WaitSlots.Slots.TrueForAll(slot => slot.Car == null || slot.Car.IsParked))
            {
                GameManager.Instance.LoseGame();
                Message = "JAM - no matching human has an exit";
                return;
            }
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
