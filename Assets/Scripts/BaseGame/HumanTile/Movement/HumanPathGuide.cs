using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker DirectionMarker = new Unity.Profiling.ProfilerMarker("Human.Path.DesiredDirection");
#endif
        [Header("Flow Field Refresh")]
        [SerializeField, Min(.02f)] private float flowRefreshCooldown = .1f;

        [Header("Congestion")]
        [SerializeField, Min(0f)] private float detourSearchCooldown = .5f;
        [SerializeField, Range(1, 4)] private int densityLookAheadCells = 2;

        private const float DensityCheckInterval = .15f;
        private const float DensityThreshold = .6f;
        private float nextDensityCheck;

#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker DensityMarker = new Unity.Profiling.ProfilerMarker("Human.Path.DensityCheck");
#endif

        private HumanMovementContext context;
        private readonly HumanCongestionRoute congestion = new HumanCongestionRoute();

        private bool routeTargetValid, hasRouteSample, reportedBlock;
        private float nextRouteCheck, nextCongestionCheck, nextDetourSearchTime, searchStartedAt;
        private int blockVersion;
        private Vector2Int observedGoal;
        private Vector3 flowTarget, lookAheadTarget, observedTargetPosition, blockPosition, searchOrigin;

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;

        internal void Initialize(HumanMovementContext value) => context = value;

        internal bool IsNarrowPassage(Vector3 direction) => context.Human?.Owner?.NavigationGrid != null && Grid.IsNarrowPassage(context.Motor.Position, direction, context.Human);
        private bool usingDirectTarget;
        internal bool IsMovingDirectlyToCar => context != null && context.Target != null && routeTargetValid
            && usingDirectTarget && congestion.Status != HumanCongestionRoute.State.Detour;
        public void ResetPath()
        {
            hasRouteSample = false;
            routeTargetValid = false;
            reportedBlock = false;
            nextRouteCheck = 0f;
            nextCongestionCheck = 0f;
            float stagger = (math.hash(new uint2(unchecked((uint)context.HumanId), 7u)) % 1000u) / 1000f;
            nextDensityCheck = GameSpeed.Time + stagger * DensityCheckInterval;
            nextDetourSearchTime = 0f;
            congestion.Reset();
            usingDirectTarget = false;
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
        }

        public Vector3 GetDesiredDirection()
        {
#if ENABLE_PROFILER
            using var profileScope = DirectionMarker.Auto();
#endif
            if (context == null || context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;
            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;
            Vector2Int goal = Grid.WorldToCell(target);
            ResetInvalidCongestion(target);
            if (congestion.TryWaypoint(position, out Vector3 detour)) return HumanMovementMath.FlatDirection(position, detour);

            float now = GameSpeed.Time;
            float tolerance = Mathf.Max(.01f, Grid.WorldCellSize * .05f);
            bool targetChanged = observedGoal != goal || (target - observedTargetPosition).sqrMagnitude > .000001f;
            bool reachedTarget = routeTargetValid && HumanMovementMath.FlatDistance(position, lookAheadTarget) <= tolerance;
            bool urgent = !hasRouteSample || targetChanged || reachedTarget;
            bool scheduled = now >= nextRouteCheck && HumanUpdateManager.CanRefreshRoute(context.HumanId);

            if (urgent || scheduled)
            {
                Grid.Include(position);
                Grid.Include(target);
                float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);
                var pathfinder = context.Human.Owner.Pathfinder;
                usingDirectTarget = Grid.CanTraverseRadius(position, target, context.Human, radius);
                if (usingDirectTarget)
                {
                    flowTarget = target;
                    lookAheadTarget = target;
                    routeTargetValid = true;
                }
                else
                {
                    routeTargetValid = pathfinder.TryGetSpreadFlowTarget(context.Human, position, target, radius, out flowTarget);
                    lookAheadTarget = routeTargetValid ? pathfinder.GetLookAheadTarget(context.Human, position, target, flowTarget, radius) : position;
                }
                hasRouteSample = true;
                nextRouteCheck = now + Mathf.Max(.02f, flowRefreshCooldown);
                observedGoal = goal;
                observedTargetPosition = target;
            }

            return routeTargetValid ? HumanMovementMath.FlatDirection(position, lookAheadTarget) : Vector3.zero;
        }

        internal void ResolveCongestion(List<HumanOrcaMath.Agent> snapshot, List<HumanCongestionRoute.Reservation> reservations, HumanCrowdDensity density, ref int budget, ref Vector3 preferred, out bool allowQueue)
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
                        return;
                    }
                }

                ApplyWaypoint(position, waypoint, speed, now, reservations, ref preferred);
                return;
            }

            if (congestion.Status != HumanCongestionRoute.State.Searching)
            {
                if (now < nextDensityCheck || now < nextDetourSearchTime)
                {
                    allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
                    return;
                }

                nextDensityCheck = now + DensityCheckInterval;

                if (!IsDenseAhead(density, position, target, out Vector3 crowdedStep))
                {
                    congestion.Reset();
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                    return;
                }

                Grid.Include(target);
                congestion.Begin(Grid, context.Human, context.HumanId, position, target, crowdedStep, radius, speed, horizon, snapshot, reservations, now);
                searchOrigin = position;
                searchStartedAt = now;

                if (congestion.Status == HumanCongestionRoute.State.NoAlternative)
                {
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                    allowQueue = true;
                    return;
                }
            }

            var previousStatus = congestion.Status;
            congestion.Advance(ref budget);

            if (previousStatus == HumanCongestionRoute.State.Searching)
            {
                bool finished = congestion.Status == HumanCongestionRoute.State.Detour || congestion.Status == HumanCongestionRoute.State.NoAlternative;

                if (finished)
                {
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                }
                else if (congestion.Status == HumanCongestionRoute.State.Deferred)
                {
                    nextDensityCheck = now + DensityCheckInterval;
                }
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

        private bool IsDenseAhead(HumanCrowdDensity density, Vector3 position, Vector3 target, out Vector3 crowdedStep)
        {
#if ENABLE_PROFILER
            using var marker = DensityMarker.Auto();
#endif

            crowdedStep = flowTarget;
            if (!routeTargetValid) return false;

            var pathfinder = context.Human.Owner.Pathfinder;
            Vector2Int start = Grid.WorldToCell(position);
            Vector2Int goal = Grid.WorldToCell(target);
            Vector2Int previous = start;
            Vector3 cursor = position;

            Vector3 center = Grid.CellWorld(start, position.y);
            Vector3 axisX = Grid.CellWorld(start + Vector2Int.right, position.y) - center;
            Vector3 axisY = Grid.CellWorld(start + Vector2Int.up, position.y) - center;
            float cellArea = Vector3.Cross(axisX, axisY).magnitude;
            if (cellArea <= .000001f) return false;

            float totalArea = 0f;
            float largestArea = 0f;
            int sampled = 0;
            int limit = Mathf.Clamp(densityLookAheadCells, 1, 4);

            for (int i = 0; i < limit; i++)
            {
                Vector3 next;
                if (usingDirectTarget)
                {
                    Vector3 direction = HumanMovementMath.FlatDirection(position, target);
                    float distance = HumanMovementMath.FlatDistance(position, target);
                    float sampleDistance = Mathf.Min(distance, Grid.WorldCellSize * (i + 1));
                    next = position + direction * sampleDistance;
                }
                else
                {
                    if (!pathfinder.TryGetFlowTarget(context.Human, cursor, target, out next)) break;
                }

                Vector2Int cell = Grid.WorldToCell(next);
                if (cell == previous || cell == start || cell == goal) break;

                float area = density.GetArea(Grid, cell);
                totalArea += area;
                sampled++;

                if (area > largestArea)
                {
                    largestArea = area;
                    crowdedStep = Grid.CellWorld(cell, position.y);
                }

                previous = cell;
                cursor = Grid.CellWorld(cell, position.y);
            }

            return sampled > 0 && totalArea >= cellArea * sampled * DensityThreshold;
        }
    }
}
