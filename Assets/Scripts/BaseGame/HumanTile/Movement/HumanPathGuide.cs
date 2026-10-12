using UnityEngine;
using System.Collections.Generic;
using Unity.Mathematics;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
        private HumanMovementContext context;
        private float nextRouteCheck;
        private int observedGridVersion = -1;
        private Vector2Int observedGoal, observedCell;
        private bool routeTargetValid;
        private Vector3 flowTarget;
        private Vector3 lookAheadTarget;
        private Vector3 observedTargetPosition;
        private bool reportedBlock;
        private Vector3 blockPosition;
        private int blockVersion;
        private readonly HumanCongestionRoute congestion = new HumanCongestionRoute();
        private float nextCongestionCheck;
        private Vector3 searchOrigin;
        private float searchStartedAt;

        [Header("Congestion")]
        [SerializeField, Min(0f)]
        private float detourSearchCooldown = 0.5f;

        private float nextDetourSearchTime;
        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;
        internal bool IsNarrowPassage(Vector3 direction) => context.Human?.Owner?.NavigationGrid != null
            && Grid.IsNarrowPassage(context.Motor.Position, direction, context.Human);
        internal void Initialize(HumanMovementContext value) => context = value;
        public void ResetPath()
        {
            nextRouteCheck = 0;
            routeTargetValid = reportedBlock = false;
            congestion.Reset();
            nextCongestionCheck = 0;
            nextDetourSearchTime = 0f;
        }
        internal void ReportBlockedStep()
        {
            float threshold = Mathf.Max(.01f, Grid.WorldCellSize * .05f);
            if (reportedBlock && blockVersion == Grid.Version &&
                (context.Motor.Position - blockPosition).sqrMagnitude < threshold * threshold) return;
            reportedBlock = true;
            if (congestion.Status == HumanCongestionRoute.State.Detour)
            {
                congestion.Reset();
                nextCongestionCheck = GameSpeed.Time + .1f;
            }
            blockPosition = context.Motor.Position;
            blockVersion = Grid.Version;
            routeTargetValid = false;
            nextRouteCheck = 0;
        }
        public Vector3 GetDesiredDirection()
        {
            if (context == null ||
                context.Human == null ||
                context.Target == null ||
                context.Human.Owner?.NavigationGrid == null)
            {
                return Vector3.zero;
            }

            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;

            Vector2Int cell = Grid.WorldToCell(position);
            Vector2Int goal = Grid.WorldToCell(target);

            if (congestion.Status != HumanCongestionRoute.State.Clear &&
                !congestion.Matches(Grid, target))
            {
                congestion.Reset();
            }

            // Đường vòng vẫn dùng waypoint đã được kiểm tra của nó.
            if (congestion.TryWaypoint(position, out Vector3 detour))
            {
                return HumanMovementMath.FlatDirection(position, detour);
            }

            float now = GameSpeed.Time;

            bool gridChanged = observedGridVersion != Grid.Version;
            bool cellChanged = observedCell != cell;

            // Xe có thể đổi vị trí nhưng vẫn ở cùng một ô.
            bool targetChanged =
                observedGoal != goal ||
                (target - observedTargetPosition).sqrMagnitude > .000001f;

            float reachTolerance = Mathf.Max(.01f, Grid.WorldCellSize * .05f);

            bool reachedLookAhead =
                routeTargetValid &&
                HumanMovementMath.FlatDistance(position, lookAheadTarget)
                    <= reachTolerance;

            // Khi đã có điểm hợp lệ, không tính lại theo timer mỗi 0.1 giây.
            // Timer chỉ dùng để hạn chế việc thử lại khi không tìm được đường.
            bool retryMissingRoute =
                !routeTargetValid && now >= nextRouteCheck;

            if (gridChanged ||
                cellChanged ||
                targetChanged ||
                reachedLookAhead ||
                retryMissingRoute)
            {
                Grid.Include(position);
                Grid.Include(target);

                float radius =
                    Mathf.Max(
                        context.Sensor.AgentRadius,
                        context.Sensor.ScaledProbeRadius) +
                    Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);

                // Giữ ô kế tiếp cho ResolveCongestion.
                routeTargetValid =
                    context.Human.Owner.Pathfinder.TryGetSpreadFlowTarget(
                        context.Human,
                        position,
                        target,
                        radius,
                        out flowTarget);

                if (routeTargetValid)
                {
                    lookAheadTarget =
                        context.Human.Owner.Pathfinder.GetLookAheadTarget(
                            context.Human,
                            position,
                            target,
                            flowTarget,
                            radius);
                }
                else
                {
                    lookAheadTarget = position;
                }

                nextRouteCheck = now + .1f;
                observedGridVersion = Grid.Version;
                observedGoal = goal;
                observedCell = cell;
                observedTargetPosition = target;
            }

            if (!routeTargetValid)
                return Vector3.zero;

            return HumanMovementMath.FlatDirection(position, lookAheadTarget);
        }
        internal void ResolveCongestion(List<HumanOrcaMath.Agent> snapshot,
            List<HumanCongestionRoute.Reservation> reservations, ref int budget, ref Vector3 preferred, out bool allowQueue)
        {
            allowQueue = false;
            if (context.Target == null || context.Human?.Owner?.NavigationGrid == null) return;
            float now = GameSpeed.Time, speed = preferred.magnitude;
            Vector3 position = context.Motor.Position, target = context.Target.ApproachPosition;
            float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + context.Sensor.ScaledCollisionSkin;
            float horizon = Mathf.Max(.2f, context.Steering.timeHorizon * 2f);
            if (congestion.Status != HumanCongestionRoute.State.Clear && !congestion.Matches(Grid, target)) congestion.Reset();
            if (congestion.Status == HumanCongestionRoute.State.Searching
                && (HumanMovementMath.FlatDistance(position, searchOrigin) > Grid.WorldCellSize
                    || now - searchStartedAt > Mathf.Max(1f, horizon * 2f)))
            { congestion.Reset(); nextCongestionCheck = 0; }
            if (speed < .05f) return;
            if (congestion.Status != HumanCongestionRoute.State.Searching &&
                congestion.Status != HumanCongestionRoute.State.Detour &&
                now < nextDetourSearchTime)
            {
                allowQueue =
                    congestion.Status == HumanCongestionRoute.State.NoAlternative;
                return;
            }
            // Keep the selected route while the closest same-lane leader is progressing.
            // A stopped leader does not suppress the congestion search.
            if (IsNarrowPassage(preferred))
            {
                var self = new HumanOrcaMath.Agent { Position = new float2(position.x, position.z), Radius = radius };
                float2 heading = new float2(preferred.x, preferred.z);
                float nearest = float.PositiveInfinity;
                bool progressing = false;
                for (int i = 0; i < snapshot.Count; i++)
                {
                    var other = snapshot[i];
                    if (other.Id == context.HumanId) continue;
                    float2 offset = other.Position - self.Position;
                    float ahead = math.dot(offset, math.normalizesafe(heading));
                    if (ahead <= 0 || ahead >= nearest || ahead > (radius + other.Radius) * 3f
                        || math.abs(HumanOrcaMath.Det(math.normalizesafe(heading), offset)) >= (radius + other.Radius) * .8f) continue;
                    nearest = ahead;
                    progressing = HumanOrcaMath.MovingLeader(self, other, heading, out _, out _);
                }
                if (progressing)
                {
                    if (congestion.Status != HumanCongestionRoute.State.Detour) congestion.Reset();
                    nextCongestionCheck = now + .1f;
                    return;
                }
            }

            if (congestion.TryWaypoint(position, out Vector3 waypoint))
            {
                if (now >= nextCongestionCheck)
                {
                    nextCongestionCheck = now + .1f;
                    float arrival = HumanMovementMath.FlatDistance(position, waypoint) / speed;
                    if (HumanCongestionRoute.Occupied(waypoint, arrival, radius, context.HumanId, snapshot, reservations, now, horizon))
                    {
                        congestion.Reset();
                        routeTargetValid = false; // Refresh base flow before selecting another route.
                        return;
                    }
                }
                if (congestion.Status == HumanCongestionRoute.State.Detour)
                {
                    preferred = HumanMovementMath.FlatDirection(position, waypoint) * Mathf.Min(speed,
                        HumanMovementMath.FlatDistance(position, waypoint) / Mathf.Max(.001f, GameSpeed.FixedDeltaTime));
                    Reserve(reservations, waypoint, speed, now);
                    return;
                }
            }
            if (congestion.Status != HumanCongestionRoute.State.Searching &&
                now >= nextCongestionCheck &&
                now >= nextDetourSearchTime)
            {
                // Lệch nhẹ theo ID để các Human không kiểm tra lại cùng lúc.
                float stagger =
                    (math.hash(new uint2((uint)context.HumanId, 7u)) % 5u) * .02f;

                nextDetourSearchTime =
                    now + Mathf.Max(0f, detourSearchCooldown) + stagger;

                nextCongestionCheck = now + .1f;
                Vector3 step = flowTarget;
                float arrival = HumanMovementMath.FlatDistance(position, step) / speed;
                if (routeTargetValid && HumanCongestionRoute.Occupied(step, arrival, radius,
                    context.HumanId, snapshot, reservations, now, horizon))
                {
                    Grid.Include(target);
                    congestion.Begin(Grid, context.Human, context.HumanId, position, target, step,
                        radius, speed, horizon, snapshot, reservations, now);
                    searchOrigin = position;
                    searchStartedAt = now;
                }
                else congestion.Reset();
            }
            var previousStatus = congestion.Status;
            congestion.Advance(ref budget);
            if (previousStatus == HumanCongestionRoute.State.Searching &&
                congestion.Status != HumanCongestionRoute.State.Searching)
            {
                nextDetourSearchTime = Mathf.Max(nextDetourSearchTime,now + Mathf.Max(0f, detourSearchCooldown));
            }
            if (previousStatus == HumanCongestionRoute.State.Searching
                && congestion.Status == HumanCongestionRoute.State.NoAlternative)
                nextCongestionCheck = now + Mathf.Max(.25f, horizon * .5f);
            if (congestion.TryWaypoint(position, out waypoint))
            {
                // Revalidate against this step's snapshot/reservations before accepting a stale search result.
                float arrival = HumanMovementMath.FlatDistance(position, waypoint) / speed;
                if (HumanCongestionRoute.Occupied(waypoint, arrival, radius, context.HumanId, snapshot, reservations, now, horizon))
                { congestion.Reset(); return; }
                preferred = HumanMovementMath.FlatDirection(position, waypoint) * Mathf.Min(speed,
                    HumanMovementMath.FlatDistance(position, waypoint) / Mathf.Max(.001f, GameSpeed.FixedDeltaTime));
                Reserve(reservations, waypoint, speed, now);
            }
            allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
        }
        internal void PublishReservation(List<HumanCongestionRoute.Reservation> reservations)
        {
            if (context.Target != null && congestion.Status == HumanCongestionRoute.State.Detour
                && congestion.Matches(Grid, context.Target.ApproachPosition)
                && congestion.TryWaypoint(context.Motor.Position, out Vector3 point))
                Reserve(reservations, point, Mathf.Max(.1f, context.Motor.ActualSpeed), GameSpeed.Time);
        }
        private void Reserve(List<HumanCongestionRoute.Reservation> reservations, Vector3 point, float speed, float now)
        {
            var value = new HumanCongestionRoute.Reservation { Id = context.HumanId, Position = new float2(point.x, point.z),
                Radius = context.Sensor.AgentRadius + context.Sensor.ScaledCollisionSkin,
                Arrival = now + HumanMovementMath.FlatDistance(context.Motor.Position, point) / Mathf.Max(.1f, speed) };
            for (int i = 0; i < reservations.Count; i++)
                if (reservations[i].Id == value.Id) { reservations[i] = value; return; }
            reservations.Add(value);
        }
        public float GetSteeringDistance()
        {
            if (context.Target == null)
                return 0f;

            Vector3 position = context.Motor.Position;

            if (congestion.TryWaypoint(position, out Vector3 waypoint))
            {
                return HumanMovementMath.FlatDistance(position, waypoint);
            }

            if (!routeTargetValid)
                return 0f;

            return HumanMovementMath.FlatDistance(position, lookAheadTarget);
        }
    }
}
