using UnityEngine;
using UnityEngine.Serialization;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
        [FormerlySerializedAs("flowRefreshCooldown")]
        [SerializeField, Min(.02f)] private float routeRefreshCooldown = .1f;
        [SerializeField, Min(.05f)] private float detourSearchCooldown = .5f;
        [SerializeField, Range(1, 4)] private int densityLookAheadCells = 2;

        private HumanMovementContext context;
        private Vector3 waypoint, target, crowdedPoint;
        private bool hasTarget, hasWaypoint, dirty, crowded;
        private int eventVersion, submittedEvent, ticket, observedCompletion;
        private float nextCheck, nextDensityCheck;

        internal bool AllowQueue { get; private set; }

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;
        private HumanGridPathfinder Pathfinder => context.Human.Owner.Pathfinder;

        internal void Initialize(HumanMovementContext value) => context = value;

        public void ResetPath()
        {
            hasTarget = hasWaypoint = dirty = crowded = false;
            AllowQueue = false;
            eventVersion = submittedEvent = ticket = observedCompletion = 0;
            nextCheck = 0f;
            nextDensityCheck = GameSpeed.Time + (unchecked((uint)context.HumanId) % 7u) * .015f;
        }

        private void MarkDirty()
        {
            dirty = true;

            unchecked
            {
                eventVersion++;
            }
        }

        internal void ReportBlockedStep() => MarkDirty();

        internal void ReportAvoidance(Vector3 preferred, Vector3 velocity)
        {
            preferred.y = velocity.y = 0f;

            if (preferred.sqrMagnitude < .0001f || velocity.sqrMagnitude < .0001f) return;

            // Lệch trên khoảng 10 độ mới ghi nhận.
            // Chỉ giảm tốc hoặc nhiễu góc rất nhỏ không tạo yêu cầu.
            if (Vector3.Dot(preferred.normalized, velocity.normalized) < .9848078f) MarkDirty();
        }

        internal bool IsNarrowPassage(Vector3 direction)
        {
            return context.Human?.Owner?.NavigationGrid != null && Grid.IsNarrowPassage(context.Motor.Position, direction, context.Human);
        }

        public Vector3 GetDesiredDirection()
        {
            if (context?.Human?.Owner?.NavigationGrid == null || context.Target == null) return Vector3.zero;

            Vector3 destination = context.Target.ApproachPosition;

            if (!hasTarget || HumanMovementMath.FlatDistance(destination, target) > .0001f)
            {
                ResetPath();
                target = destination;
                hasTarget = true;
            }

            Vector3 position = context.Motor.Position;

            hasWaypoint = Pathfinder.TryGetSteeringTarget(context.Human, position, target, out waypoint);

            float now = GameSpeed.Time;

            if (Pathfinder.TryGetCompletion(context.Human, out int completed, out float completedAt, out bool succeeded) && completed != observedCompletion)
            {
                observedCompletion = completed;
                AllowQueue = !succeeded;
                nextCheck = completedAt + Mathf.Max(.05f, detourSearchCooldown) + (unchecked((uint)context.HumanId) % 7u) * .015f;

                // Không xóa những lần né phát sinh sau lúc gửi yêu cầu.
                dirty = eventVersion != submittedEvent;
            }

            if (!Pathfinder.IsSearchPending(context.Human) && now >= nextCheck)
            {
                bool needs = dirty || Pathfinder.NeedsRepath(context.Human, position, target);

                if (needs)
                {
                    bool avoid = crowded && now <= nextDensityCheck + Mathf.Max(.1f, routeRefreshCooldown);
                    int newTicket = ticket + 1;

                    if (Pathfinder.RequestRepath(context.Human, target, newTicket, avoid, crowdedPoint))
                    {
                        ticket = newTicket;
                        submittedEvent = eventVersion;
                    }
                }
                else
                {
                    nextCheck = now + Mathf.Max(.05f, detourSearchCooldown);
                }
            }

            return hasWaypoint ? HumanMovementMath.FlatDirection(position, waypoint) : Vector3.zero;
        }

        internal void EvaluateDensity(HumanCrowdDensity density)
        {
            if (context.Target == null || context.Human?.Owner?.NavigationGrid == null) return;

            float now = GameSpeed.Time;

            if (now < nextDensityCheck) return;

            nextDensityCheck = now + Mathf.Max(.1f, routeRefreshCooldown);
            crowded = false;

            Vector3 position = context.Motor.Position;
            Vector2Int start = Grid.WorldToCell(position);
            Vector2Int goal = Grid.WorldToCell(context.Target.ApproachPosition);
            Vector3 center = Grid.CellWorld(start, position.y);
            Vector3 x = Grid.CellWorld(start + Vector2Int.right, position.y) - center;
            Vector3 z = Grid.CellWorld(start + Vector2Int.up, position.y) - center;
            float area = Vector3.Cross(x, z).magnitude;

            if (area <= .000001f) return;

            float total = 0f;
            float largest = 0f;
            int samples = 0;

            for (int i = 1; i <= Mathf.Clamp(densityLookAheadCells, 1, 4); i++)
            {
                if (!Pathfinder.TryGetAheadSample(context.Human, position, i, out Vector3 point)) break;

                Vector2Int cell = Grid.WorldToCell(point);

                if (cell == goal) break;
                if (cell == start) continue;

                float occupied = density.GetArea(Grid, cell);
                total += occupied;
                samples++;

                if (occupied <= largest) continue;

                largest = occupied;
                crowdedPoint = Grid.CellWorld(cell, position.y);
            }

            crowded = samples > 0 && total >= area * samples * .6f;

            if (crowded) MarkDirty();
        }

        public float GetSteeringDistance()
        {
            return hasWaypoint && context.Target != null ? HumanMovementMath.FlatDistance(context.Motor.Position, waypoint) : 0f;
        }
    }
}