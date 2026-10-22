using UnityEngine;

namespace BusPuzzle3D
{
    // Chỉ giữ dữ liệu và tính toán đường bay; không biết Car, pool hay Transform.
    internal struct HumanBoardingMotion
    {
        public Vector3 StartPosition { get; private set; }
        public Vector3 StartScale { get; private set; }
        private float duration;
        private float anticipation;
        private float flightDuration;
        private float height;
        private float startSlope;
        private float elapsed;

        public float Progress => Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));
        public float FlightProgress => Mathf.Clamp01((elapsed - anticipation) / Mathf.Max(.01f, flightDuration));
        public bool Complete => Progress >= 1f;
        public float AnticipationWeight => anticipation <= 0f ? 0f
            : elapsed < anticipation
                ? Mathf.SmoothStep(0f, 1f, elapsed / anticipation)
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - anticipation) / Mathf.Min(.1f, flightDuration * .25f));

        public void Begin(Vector3 start, Vector3 scale, Vector3 destination,
            float entrySpeed, float flightEntrySpeed, float anticipationDuration,
            float jumpHeight, float minimumDuration, float maximumDuration)
        {
            StartPosition = start;
            StartScale = scale;
            anticipation = anticipationDuration;
            Vector3 flatDelta = destination - start;
            flatDelta.y = 0f;
            float distance = flatDelta.magnitude;
            float minDuration = Mathf.Max(.05f, minimumDuration);
            float maxDuration = Mathf.Max(minDuration, maximumDuration);
            flightDuration = Mathf.Clamp(distance / Mathf.Max(.1f, flightEntrySpeed), minDuration, maxDuration);
            duration = anticipation + flightDuration;
            height = jumpHeight;
            startSlope = distance > .0001f ? entrySpeed * flightDuration / distance : 0f;
            elapsed = 0f;
        }

        public void Advance(float deltaTime) => elapsed += deltaTime;

        // Destination lấy mỗi tick để giữ hành vi bám điểm đáp hiện tại.
        public void Evaluate(Vector3 destination, float minimumScale, out Vector3 position, out Vector3 scale)
        {
            float flight = FlightProgress;
            float blend = Mathf.SmoothStep(0f, 1f, flight);
            position = Vector3.Lerp(StartPosition, destination, TravelBlend(flight, startSlope));
            position.y = Mathf.Lerp(StartPosition.y, destination.y, blend);
            float arcHeight = Mathf.Sin(flight * Mathf.PI) * height;
            position = Complete ? destination : position + Vector3.up * arcHeight;
            scale = StartScale * Mathf.Lerp(1f, Mathf.Clamp(minimumScale, .01f, 1f), blend);
        }

        private static float TravelBlend(float t, float slope)
        {
            if (slope > 3f) return 1f - Mathf.Pow(1f - t, slope);
            return Mathf.Clamp01(t * t * (3f - 2f * t) + Mathf.Max(0f, slope) * t * (1f - t) * (1f - t));
        }
    }
}
