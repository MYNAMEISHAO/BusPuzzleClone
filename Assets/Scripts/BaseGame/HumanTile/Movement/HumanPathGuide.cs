using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
        [Min(.01f)] public float waypointReachDistance = .12f;

        private HumanMovementContext context;
        private readonly List<Vector2Int> path = new List<Vector2Int>();
        private readonly List<Vector2Int> recovery = new List<Vector2Int>();
        private int pathIndex;
        private int recoveryIndex;
        private int version = -1;
        private Vector2Int goal;
        private bool hasPath;
        public bool IsLocalMode { get; private set; }
        private float nextRetryTime;
        private float nextRouteCheck;
        private int observedGridVersion = -1;
        private Vector2Int observedGoal;
        private bool routeDirectionValid;
        private bool wallBlocked;
        private bool reportedBlock;
        private Vector3 lastBlockPosition;
        private int lastBlockVersion = -1;
        private float bestDistance = float.MaxValue;
        private float lastProgressTime;

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;
        private float ReachDistance => Mathf.Min(context.PathGuide.waypointReachDistance, Grid.WorldCellSize * .2f);

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        public void ResetPath()
        {
            nextRouteCheck = 0f;
            routeDirectionValid = false;
            wallBlocked = reportedBlock = false;
            IsLocalMode = false;
            path.Clear();
            recovery.Clear();
            pathIndex = 0;
            recoveryIndex = 0;
            version = -1;
            hasPath = false;
            nextRetryTime = 0f;
            ResetProgress();
        }

        internal void ReportBlockedStep()
        {
            wallBlocked = true;
            Vector3 position = context.Motor.Position;
            float progress = Mathf.Max(.01f, ReachDistance * .5f);
            if (reportedBlock && lastBlockVersion == Grid.Version
                && (position - lastBlockPosition).sqrMagnitude < progress * progress) return;
            reportedBlock = true;
            lastBlockPosition = position;
            lastBlockVersion = Grid.Version;
            routeDirectionValid = false;
            nextRouteCheck = nextRetryTime = 0f;
        }

        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null)
                return Vector3.zero;
            var targetCell = Grid.WorldToCell(context.Target.ApproachPosition);
            bool reached = !IsLocalMode && hasPath &&
                ((recoveryIndex < recovery.Count && DistanceTo(recovery[recoveryIndex]) <= ReachDistance)
                || (recoveryIndex >= recovery.Count && pathIndex < path.Count && DistanceTo(path[pathIndex]) <= ReachDistance));
            if (routeDirectionValid && !reached && GameSpeed.Time < nextRouteCheck
                && observedGridVersion == Grid.Version && observedGoal == targetCell)
                return HumanMovementMath.FlatDirection(context.Motor.Position,
                    IsLocalMode ? context.Target.ApproachPosition : GetWaypoint());
            Vector3 desired = RecalculateDirection();
            nextRouteCheck = GameSpeed.Time + .1f;
            observedGridVersion = Grid.Version;
            observedGoal = targetCell;
            routeDirectionValid = desired.sqrMagnitude > .000001f;
            return desired;
        }

        private Vector3 RecalculateDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;
            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;
            UpdateMovementMode(target);
            if (IsLocalMode)
                return HumanMovementMath.FlatDirection(position, target);
            Grid.Include(position);
            Grid.Include(target);
            Vector2Int targetCell = Grid.WorldToCell(target);
            if (hasPath && goal != targetCell) hasPath = false;
            if (version != Grid.Version)
            {
                version = Grid.Version;
                for (int i = pathIndex; i < path.Count; i++)
                {
                    if (!Grid.IsWalkable(path[i], context.Human)) hasPath = false;
                }
                recovery.Clear();
                recoveryIndex = 0;
                nextRetryTime = 0f;
            }
            if (!hasPath)
            {
                if (GameSpeed.Time < nextRetryTime) return Vector3.zero;
                nextRetryTime = GameSpeed.Time + .5f;
                goal = targetCell;
                hasPath = BuildPath(goal, path);
                pathIndex = 0;
                recovery.Clear();
                recoveryIndex = 0;
                ResetProgress();
                if (!hasPath)
                {
                    return Vector3.zero;
                }
            }
            SkipVisibleWaypoints();
            while (recoveryIndex < recovery.Count && DistanceTo(recovery[recoveryIndex]) <= ReachDistance)
            {
                recoveryIndex++;
                ResetProgress();
            }
            if (recoveryIndex >= recovery.Count)
            {
                recovery.Clear();
                recoveryIndex = 0;
                while (pathIndex < path.Count && DistanceTo(path[pathIndex]) <= ReachDistance)
                {
                    pathIndex++;
                    ResetProgress();
                }
            }
            Vector3 waypoint = GetWaypoint();
            float distance = HumanMovementMath.FlatDistance(position, waypoint);
            if (distance < bestDistance - .01f)
            {
                bestDistance = distance;
                lastProgressTime = GameSpeed.Time;
            }
            bool blocked = !Grid.CanTraverse(position, waypoint, context.Human)
                || (wallBlocked && !CanMoveDirectly(waypoint));
            wallBlocked = false;
            bool stalled = GameSpeed.Time - lastProgressTime > 1.5f;
            if (blocked || stalled)
            {
                if (GameSpeed.Time < nextRetryTime) return Vector3.zero;
                nextRetryTime = GameSpeed.Time + .5f;
                Vector2Int waypointCell = pathIndex < path.Count ? path[pathIndex] : goal;
                bool recovered = BuildPath(waypointCell, recovery);
                recoveryIndex = 0;
                ResetProgress();

                if (!recovered) return Vector3.zero;
                waypoint = GetWaypoint();
            }
            if (HumanMovementDebug.IsEnabled(context)) Debug.DrawLine(position + Vector3.up * .7f, waypoint + Vector3.up * .7f, Color.cyan);
            return HumanMovementMath.FlatDirection(position, waypoint);
        }

        private void UpdateMovementMode(Vector3 target)
        {
            bool useLocal = context.Sensor.HasClearWallPath(target);
            if (useLocal == IsLocalMode) return;
            // Discard stale grid paths on either transition. The next grid tick rebuilds.
            ResetPath();
            IsLocalMode = useLocal;
        }
        public float GetSteeringDistance()
        {
            if (IsLocalMode)
                return context.Target != null
                    ? HumanMovementMath.FlatDistance(context.Motor.Position, context.Target.ApproachPosition) : 0f;
            if (!hasPath) return 0f;
            return HumanMovementMath.FlatDistance(context.Motor.Position, GetWaypoint());
        }

        private bool BuildPath(Vector2Int target, List<Vector2Int> result)
        {
            Vector2Int start = Grid.WorldToCell(context.Motor.Position);
            if (!context.Human.Owner.Pathfinder.TryBuildPath(context.Human, start, target, result)) return false;
            if (DistanceTo(start) > ReachDistance) result.Insert(0, start);
            return true;
        }

        private Vector3 GetWaypoint()
        {
            if (recoveryIndex < recovery.Count) return Grid.CellWorld(recovery[recoveryIndex], context.Motor.Position.y);
            if (pathIndex < path.Count) return Grid.CellWorld(path[pathIndex], context.Motor.Position.y);
            return context.Target.ApproachPosition;
        }

        private float DistanceTo(Vector2Int cell)
        {
            return HumanMovementMath.FlatDistance(context.Motor.Position, Grid.CellWorld(cell, context.Motor.Position.y));
        }

        private void ResetProgress()
        {
            bestDistance = float.MaxValue;
            lastProgressTime = GameSpeed.Time;
        }
        private void SkipVisibleWaypoints()
        {
            Vector3 position = context.Motor.Position;

            // Chọn waypoint xa nhất có thể đi thẳng tới trong 6 ô tiếp theo.
            int lastIndex = Mathf.Min(pathIndex + 6, path.Count - 1);

            for (int i = lastIndex; i >= pathIndex; i--)
            {
                Vector3 waypoint = Grid.CellWorld(path[i], position.y);
                if (!CanMoveDirectly(waypoint)) continue;

                bool changed = i != pathIndex || recovery.Count > 0;
                pathIndex = i;
                recovery.Clear();
                recoveryIndex = 0;
                if (changed) ResetProgress();
                return;
            }

            // Nếu đang đi đường phục hồi, cũng cho phép bỏ qua điểm trung gian.
            int lastRecoveryIndex = Mathf.Min(recoveryIndex + 6, recovery.Count - 1);

            for (int i = lastRecoveryIndex; i > recoveryIndex; i--)
            {
                Vector3 waypoint = Grid.CellWorld(recovery[i], position.y);
                if (!CanMoveDirectly(waypoint)) continue;

                recoveryIndex = i;
                ResetProgress();
                return;
            }
        }

        private bool CanMoveDirectly(Vector3 waypoint)
        {
            Vector3 position = context.Motor.Position;
            waypoint.y = position.y;

            // Không đi xuyên ô đang bị chặn hoặc cắt chéo góc bị chắn.
            if (!Grid.CanTraverse(position, waypoint, context.Human)) return false;

            Vector3 delta = waypoint - position;
            float distance = delta.magnitude;
            if (distance <= .001f) return true;

            // Kiểm tra thêm collider bằng bán kính dò của human.
            Vector3 direction = delta / distance;
            float allowed = context.Sensor.GetAllowedDistance(direction, distance);
            return allowed >= distance - .0001f;
        }
    }
}
