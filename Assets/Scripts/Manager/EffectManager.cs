using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

public class EffectManager : Singleton<EffectManager>
{
    [Header("Prefabs")]
    [SerializeField] private ParticleSystem carSmokePrefab;
    [SerializeField] private ParticleSystem slotCompletePrefab;
    [SerializeField] private ParticleSystem hitCarPrefab;
    [SerializeField] private ParticleSystem carLightPrefab;

    private readonly Dictionary<Transform, ParticleSystem> carSmoke = new Dictionary<Transform, ParticleSystem>();
    private readonly List<ParticleSystem> activeEffects = new List<ParticleSystem>();
    private readonly Dictionary<Transform, ParticleSystem> carLights = new Dictionary<Transform, ParticleSystem>();
    private readonly HashSet<ParticleSystem> heldEffects = new HashSet<ParticleSystem>();

    private void Awake()
    {
        if (carSmokePrefab == null) carSmokePrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/Smoke");
        if (slotCompletePrefab == null) slotCompletePrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/SlotComplete");
        if (hitCarPrefab == null) hitCarPrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/HitCar");
        if (carLightPrefab == null) carLightPrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/bus_light");
        Prewarm(hitCarPrefab, 4);
        Prewarm(carLightPrefab, 4);
    }

    private void Prewarm(ParticleSystem prefab, int count)
    {
        if (prefab == null) return;
        int missing = count - SimplePool.GetStackCount(prefab.gameObject);
        if (missing > 0) SimplePool.Preload(prefab.gameObject, missing, transform);
    }

    private void Update()
    {
        ReclaimFinishedEffects();
    }

    private void ReclaimFinishedEffects()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ParticleSystem effect = activeEffects[i];
            if (effect != null && (heldEffects.Contains(effect) || effect.IsAlive(true))) continue;
            activeEffects.RemoveAt(i);
            if (effect != null) SimplePool.DeSpawn(effect.gameObject);
        }
    }

    public ParticleSystem SpawnEffect(ParticleSystem prefab, Transform point, bool? loop = null, bool follow = false, bool holdUntilReleased = false)
    {
        if (prefab == null || point == null) return null;
        ReclaimFinishedEffects();
        ParticleSystem effect = SimplePool.Spawn(prefab, point.position, point.rotation, transform);
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (follow)
        {
            effect.transform.SetParent(point, false);
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localRotation = Quaternion.identity;
        }
        effect.transform.localScale = prefab.transform.localScale;
        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particle.main;
            // Only the pool owns the instance's lifetime.
            main.stopAction = ParticleSystemStopAction.None;
            if (loop.HasValue) main.loop = loop.Value;
        }
        effect.Play(true);
        activeEffects.Add(effect);
        if (holdUntilReleased) heldEffects.Add(effect);
        return effect;
    }

    // Held effects cannot be recycled while a caller is waiting for their particles.
    public void ReleaseEffect(ParticleSystem effect)
    {
        if (effect != null) heldEffects.Remove(effect);
    }

    public void StopEffect(ParticleSystem effect, bool immediate = false)
    {
        if (effect == null || !activeEffects.Contains(effect)) return;
        heldEffects.Remove(effect);
        effect.Stop(true, immediate ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
        if (!immediate) return;
        activeEffects.Remove(effect);
        SimplePool.DeSpawn(effect.gameObject);
    }

    public void SetCarMoving(Transform car, Transform point, bool moving)
    {
        if (car == null) return;
        if (!moving || point == null)
        {
            StopCarSmoke(car);
            return;
        }
        if (!carSmoke.TryGetValue(car, out ParticleSystem smoke) || smoke == null || !activeEffects.Contains(smoke))
        {
            smoke = SpawnEffect(carSmokePrefab, point);
            if (smoke == null) return;
            carSmoke[car] = smoke;
        }
        smoke.transform.SetPositionAndRotation(point.position, point.rotation);
    }

    public void StopCarSmoke(Transform car, bool immediate = false)
    {
        if (car == null || !carSmoke.TryGetValue(car, out ParticleSystem smoke)) return;
        carSmoke.Remove(car);
        StopEffect(smoke, immediate);
    }

    public void PlaySlotComplete(Transform point)
    {
        SpawnEffect(slotCompletePrefab, point, false);
    }

    public void PlayCarHit(Transform point)
    {
        SpawnEffect(hitCarPrefab, point, false);
    }

    public void ShowCarLights(Transform car, Transform point)
    {
        if (car == null || carLightPrefab == null || carLights.ContainsKey(car)) return;
        ParticleSystem effect = SpawnEffect(carLightPrefab, point, true, true);
        if (effect == null) return;
        carLights.Add(car, effect);
        heldEffects.Add(effect);
    }

    public void HideCarLights(Transform car)
    {
        if (car == null || !carLights.TryGetValue(car, out ParticleSystem effect)) return;
        carLights.Remove(car);
        StopEffect(effect, true);
    }

    private void OnDisable()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (activeEffects[i] != null) StopEffect(activeEffects[i], true);
        }
        activeEffects.Clear();
        carSmoke.Clear();
        carLights.Clear();
        heldEffects.Clear();
    }
}
