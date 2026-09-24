using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

public class EffectManager : Singleton<EffectManager>
{
    [Header("Prefabs")]
    [SerializeField] private ParticleSystem carSmokePrefab;
    [SerializeField] private ParticleSystem slotCompletePrefab;
    [Header("Positions")]
    [SerializeField] private Vector3 exhaustOffset = new Vector3(0f, 0.25f, -1f);
    [SerializeField] private Vector3 completeOffset = new Vector3(0f, 0.3f, 0f);

    private readonly Dictionary<Transform, ParticleSystem> carSmoke = new Dictionary<Transform, ParticleSystem>();
    private readonly List<ParticleSystem> activeEffects = new List<ParticleSystem>();

    private void Awake()
    {
        if (carSmokePrefab == null) carSmokePrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/Smoke");
        if (slotCompletePrefab == null) slotCompletePrefab = Resources.Load<ParticleSystem>("Prefabs/Effect/SlotComplete");
    }

    private void Update()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ParticleSystem effect = activeEffects[i];
            if (effect != null && effect.IsAlive(true)) continue;
            activeEffects.RemoveAt(i);
            if (effect != null) SimplePool.DeSpawn(effect.gameObject);
        }
    }

    public ParticleSystem SpawnEffect(ParticleSystem prefab, Vector3 position)
    {
        if (prefab == null) return null;
        ParticleSystem effect = SimplePool.Spawn(prefab, position, prefab.transform.rotation, transform);
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        effect.Play(true);
        activeEffects.Add(effect);
        return effect;
    }

    public void StopEffect(ParticleSystem effect, bool immediate = false)
    {
        if (effect == null || !activeEffects.Contains(effect)) return;
        effect.Stop(true, immediate ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
        if (!immediate) return;
        activeEffects.Remove(effect);
        SimplePool.DeSpawn(effect.gameObject);
    }

    public void SetCarMoving(Transform car, bool moving)
    {
        if (car == null) return;
        if (!moving)
        {
            StopCarSmoke(car);
            return;
        }
        if (!carSmoke.TryGetValue(car, out ParticleSystem smoke) || smoke == null || !activeEffects.Contains(smoke))
        {
            smoke = SpawnEffect(carSmokePrefab, car.TransformPoint(exhaustOffset));
            if (smoke == null) return;
            carSmoke[car] = smoke;
        }
        smoke.transform.position = car.TransformPoint(exhaustOffset);
        smoke.transform.rotation = car.rotation;
    }

    public void StopCarSmoke(Transform car, bool immediate = false)
    {
        if (car == null || !carSmoke.TryGetValue(car, out ParticleSystem smoke)) return;
        carSmoke.Remove(car);
        StopEffect(smoke, immediate);
    }

    public void PlaySlotComplete(Vector3 position)
    {
        ParticleSystem effect = SpawnEffect(slotCompletePrefab, position + completeOffset);
        if (effect != null) effect.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    private void OnDisable()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (activeEffects[i] != null) StopEffect(activeEffects[i], true);
        }
        activeEffects.Clear();
        carSmoke.Clear();
    }
}
