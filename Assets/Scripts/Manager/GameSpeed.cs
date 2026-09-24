using UnityEngine;

public static class GameSpeed
{
    private static float elapsed;
    private static float changedAt;

    public static bool IsDoubleSpeed { get; private set; }
    public static float Multiplier => IsDoubleSpeed ? 2f : 1f;
    public static float DeltaTime => UnityEngine.Time.deltaTime * Multiplier;
    public static float FixedDeltaTime => UnityEngine.Time.fixedDeltaTime * Multiplier;
    public static float Time => elapsed + (UnityEngine.Time.time - changedAt) * Multiplier;

    public static void SetDoubleSpeed(bool enabled)
    {
        elapsed = Time;
        changedAt = UnityEngine.Time.time;
        IsDoubleSpeed = enabled;
    }

    public static void Toggle()
    {
        SetDoubleSpeed(!IsDoubleSpeed);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        elapsed = 0f;
        changedAt = 0f;
        IsDoubleSpeed = false;
    }
}
