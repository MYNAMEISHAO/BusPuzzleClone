using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanSteeringSolver
    {
        private readonly HumanMovementContext context;

        public HumanSteeringSolver(HumanMovementContext context)
        {
            this.context = context;
        }

        public Vector3 FindBestDirection(Vector3 desired, out float bestClearance, out int nearbyHumans)
        {
            HumanMovementConfig config = context.Config;
            Vector3 separation = context.Sensor.GetSeparation(out nearbyHumans);
            Vector3 previous = context.Motor.Direction;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;
            bestClearance = 0f;
            int count = Mathf.Max(5, config.sampleCount);
            float distance = context.PathGuide.GetSteeringDistance();
            float continuity = context.PathGuide.IsLocalMode ? 1f
                : Mathf.Clamp01(distance / context.Human.Owner.NavigationGrid.WorldCellSize);
            for (int i = 0; i < count; i++)
            {
                float angle = i == 0 ? 0f : ((i + 1) / 2) * config.maxAngle / (count / 2) * (i % 2 == 1 ? 1f : -1f);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * desired;
                float clearance = context.Sensor.GetClearance(direction);
                if (config.debugSteeringSamples && HumanMovementDebug.IsEnabled(context)) Debug.DrawRay(context.Transform.position, direction * config.lookAhead, clearance <= .001f ? Color.red : Color.gray);
                if (clearance <= .001f) continue;
                if (clearance * Mathf.Max(.01f, config.lookAhead) <= .001f) continue;
                float score = HumanMovementMath.DotScore(direction, desired) * config.targetWeight;
                score += clearance * config.clearanceWeight;
                score += HumanMovementMath.DotScore(direction, previous) * config.continuityWeight * continuity;
                score += Vector3.Dot(direction, separation) * config.separationWeight * .5f;
                score += context.Sensor.GetCrowdScore(direction) * config.crowdWeight;
                score += (angle == 0f ? .5f : Mathf.Sign(angle) == context.SidePreference ? 1f : 0f) * config.sideBiasWeight;
                if (score <= bestScore) continue;
                bestScore = score;
                best = direction;
                bestClearance = clearance;
            }
            return best;
        }
    }
}
