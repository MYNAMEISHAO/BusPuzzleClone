using UnityEngine;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanPathGuide : MonoBehaviour
    {
        private HumanMovementContext context;
        public bool IsLocalMode { get; private set; }
        private float nextRouteCheck;
        private int observedGridVersion = -1;
        private Vector2Int observedGoal, observedCell;
        private bool routeTargetValid;
        private Vector3 flowTarget;
        private bool reportedBlock;
        private Vector3 blockPosition;
        private int blockVersion;
        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;
        internal void Initialize(HumanMovementContext value) => context = value;
        public void ResetPath()
        {
            nextRouteCheck = 0;
            routeTargetValid = reportedBlock = false;
            IsLocalMode = false;
        }
        internal void ReportBlockedStep()
        {
            float threshold = Mathf.Max(.01f, Grid.WorldCellSize * .05f);
            if (reportedBlock && blockVersion == Grid.Version &&
                (context.Motor.Position - blockPosition).sqrMagnitude < threshold * threshold) return;
            reportedBlock = true;
            blockPosition = context.Motor.Position;
            blockVersion = Grid.Version;
            routeTargetValid = false;
            nextRouteCheck = 0;
        }
        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;
            Vector3 position = context.Motor.Position, target = context.Target.ApproachPosition;
            Vector2Int cell = Grid.WorldToCell(position), goal = Grid.WorldToCell(target);
            if (!routeTargetValid || GameSpeed.Time >= nextRouteCheck || observedGridVersion != Grid.Version
                || observedGoal != goal || observedCell != cell)
            {
                IsLocalMode = context.Sensor.HasClearWallPath(target);
                if (IsLocalMode) { flowTarget = target; routeTargetValid = true; }
                else
                {
                    Grid.Include(position); Grid.Include(target);
                    routeTargetValid = context.Human.Owner.Pathfinder.TryGetFlowTarget(context.Human, position, target, out flowTarget);
                }
                nextRouteCheck = GameSpeed.Time + .1f;
                observedGridVersion = Grid.Version;
                observedGoal = goal; observedCell = cell;
            }
            if (!routeTargetValid) return Vector3.zero;
            // Cache a destination, not an old heading; update from the current position every step.
            Vector3 desired = HumanMovementMath.FlatDirection(position, IsLocalMode ? target : flowTarget);
            if (HumanMovementDebug.IsEnabled(context)) Debug.DrawRay(position + Vector3.up * .7f, desired, Color.green);
            return desired;
        }
        public float GetSteeringDistance() => context.Target != null
            ? HumanMovementMath.FlatDistance(context.Motor.Position, context.Target.ApproachPosition) : 0;
    }
}
