using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanPathGuide
    {
        private readonly HumanMovementContext context;
        private readonly List<Vector2Int> path = new List<Vector2Int>();
        private readonly List<Vector2Int> recovery = new List<Vector2Int>();
        private int pathIndex;
        private int recoveryIndex;
        private int version = -1;
        private Vector2Int goal;
        private bool hasPath;
        public bool IsLocalMode { get; private set; }
        private float nextRetryTime;
        private float bestDistance = float.MaxValue;
        private float lastProgressTime;

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;
        private float ReachDistance => Mathf.Min(context.Config.waypointReachDistance, Grid.WorldCellSize * .2f);
        public Vector2Int? TargetCell => !IsLocalMode && hasPath ? pathIndex < path.Count ? path[pathIndex] : goal : (Vector2Int?)null;

        public HumanPathGuide(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            Reset();
        }

        public void Reset()
        {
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

        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;
            Vector3 position = context.Transform.position;
            Vector3 target = context.Target.ApproachPosition;
            UpdateMovementMode(position);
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
                    HumanMovementDebug.Warning(context, "GRID: no path to car; waiting for a free route.");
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
            bool blocked = !Grid.CanTraverse(position, waypoint, context.Human);
            bool stalled = GameSpeed.Time - lastProgressTime > 1.5f;
            if (blocked || stalled)
            {
                if (GameSpeed.Time < nextRetryTime) return Vector3.zero;
                nextRetryTime = GameSpeed.Time + .5f;
                Vector2Int waypointCell = pathIndex < path.Count ? path[pathIndex] : goal;
                bool recovered = BuildPath(waypointCell, recovery);
                recoveryIndex = 0;
                ResetProgress();
                context.Motor.Stop();
                if (!recovered) return Vector3.zero;
                waypoint = GetWaypoint();
            }
            if (HumanMovementDebug.IsEnabled(context)) Debug.DrawLine(position + Vector3.up * .7f, waypoint + Vector3.up * .7f, Color.cyan);
            return HumanMovementMath.FlatDirection(position, waypoint);
        }

        private void UpdateMovementMode(Vector3 position)
        {
            TileHuman[,] humans = context.Human.Owner.Grid;
            if (humans == null) return;
            Vector2Int cell = Grid.WorldToCell(position);
            int width = humans.GetLength(0);
            int height = humans.GetLength(1);
            bool inside = cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
            bool beyondMargin = cell.x < -1 || cell.y < -1 || cell.x > width || cell.y > height;
            bool useLocal = IsLocalMode ? !inside : beyondMargin;
            if (useLocal == IsLocalMode) return;
            // Discard stale grid paths on either transition. The next grid tick rebuilds.
            Reset();
            IsLocalMode = useLocal;
        }
        public float GetSteeringDistance()
        {
            if (IsLocalMode)
                return context.Target != null
                    ? HumanMovementMath.FlatDistance(context.Transform.position, context.Target.ApproachPosition) : 0f;
            if (!hasPath) return 0f;
            return HumanMovementMath.FlatDistance(context.Transform.position, GetWaypoint());
        }

        private bool BuildPath(Vector2Int target, List<Vector2Int> result)
        {
            Vector2Int start = Grid.WorldToCell(context.Transform.position);
            if (!context.Human.Owner.Pathfinder.TryBuildPath(context.Human, start, target, result)) return false;
            if (DistanceTo(start) > ReachDistance) result.Insert(0, start);
            return true;
        }

        private Vector3 GetWaypoint()
        {
            if (recoveryIndex < recovery.Count) return Grid.CellWorld(recovery[recoveryIndex], context.Transform.position.y);
            if (pathIndex < path.Count) return Grid.CellWorld(path[pathIndex], context.Transform.position.y);
            return context.Target.ApproachPosition;
        }

        private float DistanceTo(Vector2Int cell)
        {
            return HumanMovementMath.FlatDistance(context.Transform.position, Grid.CellWorld(cell, context.Transform.position.y));
        }

        private void ResetProgress()
        {
            bestDistance = float.MaxValue;
            lastProgressTime = GameSpeed.Time;
        }
        private void SkipVisibleWaypoints()
        {
            Vector3 position = context.Transform.position;

            // Nếu đã có đường thẳng thông thoáng tới xe, đi tới xe.
            if (CanMoveDirectly(context.Target.ApproachPosition))
            {
                bool changed = pathIndex < path.Count || recovery.Count > 0;
                pathIndex = path.Count;
                recovery.Clear();
                recoveryIndex = 0;
                if (changed) ResetProgress();
                return;
            }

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
            Vector3 position = context.Transform.position;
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
