using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanPathGuide
    {
        private readonly HumanMovementContext context;
        private readonly List<Vector2Int> path = new List<Vector2Int>();

        private Vector2Int currentCell;

        private int pathIndex;
        private int pathGridVersion = -1;

        private bool hasCurrentCell;
        private bool hasExitedGrid;

        private Vector3 lastDesiredDirection;
        private Vector2Int lastDebugWaypoint;
        private bool hasDebugWaypoint;

        public HumanPathGuide(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            Reset();

            if (context.Human == null)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PATH Start thất bại: Human = null"
                );

                return;
            }

            currentCell = new Vector2Int(
                context.Human.x,
                context.Human.y
            );

            hasCurrentCell = true;

            HumanMovementDebug.Log(
                context,
                $"PATH START | Cell={currentCell}"
            );

            RebuildPath();
        }

        public void Reset()
        {
            path.Clear();

            pathIndex = 0;
            pathGridVersion = -1;

            hasCurrentCell = false;
            hasExitedGrid = false;

            lastDesiredDirection = Vector3.zero;
            lastDebugWaypoint = default;
            hasDebugWaypoint = false;
        }

        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null)
            {
                return Vector3.zero;
            }

            if (context.Target == null)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PATH Target = null"
                );

                return Vector3.zero;
            }

            if (hasExitedGrid)
            {
                Vector3 targetDirection =
                    context.GetTargetDirection();

                DebugDesiredChange(
                    targetDirection,
                    "CAR"
                );

                return targetDirection;
            }

            TileHumanContainer owner =
                context.Human.Owner;

            if (owner == null)
            {
                Vector3 targetDirection =
                    context.GetTargetDirection();

                HumanMovementDebug.Warning(
                    context,
                    "PATH Owner = null -> đi trực tiếp Car"
                );

                DebugDesiredChange(
                    targetDirection,
                    "CAR_NO_OWNER"
                );

                return targetDirection;
            }

            if (!hasCurrentCell)
            {
                currentCell = new Vector2Int(
                    context.Human.x,
                    context.Human.y
                );

                hasCurrentCell = true;

                HumanMovementDebug.Log(
                    context,
                    $"PATH Recover CurrentCell={currentCell}"
                );
            }

            if (pathGridVersion != owner.GridVersion)
            {
                HumanMovementDebug.Log(
                    context,
                    $"PATH GRID CHANGED | " +
                    $"OldVersion={pathGridVersion} | " +
                    $"NewVersion={owner.GridVersion} | " +
                    $"CurrentCell={currentCell}"
                );

                RebuildPath();
            }

            if (path.Count == 0)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"PATH EMPTY | " +
                    $"CurrentCell={currentCell} | " +
                    $"GridVersion={owner.GridVersion}"
                );

                return Vector3.zero;
            }

            AdvanceWaypoint(owner);

            if (hasExitedGrid)
            {
                Vector3 targetDirection =
                    context.GetTargetDirection();

                HumanMovementDebug.Log(
                    context,
                    "PATH EXITED GRID -> chuyển hướng Car"
                );

                DebugDesiredChange(
                    targetDirection,
                    "CAR_AFTER_EXIT"
                );

                return targetDirection;
            }

            if (pathIndex >= path.Count)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"PATH INDEX OUT | " +
                    $"Index={pathIndex} | " +
                    $"Count={path.Count} | " +
                    $"Cell={currentCell}"
                );

                return Vector3.zero;
            }

            Vector2Int waypointCell =
                path[pathIndex];

            Vector3 waypoint =
                owner.CellWorld(
                    waypointCell,
                    context.Transform.position.y
                );

            Vector3 desired =
                HumanMovementMath.FlatDirection(
                    context.Transform.position,
                    waypoint
                );

            DebugWaypoint(
                owner,
                waypointCell,
                waypoint,
                desired
            );

            DebugDesiredChange(
                desired,
                $"GRID {waypointCell}"
            );

            DrawPath(owner);

            return desired;
        }

        private void AdvanceWaypoint(
            TileHumanContainer owner)
        {
            if (pathIndex >= path.Count)
            {
                return;
            }

            Vector2Int waypointCell =
                path[pathIndex];

            Vector3 waypoint =
                owner.CellWorld(
                    waypointCell,
                    context.Transform.position.y
                );

            float distance =
                HumanMovementMath.FlatDistance(
                    context.Transform.position,
                    waypoint
                );

            if (distance >
                context.Config.waypointReachDistance)
            {
                return;
            }

            Vector2Int previousCell =
                currentCell;

            currentCell = waypointCell;
            pathIndex++;

            HumanMovementDebug.Log(
                context,
                $"PATH REACHED WAYPOINT | " +
                $"{previousCell} -> {currentCell} | " +
                $"NextIndex={pathIndex}/{path.Count} | " +
                $"Distance={distance:F3}"
            );

            hasDebugWaypoint = false;

            if (!owner.IsInside(currentCell))
            {
                hasExitedGrid = true;
                path.Clear();

                HumanMovementDebug.Log(
                    context,
                    $"PATH EXIT GRID | " +
                    $"ExitCell={currentCell}"
                );

                return;
            }

            if (pathIndex >= path.Count)
            {
                HumanMovementDebug.Log(
                    context,
                    $"PATH END nhưng vẫn trong Grid | " +
                    $"CurrentCell={currentCell} -> Rebuild"
                );

                RebuildPath();
            }
        }

        private void RebuildPath()
        {
            TileHumanContainer owner =
                context.Human?.Owner;

            if (owner == null)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PATH REBUILD FAIL: Owner = null"
                );

                return;
            }

            if (owner.Pathfinder == null)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PATH REBUILD FAIL: Pathfinder = null"
                );

                return;
            }

            if (!hasCurrentCell)
            {
                HumanMovementDebug.Warning(
                    context,
                    "PATH REBUILD FAIL: Không có currentCell"
                );

                return;
            }

            if (!owner.IsInside(currentCell))
            {
                hasExitedGrid = true;

                HumanMovementDebug.Log(
                    context,
                    $"PATH REBUILD: CurrentCell {currentCell} " +
                    $"đã ngoài Grid"
                );

                return;
            }

            int oldVersion = pathGridVersion;

            path.Clear();
            pathIndex = 0;

            pathGridVersion =
                owner.GridVersion;

            bool found =
                owner.Pathfinder.TryBuildExitPath(
                    context.Human,
                    currentCell,
                    path
                );

            hasDebugWaypoint = false;

            if (!found || path.Count == 0)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"PATH REBUILD FAIL | " +
                    $"Cell={currentCell} | " +
                    $"Version={pathGridVersion} | " +
                    $"Found={found} | " +
                    $"Count={path.Count}"
                );

                return;
            }

            HumanMovementDebug.Log(
                context,
                $"PATH REBUILD OK | " +
                $"Cell={currentCell} | " +
                $"Version={oldVersion}->{pathGridVersion} | " +
                $"Count={path.Count} | " +
                $"Path={GetPathString()}"
            );
        }

        private void DebugWaypoint(
            TileHumanContainer owner,
            Vector2Int waypointCell,
            Vector3 waypoint,
            Vector3 desired)
        {
            if (!HumanMovementDebug.IsEnabled(context))
            {
                return;
            }

            float distance =
                HumanMovementMath.FlatDistance(
                    context.Transform.position,
                    waypoint
                );

            if (!hasDebugWaypoint ||
                lastDebugWaypoint != waypointCell)
            {
                HumanMovementDebug.Log(
                    context,
                    $"PATH WAYPOINT | " +
                    $"CurrentCell={currentCell} | " +
                    $"Waypoint={waypointCell} | " +
                    $"Index={pathIndex}/{path.Count} | " +
                    $"Distance={distance:F3} | " +
                    $"Desired={desired} | " +
                    $"GridVersion={owner.GridVersion}"
                );

                lastDebugWaypoint =
                    waypointCell;

                hasDebugWaypoint = true;
            }

            Debug.DrawLine(
                context.Transform.position +
                Vector3.up * .7f,
                waypoint +
                Vector3.up * .7f,
                Color.cyan
            );

            Debug.DrawRay(
                waypoint +
                Vector3.up * .7f,
                Vector3.up * .25f,
                Color.cyan
            );
        }

        private void DebugDesiredChange(
            Vector3 desired,
            string source)
        {
            if (!HumanMovementDebug.IsEnabled(context))
            {
                lastDesiredDirection = desired;
                return;
            }

            if (desired.sqrMagnitude <= .001f)
            {
                HumanMovementDebug.Warning(
                    context,
                    $"PATH DESIRED ZERO | Source={source}"
                );

                return;
            }

            if (lastDesiredDirection.sqrMagnitude >
                .001f)
            {
                float angle =
                    Vector3.Angle(
                        lastDesiredDirection,
                        desired
                    );

                if (angle >=
                    context.Config.debugTurnWarningAngle)
                {
                    HumanMovementDebug.Warning(
                        context,
                        $"PATH DESIRED FLIP | " +
                        $"Angle={angle:F1}° | " +
                        $"Source={source} | " +
                        $"Cell={currentCell} | " +
                        $"Index={pathIndex}/{path.Count} | " +
                        $"Previous={lastDesiredDirection} | " +
                        $"New={desired}"
                    );
                }
            }

            lastDesiredDirection = desired;
        }

        private void DrawPath(
            TileHumanContainer owner)
        {
            if (!HumanMovementDebug.IsEnabled(context))
            {
                return;
            }

            if (path.Count == 0)
            {
                return;
            }

            Vector3 previous =
                context.Transform.position;

            previous.y += .8f;

            for (int i = pathIndex;
                 i < path.Count;
                 i++)
            {
                Vector3 point =
                    owner.CellWorld(
                        path[i],
                        context.Transform.position.y
                    );

                point.y += .8f;

                Debug.DrawLine(
                    previous,
                    point,
                    Color.green
                );

                previous = point;
            }
        }

        private string GetPathString()
        {
            if (path.Count == 0)
            {
                return "EMPTY";
            }

            System.Text.StringBuilder builder =
                new System.Text.StringBuilder();

            for (int i = 0;
                 i < path.Count;
                 i++)
            {
                if (i > 0)
                {
                    builder.Append(" -> ");
                }

                builder.Append(
                    $"[{path[i].x},{path[i].y}]"
                );
            }

            return builder.ToString();
        }
        public float GetSteeringDistance()
        {
            if (context.Human == null || context.Target == null)
                return 0f;

            TileHumanContainer owner = context.Human.Owner;

            if (!hasExitedGrid &&
                owner != null &&
                pathIndex < path.Count)
            {
                Vector3 waypoint = owner.CellWorld(
                    path[pathIndex],
                    context.Transform.position.y
                );

                return HumanMovementMath.FlatDistance(
                    context.Transform.position,
                    waypoint
                );
            }

            return context.GetTargetDistance();
        }
    }
}