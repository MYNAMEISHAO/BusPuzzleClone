using UnityEngine;

namespace BusPuzzle3D
{
    // Stateless procedural animation helpers; callers own time and transforms.
    public static class AnimationManager
    {
        public static float Floating(ref float phase, float dt, float height, float period)
        {
            phase = Mathf.Repeat(phase + Mathf.Max(0f, dt) / Mathf.Max(.1f, period), 1f);
            return height * .5f * (1f - Mathf.Cos(phase * Mathf.PI * 2f));
        }

        public static Vector3 RiseVertical(Vector3 origin, float height, float progress)
        {
            return origin + Vector3.up * (height * Mathf.SmoothStep(0f, 1f, progress));
        }

        public static Quaternion RotateWorldY(Quaternion start, float degrees)
        {
            return Quaternion.AngleAxis(degrees, Vector3.up) * start;
        }

        public static Vector3 Fly(Vector3 start, Vector3 target, float progress, float height)
        {
            float t = Mathf.Clamp01(progress);
            return Vector3.Lerp(start, target, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * height;
        }
    }
}
