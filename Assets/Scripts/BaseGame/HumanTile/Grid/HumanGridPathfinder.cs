using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private static readonly Unity.Profiling.ProfilerMarker FieldMarker = new Unity.Profiling.ProfilerMarker("Human.Path.FlowField");
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
        private static readonly Vector2Int[] EightDirections = {
            Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up,
            new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
        };

        private readonly HumanNavigationGrid grid;

        // Cache Lưới Khoảng Cách (Integration Field). Key là tọa độ Xe (Goal), Value là bản đồ khoảng cách.
        private readonly Dictionary<Vector2Int, Dictionary<Vector2Int, int>> reachableByGoal
            = new Dictionary<Vector2Int, Dictionary<Vector2Int, int>>();

        private readonly Stack<Dictionary<Vector2Int, int>> spareReachable = new Stack<Dictionary<Vector2Int, int>>();
        private int reachableVersion = -1;
        private RectInt reachableBounds;

        private readonly Queue<Vector2Int> exitFrontier = new Queue<Vector2Int>();
        private readonly List<TileHuman> exitCandidates = new List<TileHuman>();

        public HumanGridPathfinder(HumanNavigationGrid grid)
        {
            this.grid = grid;
        }

        // Kiểm tra xem đám đông có đường ra không (Giữ nguyên logic cũ)
        public bool HasAnyExit(TileHuman[,] humans, int color, Vector3 target)
        {
            exitCandidates.Clear();
            foreach (TileHuman human in humans)
            {
                if (human == null ||
                    !human.CanDispatch ||
                    human.color != color)
                {
                    continue;
                }
                exitCandidates.Add(human);
                grid.Include(human.transform.position);
            }
            if (exitCandidates.Count == 0)
                return false;
            grid.Include(target);
            foreach (TileHuman human in exitCandidates)
            {
                // Dùng cùng phép kiểm tra đường với dispatch,
                // tránh coi ô bên kia tường là lối thoát hợp lệ.
                if (TryGetFlowTarget(
                        human,
                        human.transform.position,
                        target,
                        out _))
                {
                    return true;
                }
            }
            return false;
        }

        // BƯỚC 1: Xây dựng Integration Field (Lưới Khoảng Cách đổ từ Goal ra xung quanh)
        private Dictionary<Vector2Int, int> GetIntegrationField(Vector2Int goal)
        {
            if (reachableVersion != grid.Version || !reachableBounds.Equals(grid.Bounds))
            {
                RecycleReachable();
                reachableVersion = grid.Version;
                reachableBounds = grid.Bounds;
            }
            if (reachableByGoal.TryGetValue(goal, out Dictionary<Vector2Int, int> reachable)) return reachable;

            using var measure = FieldMarker.Auto();
            if (reachableByGoal.Count >= 256) RecycleReachable(); // Tránh tràn RAM
            reachable = spareReachable.Count > 0 ? spareReachable.Pop() : new Dictionary<Vector2Int, int>();
            exitFrontier.Clear();

            // Goal (Cửa xe) có khoảng cách = 0
            reachable.Add(goal, 0);
            exitFrontier.Enqueue(goal);

            // Loang thuật toán Dijkstra / BFS để đo khoảng cách các ô so với cửa xe
            while (exitFrontier.Count > 0)
            {
                Vector2Int current = exitFrontier.Dequeue();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    // Ô không đi được hoặc đã có giá trị thì bỏ qua
                    if (!grid.IsWalkable(next, null) || reachable.ContainsKey(next))
                        continue;

                    // Hai tâm ô đều trống nhưng giữa chúng vẫn có thể có tường mỏng.
                    Vector3 from = grid.CellWorld(current, 0f);
                    Vector3 to = grid.CellWorld(next, 0f);

                    if (!grid.CanCrossStaticWalls(from, to))
                        continue;

                    reachable.Add(next, reachable[current] + 1);
                    exitFrontier.Enqueue(next);
                }
            }
            reachableByGoal.Add(goal, reachable);
            return reachable;
        }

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
        private void RecycleReachable()
        {
            foreach (var reachable in reachableByGoal.Values)
            {
                reachable.Clear();
                spareReachable.Push(reachable);
            }
            reachableByGoal.Clear();
        }
    }
}