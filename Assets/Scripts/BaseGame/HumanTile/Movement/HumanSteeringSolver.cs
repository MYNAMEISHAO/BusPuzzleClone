using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanSteeringSolver
    {
        private readonly HumanMovementContext context;

        private Vector3 lastSelectedDirection;
        private int directionFlipCount;

        public HumanSteeringSolver(HumanMovementContext context)
        {
            this.context = context;
        }

        public Vector3 FindBestDirection(
            Vector3 desired,
            out float bestClearance,
            out int nearbyHumans)
        {
            Vector3 separation = context.Sensor.GetSeparation(
                out nearbyHumans
            );

            Vector3 previous = context.Motor.Direction;

            HumanMovementDebug.DrawSeparation(
                context,
                separation
            );

            Vector3 best = Vector3.zero;

            float bestScore = float.MinValue;
            float bestTargetScore = 0f;
            float bestClearanceScore = 0f;
            float bestContinuityScore = 0f;
            float bestSeparationScore = 0f;
            float bestCrowdScore = 0f;
            float bestSideScore = 0f;

            bestClearance = 0f;

            int count = Mathf.Max(
                5,
                context.Config.sampleCount
            );

            for (int i = 0; i < count; i++)
            {
                float angle = GetAngle(i, count);

                Vector3 direction =
                    Quaternion.AngleAxis(
                        angle,
                        Vector3.up
                    ) * desired;

                direction.y = 0f;

                if (direction.sqrMagnitude <= .001f)
                {
                    continue;
                }

                direction.Normalize();

                float clearance =
                    context.Sensor.GetClearance(direction);

                if (context.Config.debugSteeringSamples &&
                    HumanMovementDebug.IsEnabled(context))
                {
                    Color sampleColor =
                        clearance <= .001f
                            ? Color.red
                            : Color.gray;

                    Debug.DrawRay(
                        context.Transform.position +
                        Vector3.up * .1f,
                        direction *
                        context.Config.lookAhead,
                        sampleColor
                    );
                }

                if (clearance <= .001f)
                {
                    continue;
                }

                float targetScore =
                    HumanMovementMath.DotScore(
                        direction,
                        desired
                    );

                float continuityScore =
                    HumanMovementMath.DotScore(
                        direction,
                        previous
                    );

                float separationScore =
                    GetSeparationScore(
                        direction,
                        separation
                    );

                float crowdScore =
                    context.Sensor.GetCrowdScore(
                        direction
                    );

                float sideScore =
                    GetSideScore(angle);

                float score =
                    targetScore *
                    context.Config.targetWeight;

                score +=
                    clearance *
                    context.Config.clearanceWeight;

                score +=
                    continuityScore *
                    context.Config.continuityWeight;

                score +=
                    separationScore *
                    context.Config.separationWeight;

                score +=
                    crowdScore *
                    context.Config.crowdWeight;

                score +=
                    sideScore *
                    context.Config.sideBiasWeight;

                if (score <= bestScore)
                {
                    continue;
                }

                bestScore = score;
                best = direction;
                bestClearance = clearance;

                bestTargetScore = targetScore;
                bestClearanceScore = clearance;
                bestContinuityScore = continuityScore;
                bestSeparationScore = separationScore;
                bestCrowdScore = crowdScore;
                bestSideScore = sideScore;
            }

            DebugDirectionChange(
                best,
                desired,
                previous,
                separation,
                nearbyHumans,
                bestScore,
                bestTargetScore,
                bestClearanceScore,
                bestContinuityScore,
                bestSeparationScore,
                bestCrowdScore,
                bestSideScore
            );

            lastSelectedDirection = best;

            return best;
        }

        private void DebugDirectionChange(
            Vector3 best,
            Vector3 desired,
            Vector3 previous,
            Vector3 separation,
            int nearbyHumans,
            float total,
            float target,
            float clearance,
            float continuity,
            float separationScore,
            float crowd,
            float side)
        {
            if (!HumanMovementDebug.IsEnabled(context))
            {
                return;
            }

            if (best.sqrMagnitude <= .001f)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"STEERING FAIL | " +
                    $"Nearby={nearbyHumans} | " +
                    $"Separation={separation}"
                );

                return;
            }

            if (lastSelectedDirection.sqrMagnitude <= .001f)
            {
                return;
            }

            float angle = Vector3.Angle(
                lastSelectedDirection,
                best
            );

            if (angle <
                context.Config.debugTurnWarningAngle)
            {
                directionFlipCount = 0;
                return;
            }

            directionFlipCount++;

            HumanMovementDebug.Warning(
                context,
                $"STEERING FLIP #{directionFlipCount} | " +
                $"Angle={angle:F1}° | " +
                $"Desired={desired} | " +
                $"PreviousMotor={previous} | " +
                $"PreviousChoice={lastSelectedDirection} | " +
                $"NewChoice={best} | " +
                $"Separation={separation} | " +
                $"Nearby={nearbyHumans} | " +
                $"TOTAL={total:F2} | " +
                $"Target={target:F2} | " +
                $"Clear={clearance:F2} | " +
                $"Continuity={continuity:F2} | " +
                $"SeparationScore={separationScore:F2} | " +
                $"Crowd={crowd:F2} | " +
                $"Side={side:F2}"
            );
        }

        private float GetSeparationScore(
            Vector3 direction,
            Vector3 separation)
        {
            if (separation.sqrMagnitude <= .001f)
            {
                return .5f;
            }

            return HumanMovementMath.DotScore(
                direction,
                separation
            );
        }

        private float GetAngle(int index, int count)
        {
            if (index == 0)
            {
                return 0f;
            }

            int pair = (index + 1) / 2;

            float step =
                context.Config.maxAngle /
                Mathf.Max(1, count / 2);

            float angle = pair * step;

            return index % 2 == 1
                ? angle
                : -angle;
        }

        private float GetSideScore(float angle)
        {
            if (Mathf.Abs(angle) <= .001f)
            {
                return .5f;
            }

            bool preferred =
                context.SidePreference > 0
                    ? angle > 0f
                    : angle < 0f;

            return preferred ? 1f : 0f;
        }
    }
}