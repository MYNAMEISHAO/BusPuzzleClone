using System.Collections;
using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

public class EffectManager : Singleton<EffectManager>
{
    [Header("Prefabs")]
    [SerializeField] private ParticleSystem carSmokePrefab;
    [SerializeField] private ParticleSystem slotCompletePrefab;

    [Header("Smoke Settings")]
    [SerializeField] private Vector3 exhaustOffset = new Vector3(0f, 0.25f, -1f);

    [Header("Slot Complete Settings")]
    [SerializeField] private Vector3 completeOffset = new Vector3(0f, 0.3f, 0f);
    [SerializeField, Min(0f)] private float slotCompleteDuration = 2.5f; // Tổng thời gian chạy effect để Despawn

    private readonly Dictionary<Transform, ParticleSystem> carSmoke = new Dictionary<Transform, ParticleSystem>();

    public void SetCarMoving(Transform car, bool moving)
    {
        if (car == null) return;

        if (!carSmoke.TryGetValue(car, out ParticleSystem smoke))
        {
            if (!moving || carSmokePrefab == null) return;

            // Spawn từ SimplePool
            smoke = SimplePool.Spawn<ParticleSystem>(carSmokePrefab);
            carSmoke.Add(car, smoke);
        }
        smoke.transform.position = car.TransformPoint(exhaustOffset);
        smoke.transform.rotation = car.rotation;
        if (moving && !smoke.isEmitting) smoke.Play();
        if (!moving && smoke.isEmitting)
        {
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    public void ReleaseCar(Transform car)
    {
        if (car == null || !carSmoke.TryGetValue(car, out ParticleSystem smoke)) return;

        carSmoke.Remove(car);
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        // Chờ 1 giây để khói tan hết rồi mới thu hồi vào Pool
        StartCoroutine(DelayDespawn(smoke.gameObject, 1f));
    }

    public void PlaySlotComplete(Vector3 position)
    {
        if (slotCompletePrefab == null) return;

        ParticleSystem squares = SimplePool.Spawn<ParticleSystem>(slotCompletePrefab);
        squares.transform.SetParent(transform, true);
        squares.transform.position = position + completeOffset;

        // Xoay -90 độ trục X 
        squares.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        squares.Play();

        StartCoroutine(DelayDespawn(squares.gameObject, slotCompleteDuration));
    }

    private IEnumerator DelayDespawn(GameObject obj, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (obj != null && obj.activeInHierarchy)
        {
            SimplePool.DeSpawn(obj);
        }
    }
}