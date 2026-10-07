using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    [DefaultExecutionOrder(100)]
    public sealed class HumanUpdateManager : MonoBehaviour
    {
        // Generation checks make removal, pooling and re-registration during a tick safe.
        private sealed class Registry<T> where T : Object
        {
            private readonly Dictionary<T, int> members = new Dictionary<T, int>();
            private readonly List<KeyValuePair<T, int>> snapshot = new List<KeyValuePair<T, int>>();
            private int generation;
            public void Add(T item) { if (!members.ContainsKey(item)) members.Add(item, ++generation); }
            public void Remove(T item) => members.Remove(item);
            public List<KeyValuePair<T, int>> Capture()
            {
                snapshot.Clear();
                foreach (var pair in members) snapshot.Add(pair);
                return snapshot;
            }
            public bool Valid(KeyValuePair<T, int> item) => item.Key != null
                && members.TryGetValue(item.Key, out int version) && version == item.Value;
        }

        private static HumanUpdateManager instance;
        private readonly Registry<TileHuman> simulation = new Registry<TileHuman>();
        private readonly Registry<HumanVisual> visuals = new Registry<HumanVisual>();
        private readonly Registry<HumanVisual> awakeVisuals = new Registry<HumanVisual>();
        private readonly Registry<HumanVisual> interpolation = new Registry<HumanVisual>();
        private float lastSpeed = float.NaN;
        [SerializeField, Tooltip("Compare Transform job application against main-thread SetPositionAndRotation. Shared-root hierarchies may not benefit.")]
        private bool applyTransformsInJob;
        private readonly HumanMotionJobs motion = new HumanMotionJobs();

        internal static void QueueMotion(HumanMovementMotor motor, int version, HumanMotionMath.Input input)
            => Get().motion.Enqueue(motor, version, input);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        private static HumanUpdateManager Get()
        {
            if (instance == null) instance = new GameObject("Human Update Manager").AddComponent<HumanUpdateManager>();
            return instance;
        }

        internal static void Refresh(TileHuman human)
        {
            if (human.isActiveAndEnabled && (human.IsBoarding || human.CurrentState == human.RunState))
                Get().simulation.Add(human);
            else if (instance != null) instance.simulation.Remove(human);
        }

        internal static void Remove(TileHuman human)
        {
            if (instance != null) instance.simulation.Remove(human);
        }

        internal static void Wake(HumanVisual visual)
        {
            if (!visual.isActiveAndEnabled) return;
            var manager = Get();
            manager.visuals.Add(visual);
            manager.awakeVisuals.Add(visual);
            if (visual.NeedsInterpolation) manager.interpolation.Add(visual);
            else manager.interpolation.Remove(visual);
        }

        internal static void Sleep(HumanVisual visual)
        {
            if (instance != null) instance.awakeVisuals.Remove(visual);
        }

        internal static void Remove(HumanVisual visual)
        {
            if (instance == null) return;
            instance.visuals.Remove(visual);
            instance.awakeVisuals.Remove(visual);
            instance.interpolation.Remove(visual);
        }

        private void FixedUpdate()
        {
            var humans = simulation.Capture();
            foreach (var item in humans)
                if (simulation.Valid(item)) item.Key.ManualFixedUpdate();
            HumanAvoidanceJobs.ProcessPending();
            motion.Process(applyTransformsInJob);
            var models = interpolation.Capture();
            foreach (var item in models)
                if (interpolation.Valid(item)) item.Key.ManualFixedUpdate();
        }

        private void Update()
        {
            if (lastSpeed != GameSpeed.Multiplier)
            {
                lastSpeed = GameSpeed.Multiplier;
                foreach (var item in visuals.Capture())
                    if (visuals.Valid(item)) item.Key.WakeUpdates();
            }
            foreach (var item in awakeVisuals.Capture())
                if (awakeVisuals.Valid(item)) item.Key.ManualUpdate();
        }

        private void LateUpdate()
        {
            foreach (var item in interpolation.Capture())
                if (interpolation.Valid(item)) item.Key.ManualLateUpdate();
        }

        private void OnDisable() => motion.Dispose();
        private void OnDestroy() { motion.Dispose(); if (instance == this) instance = null; }
    }
}
