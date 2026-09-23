using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanPathGuide
    {
        private readonly HumanMovementContext context;
        private readonly List<Vector2Int> path = new List<Vector2Int>();

        private int pathIndex;
        private int pathGridVersion = -1;
        private bool hasBuiltPath;
        private bool hasExitedGrid;

        public HumanPathGuide(HumanMovementContext context)
        {
            this.context = context;
        }

        public void Start()
        {
            Reset();
            BuildInitialPath();
        }

        public void Reset()
        {
            path.Clear();
            pathIndex = 0;
            pathGridVersion = -1;
            hasBuiltPath = false;
            hasExitedGrid = false;
        }

        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null) return Vector3.zero;
            if (context.Target == null) return Vector3.zero;

            if (hasExitedGrid)
            {
                return context.GetTargetDirection();
            }

            TileHumanContainer owner = context.Human.Owner;

            if (owner == null)
            {
                return context.GetTargetDirection();
            }

            RefreshPathIfNeeded(owner);

            if (path.Count == 0)
            {
                return Vector3.zero;
            }

            AdvancePath(owner);

            if (pathIndex >= path.Count)
            {
                hasExitedGrid = true;
                path.Clear();

                return context.GetTargetDirection();
            }

            Vector3 target = owner.CellWorld(
                path[pathIndex],
                context.Transform.position.y
            );

            return HumanMovementMath.FlatDirection(
                context.Transform.position,
                target
            );
        }

        private void BuildInitialPath()
        {
            TileHumanContainer owner = context.Human?.Owner;

            if (owner == null) return;

            RebuildPath(owner);
        }

        private void RefreshPathIfNeeded(TileHumanContainer owner)
        {
            if (hasExitedGrid) return;
            if (!hasBuiltPath)
            {
                RebuildPath(owner);
                return;
            }

            if (pathGridVersion == owner.GridVersion) return;

            if (!owner.TryWorldToCell(context.Transform.position, out _))
            {
                return;
            }

            RebuildPath(owner);
        }

        private void RebuildPath(TileHumanContainer owner)
        {
            if (!owner.TryWorldToCell(
                context.Transform.position,
                out Vector2Int start))
            {
                return;
            }

            path.Clear();
            pathIndex = 0;
            pathGridVersion = owner.GridVersion;
            hasBuiltPath = true;

            if (owner.Pathfinder == null) return;

            owner.Pathfinder.TryBuildExitPath(
                context.Human,
                start,
                path
            );
        }

        private void AdvancePath(TileHumanContainer owner)
        {
            while (pathIndex < path.Count)
            {
                Vector3 target = owner.CellWorld(
                    path[pathIndex],
                    context.Transform.position.y
                );

                float distance = HumanMovementMath.FlatDistance(
                    context.Transform.position,
                    target
                );

                if (distance > context.Config.waypointReachDistance)
                {
                    break;
                }

                pathIndex++;
            }
        }
    }
}