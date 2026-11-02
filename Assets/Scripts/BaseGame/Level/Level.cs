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
    public partial class Level : MonoBehaviour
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

        private readonly List<Car> dispatchCars = new List<Car>(5);

        private readonly List<Car> allCars = new List<Car>();

        private readonly List<Car> clearCarBuffer = new List<Car>();

        public IReadOnlyList<Car> AllCars => allCars;

        private void Awake()
        {
            Instance = this;
        }

        public void OnInit(LevelData data)
        {
            if (!LevelKeyRules.Validate(data.size, data.colors, data.keys, data.lines, out string keyError))
                throw new InvalidOperationException(keyError);
            if (!CarLinkRules.Validate(data.lines, data.maxSlot, out string linkError))
                throw new InvalidOperationException(linkError);
            if (!GlassHouseRules.Validate(data.size, data.colors, data.keys, data.glassHouses, out string glassError))
                throw new InvalidOperationException(glassError);
            if (!HideHumanRules.Validate(data.size, data.colors, data.hideHumans, data.keys, data.glassHouses, out string hideError))
                throw new InvalidOperationException(hideError);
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
            Cars.OnInit(data.lines, CarLines);
            view = Camera.main;
            LinkedCars.OnInit(data.lines, Cars, transform, carLinkWidth);
            Humans.PrepareNavigationBounds(this);
            Keys.OnInit(this, data);
            Obstacles.OnInit(this, data);
            initialized = true;
        }

        public void ClearLevel()
        {
            StopDispatch();
            initialized = false;
            Keys.Clear();
            Obstacles.Clear();
            LinkedCars.Clear();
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
            dispatchCars.Clear();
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
