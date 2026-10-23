using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanGridPathfinder
    {
        public Vector3 GetLookAheadTarget(TileHuman human,Vector3 position, Vector3 destination, Vector3 firstTarget, float radius)
        {
            // Bao gồm ô kế tiếp đã chọn: nhìn trước tối đa 3 bước.
            const int maxSteps = 3;

            Vector3 best = firstTarget;
            Vector3 cursor = firstTarget;
            Vector2Int goal = grid.WorldToCell(destination);

            var field = GetIntegrationField(goal);

            // Giữ nguyên đường thoát đặc biệt nếu điểm đầu chưa có trong field.
            Vector2Int start = grid.WorldToCell(position);

            if (!field.ContainsKey(start))
                return best;

            for (int step = 1; step < maxSteps; step++)
            {
                Vector2Int cursorCell = grid.WorldToCell(cursor);

                if (cursorCell == goal)
                {
                    // Đã nhìn tới ô đích: thử nhắm đúng điểm tiếp cận xe.
                    if (grid.CanTraverseRadius(
                            position, destination, human, radius))
                    {
                        best = destination;
                    }

                    break;
                }

                if (!field.TryGetValue(cursorCell, out int currentCost))
                    break;

                // Đọc tiếp từ Flow Field hiện có, không chạy A*.
                if (!TryGetSpreadFlowTarget(
                        human,
                        cursor,
                        destination,
                        radius,
                        out Vector3 candidate))
                {
                    break;
                }

                Vector2Int candidateCell = grid.WorldToCell(candidate);

                // Chỉ đi tiếp tới ô có chi phí thấp hơn.
                // Không quay lại hoặc lặp trong cùng ô.
                if (candidateCell == cursorCell ||
                    !field.TryGetValue(candidateCell, out int candidateCost) ||
                    candidateCost >= currentCost)
                {
                    break;
                }

                // Kiểm tra từ vị trí THẬT, không chỉ từ ô trung gian.
                // Nếu cắt góc Wall thì giữ điểm gần hơn.
                if (!grid.CanTraverseRadius(
                        position,
                        candidate,
                        human,
                        radius))
                {
                    break;
                }

                best = candidate;
                cursor = candidate;
            }

            return best;
        }

        private bool IsOpenArea(Vector2Int center, TileHuman human)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    Vector2Int cell = center + new Vector2Int(x, y);

                    if (!grid.IsWalkable(cell, human))
                        return false;
                }
            }

            return true;
        }

        private static float StableSide(int id)
        {
            unchecked
            {
                uint value = (uint)id;

                value ^= value >> 16;
                value *= 0x7feb352du;
                value ^= value >> 15;
                value *= 0x846ca68bu;
                value ^= value >> 16;

                return (value & 65535u) / 65535f * 2f - 1f;
            }
        }

    }
}
