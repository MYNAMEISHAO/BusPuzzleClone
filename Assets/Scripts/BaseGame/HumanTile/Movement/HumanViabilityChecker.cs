using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanViabilityChecker
    {
        private readonly HumanMovementContext context;

        public HumanViabilityChecker(HumanMovementContext context)
        {
            this.context = context;
        }

        public bool HasViablePath(Car car)
        {
            if (context.Human == null)
            {
                Debug.LogWarning("[HumanViabilityChecker] Human = null");
                return false;
            }

            if (car == null)
            {
                Debug.LogWarning($"[{context.Human.name}] Car = null");
                return false;
            }

            if (!car.IsParked)
            {
                Debug.LogWarning($"[{context.Human.name}] Car chưa Parked");
                return false;
            }

            TileHumanContainer owner = context.Human.Owner;

            if (owner == null)
            {
                Debug.LogWarning($"[{context.Human.name}] Owner = null");
                return false;
            }

            if (owner.Pathfinder == null)
            {
                Debug.LogWarning($"[{context.Human.name}] Pathfinder = null");
                return false;
            }

            if (!owner.IsWorldInsideGrid(context.Transform.position))
            {
                return true;
            }

            if (!owner.TryWorldToCell(context.Transform.position, out Vector2Int start))
            {
                Debug.LogWarning($"[{context.Human.name}] Không xác định được Grid Cell");
                return false;
            }

            bool hasPath = owner.Pathfinder.HasExit(context.Human, start);

            if (!hasPath)
            {
                Debug.LogWarning($"[{context.Human.name}] Không có đường thoát Grid từ [{start.x}, {start.y}]");
                Debug.DrawRay(context.Transform.position, Vector3.up, Color.red, 1f);
                return false;
            }

            Debug.DrawRay(context.Transform.position, Vector3.up, Color.green, .5f);

            return true;
        }
    }
}