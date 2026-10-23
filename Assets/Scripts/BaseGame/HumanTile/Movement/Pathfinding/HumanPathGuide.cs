using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed partial class HumanPathGuide : MonoBehaviour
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

        internal bool IsFollowingDetour => context != null && context.Target != null
            && congestion.Status == HumanCongestionRoute.State.Detour;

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

        public float GetSteeringDistance()
        {
            if (context.Target == null) return 0f;
            Vector3 position = context.Motor.Position;
            if (congestion.TryWaypoint(position, out Vector3 waypoint)) return HumanMovementMath.FlatDistance(position, waypoint);
            return routeTargetValid ? HumanMovementMath.FlatDistance(position, lookAheadTarget) : 0f;
        }

    }
}
