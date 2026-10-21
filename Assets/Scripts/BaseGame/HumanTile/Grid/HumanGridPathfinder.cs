using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker FieldMarker = new Unity.Profiling.ProfilerMarker("Human.Path.FlowField");
        private static readonly Unity.Profiling.ProfilerMarker RelaxMarker = new Unity.Profiling.ProfilerMarker("Human.Path.FlowField.Incremental");
#endif
        private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
        private static readonly Vector2Int[] EightDirections = {
            Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up,
            new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1)
        };

        private readonly HumanNavigationGrid grid;

        // Each goal owns its distances. Stamps let pooled buffers reset without clearing all cells.
        private sealed class IntegrationField
        {
            internal int[] Distances = System.Array.Empty<int>();
            private int[] stamps = System.Array.Empty<int>();
            private int generation;
            private RectInt bounds;
            internal void Reset(RectInt value)
            {
                bounds = value;
                int count = checked(value.width * value.height);
                if (Distances.Length < count) { Distances = new int[count]; stamps = new int[count]; generation = 0; }
                if (generation == int.MaxValue) { System.Array.Clear(stamps, 0, stamps.Length); generation = 0; }
                generation++;
            }
            internal bool Has(int index) => stamps[index] == generation;
            internal void Set(int index, int cost) { stamps[index] = generation; Distances[index] = cost; }
            public bool TryGetValue(Vector2Int cell, out int cost)
            {
                cost = 0;
                if (!bounds.Contains(cell)) return false;
                int index = (cell.y - bounds.yMin) * bounds.width + cell.x - bounds.xMin;
                if (!Has(index)) return false;
                cost = Distances[index];
                return true;
            }
            public bool ContainsKey(Vector2Int cell) => TryGetValue(cell, out _);
        }

        private readonly Dictionary<Vector2Int, IntegrationField> reachableByGoal = new Dictionary<Vector2Int, IntegrationField>();
        private readonly Stack<IntegrationField> spareReachable = new Stack<IntegrationField>();
        private int reachableVersion = -1;
        private int reachableBlockingVersion = -1;
        private readonly HashSet<Vector2Int> openedCells = new HashSet<Vector2Int>();
        private bool[] queued = System.Array.Empty<bool>();
        private int relaxHead, relaxTail, relaxCount;
        private RectInt reachableBounds;
        private int[] frontier = System.Array.Empty<int>();
        // Lazy shared topology: 0 = unknown; walkability 1 = blocked, 2 = open.
        private byte[] walkability = System.Array.Empty<byte>();
        private byte[] edges = System.Array.Empty<byte>();

        private readonly List<TileHuman> exitCandidates = new List<TileHuman>();

        public HumanGridPathfinder(HumanNavigationGrid grid)
        {
            this.grid = grid;
            // Grid and pathfinder share the level lifetime; no static subscription survives reset.
            grid.HumanCellOpened += OnHumanCellOpened;
        }

        private void OnHumanCellOpened(Vector2Int cell)
        {
            if (reachableByGoal.Count > 0) openedCells.Add(cell);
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

        internal void SynchronizeChanges()
        {
            if (reachableBlockingVersion != grid.BlockingVersion || !reachableBounds.Equals(grid.Bounds))
            {
                RecycleReachable();
                openedCells.Clear();
                reachableVersion = grid.Version;
                reachableBlockingVersion = grid.BlockingVersion;
                reachableBounds = grid.Bounds;
                int count = checked(reachableBounds.width * reachableBounds.height);
                if (frontier.Length < count)
                {
                    frontier = new int[count];
                    queued = new bool[count];
                    walkability = new byte[count];
                    edges = new byte[count];
                }
                else
                {
                    System.Array.Clear(walkability, 0, count);
                    System.Array.Clear(edges, 0, count);
                }
            }
            else if (reachableVersion != grid.Version)
            {
                UpdateOpenedCells();
                reachableVersion = grid.Version;
            }
        }

        private IntegrationField GetIntegrationField(Vector2Int goal)
        {
            SynchronizeChanges();
            if (reachableByGoal.TryGetValue(goal, out IntegrationField reachable)) return reachable;
            if (reachableByGoal.Count >= 256) RecycleReachable();
            reachable = spareReachable.Count > 0 ? spareReachable.Pop() : new IntegrationField();
            BuildField(goal, reachable);
            if (reachableBounds.Contains(goal)) reachableByGoal.Add(goal, reachable);
            return reachable;
        }

        private void BuildField(Vector2Int goal, IntegrationField reachable)
        {
#if ENABLE_PROFILER
            using var measure = FieldMarker.Auto();
#endif
            reachable.Reset(reachableBounds);
            // Queries normally Include(goal) first. Preserve the empty-field fallback outside bounds.
            if (!reachableBounds.Contains(goal)) return;
            int width = reachableBounds.width, height = reachableBounds.height;
            int goalIndex = (goal.y - reachableBounds.yMin) * width + goal.x - reachableBounds.xMin;
            int head = 0, tail = 0;
            reachable.Set(goalIndex, 0);
            frontier[tail++] = goalIndex;
            while (head < tail)
            {
                int current = frontier[head++];
                int x = current % width, y = current / width;
                Vector2Int cell = new Vector2Int(x + reachableBounds.xMin, y + reachableBounds.yMin);
                int cost = reachable.Distances[current] + 1;
                for (int direction = 0; direction < Directions.Length; direction++)
                {
                    Vector2Int delta = Directions[direction];
                    int nx = x + delta.x, ny = y + delta.y;
                    if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                    int next = ny * width + nx;
                    if (reachable.Has(next)) continue;
                    if (walkability[next] == 0) walkability[next] = (byte)(grid.IsWalkable(cell + delta, null) ? 2 : 1);
                    if (walkability[next] != 2) continue;
                    // Low bits cache allowed edges; high bits record which edges have been tested.
                    int bit = 1 << direction, tested = bit << 4;
                    if ((edges[current] & tested) == 0)
                        edges[current] |= (byte)(tested | (grid.FastCanCrossStaticEdge(cell, delta) ? bit : 0));
                    if ((edges[current] & bit) == 0) continue;
                    reachable.Set(next, cost);
                    frontier[tail++] = next;
                }
            }
        }

        // Only deletions of Human walls reach this path. Additions/static changes rebuild above.
        private void UpdateOpenedCells()
        {
            if (openedCells.Count == 0) return;
#if ENABLE_PROFILER
            using var measure = RelaxMarker.Auto();
#endif
            int width = reachableBounds.width;
            foreach (var cell in openedCells)
                if (reachableBounds.Contains(cell)) walkability[FlatIndex(cell)] = (byte)(grid.IsWalkable(cell, null) ? 2 : 1);

            int cellCount = reachableBounds.width * reachableBounds.height;
            int workLimit = Mathf.Max(64, cellCount / 2);
            foreach (var pair in reachableByGoal)
            {
                var field = pair.Value;
                if (openedCells.Count >= Mathf.Max(32, cellCount / 4))
                {
                    BuildField(pair.Key, field);
                    continue;
                }
                int work = 0;
                relaxHead = relaxTail = relaxCount = 0;
                // Seed from reachable predecessors. Other newly opened cells will be reached by propagation.
                foreach (var cell in openedCells)
                {
                    if (!reachableBounds.Contains(cell)) continue;
                    int index = FlatIndex(cell);
                    if (walkability[index] != 2) continue;
                    int best = field.Has(index) ? field.Distances[index] : int.MaxValue;
                    for (int d = 0; d < Directions.Length; d++)
                    {
                        Vector2Int previous = cell - Directions[d];
                        if (!field.TryGetValue(previous, out int cost)) continue;
                        if (cost + 1 < best && CanCrossEdge(FlatIndex(previous), previous, d)) best = cost + 1;
                    }
                    if (best == int.MaxValue) continue;
                    field.Set(index, best);
                    EnqueueRelaxation(index);
                }
                while (relaxCount > 0)
                {
                    // Stop repeated relaxation work and finish with one complete BFS.
                    if (++work > workLimit)
                    {
                        System.Array.Clear(queued, 0, queued.Length);
                        relaxCount = 0;
                        BuildField(pair.Key, field);
                        break;
                    }
                    int current = frontier[relaxHead];
                    relaxHead = (relaxHead + 1) % frontier.Length;
                    relaxCount--;
                    queued[current] = false;
                    Vector2Int cell = new Vector2Int(current % width + reachableBounds.xMin, current / width + reachableBounds.yMin);
                    int cost = field.Distances[current] + 1;
                    for (int d = 0; d < Directions.Length; d++)
                    {
                        Vector2Int nextCell = cell + Directions[d];
                        if (!reachableBounds.Contains(nextCell)) continue;
                        int next = FlatIndex(nextCell);
                        if (field.Has(next) && field.Distances[next] <= cost) continue;
                        if (walkability[next] == 0) walkability[next] = (byte)(grid.IsWalkable(nextCell, null) ? 2 : 1);
                        if (walkability[next] != 2 || !CanCrossEdge(current, cell, d)) continue;
                        field.Set(next, cost);
                        EnqueueRelaxation(next);
                    }
                }
            }
            openedCells.Clear();
        }

        private int FlatIndex(Vector2Int cell) => (cell.y - reachableBounds.yMin) * reachableBounds.width + cell.x - reachableBounds.xMin;

        private bool CanCrossEdge(int index, Vector2Int cell, int direction)
        {
            int bit = 1 << direction, tested = bit << 4;
            if ((edges[index] & tested) == 0) edges[index] |= (byte)(tested | (grid.FastCanCrossStaticEdge(cell, Directions[direction]) ? bit : 0));
            return (edges[index] & bit) != 0;
        }

        private void EnqueueRelaxation(int index)
        {
            if (queued[index]) return;
            queued[index] = true;
            frontier[relaxTail] = index;
            relaxTail = (relaxTail + 1) % frontier.Length;
            relaxCount++;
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
                spareReachable.Push(reachable);
            }
            reachableByGoal.Clear();
        }
    }
}
