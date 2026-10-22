using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanGridPathfinder
    {
        // BƯỚC 2: Truy xuất Vector Field (Hướng Đi Mũi Tên)
        // Thay vì trả về Waypoint, nó trả thẳng Vector chỉ hướng để thoát khỏi ô hiện tại
        public bool TryGetFlowDirection(TileHuman human, Vector3 currentPosition, Vector3 targetPosition, out Vector3 flowDirection)
        {
            flowDirection = Vector3.zero;
            if (!TryGetFlowTarget(human, currentPosition, targetPosition, out Vector3 target)) return false;
            flowDirection = HumanMovementMath.FlatDirection(currentPosition, target);
            return true;
        }

        public bool TryGetFlowTarget(TileHuman human, Vector3 currentPosition, Vector3 targetPosition, out Vector3 flowTarget)
        {
            flowTarget = currentPosition;
            Vector2Int start = grid.WorldToCell(currentPosition);
            Vector2Int goal = grid.WorldToCell(targetPosition);
            if (!grid.IsWalkable(start, human) || !grid.IsWalkable(goal, human)) return false;
            if (start == goal)
            {
                if (!grid.CanTraverse(currentPosition, targetPosition, human)) return false;
                flowTarget = targetPosition;
                return true;
            }
            var field = GetIntegrationField(goal);
            if (!field.TryGetValue(start, out int currentCost))
            {
                int escapeCost = int.MaxValue;
                bool found = false;
                foreach (var dir in EightDirections)
                {
                    Vector2Int cell = start + dir;
                    if (!field.TryGetValue(cell, out int cost) || cost >= escapeCost) continue;
                    Vector3 exit = grid.CellWorld(cell, currentPosition.y);
                    if (!grid.CanTraverse(currentPosition, exit, human)) continue;
                    escapeCost = cost;
                    flowTarget = exit;
                    found = true;
                }
                // Return the verified exit itself, never skip to a second cell.
                return found;
            }
            int bestCost = currentCost;
            bool selected = false;
            foreach (var direction in EightDirections)
            {
                Vector2Int cell = start + direction;
                if (!field.TryGetValue(cell, out int cost) || cost >= bestCost) continue;
                if (direction.x != 0 && direction.y != 0 &&
                    (!grid.IsWalkable(start + new Vector2Int(direction.x, 0), human) ||
                     !grid.IsWalkable(start + new Vector2Int(0, direction.y), human))) continue;
                Vector3 candidate = grid.CellWorld(cell, currentPosition.y);
                if (!grid.CanTraverse(currentPosition, candidate, human)) continue;
                flowTarget = candidate;
                bestCost = cost;
                selected = true;
            }
            return selected;
        }

        public bool TryGetSpreadFlowTarget(TileHuman human, Vector3 currentPosition, Vector3 targetPosition, float radius, out Vector3 flowTarget)
        {
            // Giữ thuật toán chọn ô và kiểm tra góc của Flow Field hiện tại.
            if (!TryGetFlowTarget(
                    human,
                    currentPosition,
                    targetPosition,
                    out flowTarget))
            {
                return false;
            }

            Vector2Int start = grid.WorldToCell(currentPosition);
            Vector2Int next = grid.WorldToCell(flowTarget);
            Vector2Int goal = grid.WorldToCell(targetPosition);

            // Gần cửa xe: hướng về đích chính xác, không giữ làn lệch.
            if (start == goal || next == goal)
                return true;

            // Gần Wall hoặc biên grid: giữ điểm đến đã được kiểm tra bởi hàm cũ.
            if (!IsOpenArea(start, human) || !IsOpenArea(next, human))
                return true;

            Vector3 startCenter = grid.CellWorld(start, currentPosition.y);
            Vector3 nextCenter = grid.CellWorld(next, currentPosition.y);

            Vector3 forward = nextCenter - startCenter;
            forward.y = 0f;

            if (forward.sqrMagnitude < .000001f)
                return true;

            forward.Normalize();

            Vector3 side = new Vector3(-forward.z, 0f, forward.x);

            // Giữ phần lớn vị trí ngang hiện tại, tránh kéo tất cả về tâm ô.
            float currentOffset = Vector3.Dot(
                currentPosition - startCenter,
                side);

            // Giới hạn điểm lệch để vẫn nằm gần vùng giữa ô.
            float maxOffset = grid.WorldCellSize * .3f;

            currentOffset = Mathf.Clamp(
                currentOffset,
                -maxOffset,
                maxOffset);

            // Mỗi Human có một sở thích ngang ổn định.
            float personalOffset = StableSide(human.GetInstanceID()) * maxOffset;

            float offset = Mathf.Lerp(
                currentOffset,
                personalOffset,
                .25f);

            // Thử lệch đầy đủ, rồi giảm lệch nếu không hợp lệ.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 candidate = nextCenter + side * offset;

                // Không cho điểm lệch rơi sang ô khác.
                if (grid.WorldToCell(candidate) == next &&
                    grid.CanTraverseRadius(
                        currentPosition,
                        candidate,
                        human,
                        Mathf.Max(0f, radius)))
                {
                    flowTarget = candidate;
                    return true;
                }

                offset *= .5f;
            }

            // Không áp dụng được độ lệch: dùng nguyên đích Flow Field cũ.
            return true;
        }

    }
}
