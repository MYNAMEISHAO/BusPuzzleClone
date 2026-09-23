using UnityEngine;

namespace BusPuzzle3D
{
    public static class HumanMovementMath
    {
        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            direction.y = 0f;
            return direction.sqrMagnitude > .000001f ? direction.normalized : Vector3.zero;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public static float DotScore(Vector3 a, Vector3 b)
        {
            if (a.sqrMagnitude <= .001f || b.sqrMagnitude <= .001f) return .5f;
            return Mathf.Clamp01((Vector3.Dot(a.normalized, b.normalized) + 1f) * .5f);
        }
    }
}
