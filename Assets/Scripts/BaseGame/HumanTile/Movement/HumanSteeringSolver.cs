using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanSteeringSolver : MonoBehaviour
    {
        [Min(5)] public int sampleCount = 25;
        [Range(10f, 180f)] public float maxAngle = 170f;
        [Min(0f)] public float targetWeight = 4f;
        [Min(0f)] public float clearanceWeight = 6f;
        [Min(0f)] public float continuityWeight = 1.5f;
        [Tooltip("Separation score weight and lateral steering strength. Zero disables lateral separation.")]
        [Min(0f)] public float separationWeight = 5f;
        [Min(0f)] public float crowdWeight = 3f;
        [Min(0f)] public float sideBiasWeight = .35f;
        public bool debugSteeringSamples;

        private HumanMovementContext context;

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        internal Vector3 SampleDirection(Vector3 desired, int index)
        {
            int count = Mathf.Max(5, sampleCount);
            float angle = index == 0 ? 0f : ((index + 1) / 2) * maxAngle / (count / 2) * (index % 2 == 1 ? 1f : -1f);
            return Quaternion.AngleAxis(angle, Vector3.up) * desired;
        }

        internal Vector3 FindBestDirection(Vector3 desired, HumanPhysicsBatch probes, int probeStart)
        {
            Vector3 separation = context.Sensor.GetSeparation();
            Vector3 previous = context.Motor.Direction;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;
            int count = Mathf.Max(5, context.Steering.sampleCount);
            float distance = context.PathGuide.GetSteeringDistance();
            float continuity = context.PathGuide.IsLocalMode ? 1f
                : Mathf.Clamp01(distance / context.Human.Owner.NavigationGrid.WorldCellSize);
            for (int i = 0; i < count; i++)
            {
                float angle = i == 0 ? 0f : ((i + 1) / 2) * context.Steering.maxAngle / (count / 2) * (i % 2 == 1 ? 1f : -1f);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * desired;
                float clearance = Mathf.Clamp01(probes[probeStart + i] / Mathf.Max(.01f, context.Sensor.ScaledLookAhead));
                if (context.Steering.debugSteeringSamples && HumanMovementDebug.IsEnabled(context)) Debug.DrawRay(context.Transform.position, direction * context.Sensor.ScaledLookAhead, clearance <= .001f ? Color.red : Color.gray);
                if (clearance <= .001f) continue;
                if (clearance * Mathf.Max(.01f, context.Sensor.ScaledLookAhead) <= .001f) continue;
                float score = HumanMovementMath.DotScore(direction, desired) * context.Steering.targetWeight;
                score += clearance * context.Steering.clearanceWeight;
                score += HumanMovementMath.DotScore(direction, previous) * context.Steering.continuityWeight * continuity;
                score += Vector3.Dot(direction, separation) * context.Steering.separationWeight * .5f;
                score += context.Sensor.GetCrowdScore(i) * context.Steering.crowdWeight;
                score += (angle == 0f ? .5f : Mathf.Sign(angle) == context.SidePreference ? 1f : 0f) * context.Steering.sideBiasWeight;
                if (score <= bestScore) continue;
                bestScore = score;
                best = direction;
            }
            return best;
        }
    }
}
