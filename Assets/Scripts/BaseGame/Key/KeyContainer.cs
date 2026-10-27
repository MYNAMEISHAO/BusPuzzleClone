using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // Level drives one batched tick; each Key owns its current animation state.
    public sealed class KeyContainer : MonoBehaviour
    {
        private readonly List<Key> keys = new List<Key>();
        private readonly List<Car> waiting = new List<Car>();
        private Level level;
        private Key active;
        private float flightDuration, unlockDuration;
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
                keys.Add(Key.Spawn(key, layout, transform, Application.isPlaying));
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
                if (!LevelKeyRules.IsExposed(key.Data, level.Humans.Grid, level.Humans.NavigationGrid)) continue;
                Car car = waiting[0];
                if (!car.BeginUnlock()) return;
                active = key;
                key.BeginFly(car, flightDuration, unlockDuration);
                return;
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < keys.Count; i++) keys[i].Tick(dt);
            if (active == null) return;
            if (active.CurrentState == active.Idle) { active = null; CheckExposedKeys(); return; }
            if (!active.Complete) return;
            waiting.Remove(active.Target);
            level.Humans.NavigationGrid?.SetKeyRegionBlocked(active.Data, false);
            keys.Remove(active);
            active.Release();
            active = null;
            CheckExposedKeys();
            level.TriggerDispatchCheck();
        }

        public void Clear()
        {
            foreach (var key in keys)
            {
                if (key == null) continue;
                if (level != null) level.Humans.NavigationGrid?.SetKeyRegionBlocked(key.Data, false);
                key.Release();
            }
            keys.Clear(); waiting.Clear();
            active = null; level = null;
        }
        private void OnDestroy() => Clear();
    }
}
