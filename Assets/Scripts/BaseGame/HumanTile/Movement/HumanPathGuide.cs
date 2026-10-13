using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
        [Header("Flow Field Refresh")]
        [SerializeField, Min(.02f)] private float flowRefreshCooldown = .1f;
        private bool routeNeedsRefresh;

        [Header("Congestion")]
        [SerializeField, Min(0f)] private float detourSearchCooldown = .5f;

        private HumanMovementContext context;
        private readonly HumanCongestionRoute congestion = new HumanCongestionRoute();

        private bool routeTargetValid, hasRouteSample, reportedBlock;
        private float nextRouteCheck, nextCongestionCheck, nextDetourSearchTime, searchStartedAt;
        private int observedGridVersion = -1;
        private int blockVersion;
        private Vector2Int observedGoal, observedCell;
        private Vector3 flowTarget, lookAheadTarget, observedTargetPosition, blockPosition, searchOrigin;

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;

        internal void Initialize(HumanMovementContext value) => context = value;

        internal bool IsNarrowPassage(Vector3 direction) => context.Human?.Owner?.NavigationGrid != null && Grid.IsNarrowPassage(context.Motor.Position, direction, context.Human);

        public void ResetPath()
        {
            routeNeedsRefresh = true;
            hasRouteSample = false;
            routeTargetValid = false;
            reportedBlock = false;
            nextRouteCheck = 0f;
            nextCongestionCheck = 0f;
            nextDetourSearchTime = 0f;
            congestion.Reset();
        }

        internal void ReportBlockedStep()
        {
            float threshold = Mathf.Max(.01f, Grid.WorldCellSize * .05f);
            if (reportedBlock && blockVersion == Grid.Version && (context.Motor.Position - blockPosition).sqrMagnitude < threshold * threshold) return;
            reportedBlock = true;

            if (congestion.Status == HumanCongestionRoute.State.Detour)
            {
                congestion.Reset();
                nextCongestionCheck = GameSpeed.Time + .1f;
            }

            blockPosition = context.Motor.Position;
            blockVersion = Grid.Version;
            routeNeedsRefresh = true;
        }

        public Vector3 GetDesiredDirection()
        {
            if (context == null || context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;
            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;
            Vector2Int cell = Grid.WorldToCell(position);
            Vector2Int goal = Grid.WorldToCell(target);
            ResetInvalidCongestion(target);
            if (congestion.TryWaypoint(position, out Vector3 detour)) return HumanMovementMath.FlatDirection(position, detour);

            float now = GameSpeed.Time;
            float tolerance = Mathf.Max(.01f, Grid.WorldCellSize * .05f);
            bool targetChanged = observedGoal != goal || (target - observedTargetPosition).sqrMagnitude > .000001f;
            bool reachedTarget = routeTargetValid && HumanMovementMath.FlatDistance(position, lookAheadTarget) <= tolerance;
            bool needsRefresh = routeNeedsRefresh || !routeTargetValid || observedGridVersion != Grid.Version || observedCell != cell;
            bool urgent = !hasRouteSample || targetChanged || reachedTarget;
            bool scheduled = needsRefresh && now >= nextRouteCheck && HumanUpdateManager.CanRefreshRoute(context.HumanId);

            if (urgent || scheduled)
            {
                Grid.Include(position);
                Grid.Include(target);
                float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);
                var pathfinder = context.Human.Owner.Pathfinder;
                routeTargetValid = pathfinder.TryGetSpreadFlowTarget(context.Human, position, target, radius, out flowTarget);
                lookAheadTarget = routeTargetValid ? pathfinder.GetLookAheadTarget(context.Human, position, target, flowTarget, radius) : position;
                hasRouteSample = true;
                routeNeedsRefresh = false;
                nextRouteCheck = now + Mathf.Max(.02f, flowRefreshCooldown);
                observedGridVersion = Grid.Version;
                observedGoal = goal;
                observedCell = cell;
                observedTargetPosition = target;
            }

            return routeTargetValid ? HumanMovementMath.FlatDirection(position, lookAheadTarget) : Vector3.zero;
        }

        internal void ResolveCongestion(List<HumanOrcaMath.Agent> snapshot, List<HumanCongestionRoute.Reservation> reservations, ref int budget, ref Vector3 preferred, out bool allowQueue)
        {
            allowQueue = false;
            if (context.Target == null || context.Human?.Owner?.NavigationGrid == null) return;
            float now = GameSpeed.Time;
            float speed = preferred.magnitude;
            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;
            float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + context.Sensor.ScaledCollisionSkin;
            float horizon = Mathf.Max(.2f, context.Steering.timeHorizon * 2f);
            ResetInvalidCongestion(target);

            if (congestion.Status == HumanCongestionRoute.State.Searching && (HumanMovementMath.FlatDistance(position, searchOrigin) > Grid.WorldCellSize || now - searchStartedAt > Mathf.Max(1f, horizon * 2f)))
            {
                congestion.Reset();
                nextCongestionCheck = 0f;
            }

            if (speed < .05f) return;

            if (congestion.Status != HumanCongestionRoute.State.Searching && congestion.Status != HumanCongestionRoute.State.Detour && now < nextDetourSearchTime)
            {
                allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
                return;
            }

            if (congestion.TryWaypoint(position, out Vector3 waypoint))
            {
                if (now >= nextCongestionCheck)
                {
                    nextCongestionCheck = now + .1f;

                    if (IsOccupied(waypoint, position, speed, radius, now, horizon, snapshot, reservations))
                    {
                        congestion.Reset();
                        routeNeedsRefresh = true;
                        return;
                    }
                }

                ApplyWaypoint(position, waypoint, speed, now, reservations, ref preferred);
                return;
            }

            if (congestion.Status != HumanCongestionRoute.State.Searching && now >= nextCongestionCheck && now >= nextDetourSearchTime)
            {
                float stagger = (math.hash(new uint2((uint)context.HumanId, 7u)) % 5u) * .02f;
                nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown) + stagger;
                nextCongestionCheck = now + .1f;

                if (routeTargetValid && IsOccupied(flowTarget, position, speed, radius, now, horizon, snapshot, reservations))
                {
                    Grid.Include(target);
                    congestion.Begin(Grid, context.Human, context.HumanId, position, target, flowTarget, radius, speed, horizon, snapshot, reservations, now);
                    searchOrigin = position;
                    searchStartedAt = now;
                }
                else congestion.Reset();
            }

            var previousStatus = congestion.Status;
            congestion.Advance(ref budget);

            if (previousStatus == HumanCongestionRoute.State.Searching && congestion.Status != HumanCongestionRoute.State.Searching)
            {
                nextDetourSearchTime = Mathf.Max(nextDetourSearchTime, now + Mathf.Max(0f, detourSearchCooldown));
                if (congestion.Status == HumanCongestionRoute.State.NoAlternative) nextCongestionCheck = now + Mathf.Max(.25f, horizon * .5f);
            }

            if (congestion.TryWaypoint(position, out waypoint))
            {
                if (IsOccupied(waypoint, position, speed, radius, now, horizon, snapshot, reservations))
                {
                    congestion.Reset();
                    return;
                }

                ApplyWaypoint(position, waypoint, speed, now, reservations, ref preferred);
            }

            allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
        }

        private void ResetInvalidCongestion(Vector3 target)
        {
            if (congestion.Status != HumanCongestionRoute.State.Clear && !congestion.Matches(Grid, target)) congestion.Reset();
        }

        private bool IsOccupied(Vector3 point, Vector3 position, float speed, float radius, float now, float horizon, List<HumanOrcaMath.Agent> snapshot, List<HumanCongestionRoute.Reservation> reservations)
        {
            float arrival = HumanMovementMath.FlatDistance(position, point) / speed;
            return HumanCongestionRoute.Occupied(point, arrival, radius, context.HumanId, snapshot, reservations, now, horizon);
        }

        private void ApplyWaypoint(Vector3 position, Vector3 waypoint, float speed, float now, List<HumanCongestionRoute.Reservation> reservations, ref Vector3 preferred)
        {
            float distance = HumanMovementMath.FlatDistance(position, waypoint);
            preferred = HumanMovementMath.FlatDirection(position, waypoint) * Mathf.Min(speed, distance / Mathf.Max(.001f, GameSpeed.FixedDeltaTime));
            Reserve(reservations, waypoint, speed, now);
        }

        internal void PublishReservation(List<HumanCongestionRoute.Reservation> reservations)
        {
            if (context.Target == null || congestion.Status != HumanCongestionRoute.State.Detour || !congestion.Matches(Grid, context.Target.ApproachPosition)) return;
            if (congestion.TryWaypoint(context.Motor.Position, out Vector3 point)) Reserve(reservations, point, Mathf.Max(.1f, context.Motor.ActualSpeed), GameSpeed.Time);
        }

        private void Reserve(List<HumanCongestionRoute.Reservation> reservations, Vector3 point, float speed, float now)
        {
            var value = new HumanCongestionRoute.Reservation { Id = context.HumanId, Position = new float2(point.x, point.z), Radius = context.Sensor.AgentRadius + context.Sensor.ScaledCollisionSkin, Arrival = now + HumanMovementMath.FlatDistance(context.Motor.Position, point) / Mathf.Max(.1f, speed) };

            for (int i = 0; i < reservations.Count; i++)
            {
                if (reservations[i].Id != value.Id) continue;
                reservations[i] = value;
                return;
            }

            reservations.Add(value);
        }

        public float GetSteeringDistance()
        {
            if (context.Target == null) return 0f;
            Vector3 position = context.Motor.Position;
            if (congestion.TryWaypoint(position, out Vector3 waypoint)) return HumanMovementMath.FlatDistance(position, waypoint);
            return routeTargetValid ? HumanMovementMath.FlatDistance(position, lookAheadTarget) : 0f;
        }
    }
}