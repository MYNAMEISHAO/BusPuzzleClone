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
            Vector3 separation = context.Sensor.GetSeparation(out nearbyHumans);
            Vector3 previous = context.Motor.Direction;

            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;

            bestClearance = 0f;

            int count = Mathf.Max(5, context.Config.sampleCount);

            for (int i = 0; i < count; i++)
            {
                float angle = GetAngle(i, count);

                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * desired;

                direction.y = 0f;

                if (direction.sqrMagnitude <= .001f) continue;

                direction.Normalize();

                float clearance = context.Sensor.GetClearance(direction);

                if (clearance <= .001f) continue;

                float score = GetScore(
                    direction,
                    desired,
                    previous,
                    separation,
                    clearance,
                    angle
                );

                if (score <= bestScore) continue;

                bestScore = score;
                best = direction;
                bestClearance = clearance;
            }

            return best;
        }

        private float GetScore(Vector3 direction, Vector3 desired, Vector3 previous, Vector3 separation, float clearance, float angle)
        {
            HumanMovementConfig config = context.Config;

            float score = HumanMovementMath.DotScore(direction, desired) * config.targetWeight;

            score += clearance * config.clearanceWeight;
            score += HumanMovementMath.DotScore(direction, previous) * config.continuityWeight;
            score += GetSeparationScore(direction, separation) * config.separationWeight;
            score += context.Sensor.GetCrowdScore(direction) * config.crowdWeight;
            score += GetSideScore(angle) * config.sideBiasWeight;

            return score;
        }

        private float GetSeparationScore(Vector3 direction, Vector3 separation)
        {
            if (separation.sqrMagnitude <= .001f) return .5f;

            return HumanMovementMath.DotScore(direction, separation);
        }

        private float GetAngle(int index, int count)
        {
            if (index == 0) return 0f;

            int pair = (index + 1) / 2;
            float step = context.Config.maxAngle / Mathf.Max(1, count / 2);
            float angle = pair * step;

            return index % 2 == 1 ? angle : -angle;
        }

        private float GetSideScore(float angle)
        {
            if (Mathf.Abs(angle) <= .001f) return .5f;

            bool preferred = context.SidePreference > 0
                ? angle > 0f
                : angle < 0f;

            return preferred ? 1f : 0f;
        }
    }
}