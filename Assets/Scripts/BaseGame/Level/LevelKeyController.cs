using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // Exposure checks are event-driven, animation updates only while a key is in flight/unlocking.
    public sealed class LevelKeyController
    {
        private readonly List<MapKeyPickup> keys = new List<MapKeyPickup>();
        private readonly List<Car> waiting = new List<Car>();
        private Level level;
        private Car target;
        private MapKeyPickup active;
        private float elapsed, flightDuration, unlockDuration;
        public bool IsBusy => active != null;

        public void OnInit(Level owner, LevelData data, float flight, float unlock)
        {
            Clear();
            level = owner;
            flightDuration = Mathf.Max(.01f, flight);
            unlockDuration = Mathf.Max(.01f, unlock);
            if (data.keys == null) return;
            var layout = level.Humans.CreateLayout(data.size);
            foreach (var key in data.keys)
                keys.Add(new MapKeyPickup(key.Copy(), new MapKeyVisual(key, layout, level.transform)));
        }

        public void OnCarParked(Car car)
        {
            if (car.IsLocked && !waiting.Contains(car)) waiting.Add(car);
            CheckExposedKeys();
        }

        public void CheckExposedKeys()
        {
            if (IsBusy || level == null || keys.Count == 0) return;
            waiting.RemoveAll(car => car == null || !car.isActiveAndEnabled || !car.IsLocked || !car.IsParked);
            if (waiting.Count == 0) return;
            foreach (var key in keys)
            {
                if (key.Consumed || !LevelKeyRules.IsExposed(key.Data, level.Humans.Grid, level.Humans.NavigationGrid)) continue;
                Car car = waiting[0];
                if (!car.BeginUnlock()) return;
                target = car;
                active = key;
                elapsed = 0f;
                return;
            }
        }

        public void Tick(float dt)
        {
            if (!IsBusy) return;
            if (target == null || !target.isActiveAndEnabled || !target.IsLocked || !target.IsParked)
            {
                target?.CancelUnlock();
                active.Visual.Restore();
                active = null; target = null;
                CheckExposedKeys();
                return;
            }
            elapsed += dt;
            if (elapsed < flightDuration)
            {
                active.Visual.Fly(target.LockPosition, Mathf.SmoothStep(0f, 1f, elapsed / flightDuration));
                return;
            }
            active.Visual.Root.SetActive(false);
            float progress = Mathf.Clamp01((elapsed - flightDuration) / unlockDuration);
            target.AnimateUnlock(progress);
            if (progress < 1f) return;
            active.Consumed = true;
            target.CompleteUnlock();
            waiting.Remove(target);
            active = null; target = null;
            CheckExposedKeys();
            level.TriggerDispatchCheck();
        }

        public void Clear()
        {
            if (target != null) target.CancelUnlock();
            foreach (var key in keys) key.Visual.Dispose();
            keys.Clear(); waiting.Clear();
            active = null; target = null; level = null;
        }
    }
}
