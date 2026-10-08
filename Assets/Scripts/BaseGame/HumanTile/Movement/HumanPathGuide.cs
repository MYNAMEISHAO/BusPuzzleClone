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
        private Vector2Int observedGoal;
        private bool routeDirectionValid;
        private Vector3 currentFlowDirection;

        private HumanNavigationGrid Grid => context.Human.Owner.NavigationGrid;

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        public void ResetPath()
        {
            nextRouteCheck = 0f;
            routeDirectionValid = false;
            IsLocalMode = false;
            currentFlowDirection = Vector3.zero;
        }

        // Bỏ ReportBlockedStep phức tạp của A*, Flow Field tự trôi qua lỗi
        internal void ReportBlockedStep()
        {
            routeDirectionValid = false;
            nextRouteCheck = 0f;
        }

        public Vector3 GetDesiredDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null)
                return Vector3.zero;

            var targetCell = Grid.WorldToCell(context.Target.ApproachPosition);

            // Giữ lại hướng cũ nếu chưa đến kỳ hạn Check để tiết kiệm CPU
            if (routeDirectionValid && GameSpeed.Time < nextRouteCheck
                && observedGridVersion == Grid.Version && observedGoal == targetCell)
                return currentFlowDirection;

            currentFlowDirection = RecalculateDirection();

            // Cập nhật Flow Field 10 lần/giây (0.1f) là quá đủ mượt
            nextRouteCheck = GameSpeed.Time + .1f;
            observedGridVersion = Grid.Version;
            observedGoal = targetCell;
            routeDirectionValid = currentFlowDirection.sqrMagnitude > .000001f;

            return currentFlowDirection;
        }

        private Vector3 RecalculateDirection()
        {
            if (context.Human == null || context.Target == null || context.Human.Owner?.NavigationGrid == null) return Vector3.zero;

            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;

            UpdateMovementMode(target);

            // Giai đoạn Cắt Góc (Local Mode): Đi thẳng đến xe nếu không có tường
            if (IsLocalMode)
                return HumanMovementMath.FlatDirection(position, target);

            Grid.Include(position);
            Grid.Include(target);

            // Giai đoạn Flow Field: Hỏi lưới lấy Vector chỉ hướng
            if (context.Human.Owner.Pathfinder.TryGetFlowDirection(context.Human, position, target, out Vector3 flowDirection))
            {
                if (HumanMovementDebug.IsEnabled(context)) Debug.DrawRay(position + Vector3.up * .7f, flowDirection, Color.green);
                return flowDirection;
            }

            return Vector3.zero; // Kẹt cứng không có lối thoát
        }

        private void UpdateMovementMode(Vector3 target)
        {
            // Sensor bắn tia xem có nhìn thấy thẳng mặt chiếc xe không
            bool useLocal = context.Sensor.HasClearWallPath(target);
            if (useLocal == IsLocalMode) return;
            ResetPath();
            IsLocalMode = useLocal;
        }

        public float GetSteeringDistance()
        {
            if (context.Target == null) return 0f;
            return HumanMovementMath.FlatDistance(context.Motor.Position, context.Target.ApproachPosition);
        }
    }
}