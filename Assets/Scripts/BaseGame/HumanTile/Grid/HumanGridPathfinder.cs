using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanGridPathfinder
    {
        private sealed class Route
        {
            internal readonly List<Vector3> Points = new List<Vector3>(32);
            internal HumanAvoidanceSensor Sensor;
            internal Vector3 Target, AvoidPoint, FailedPosition;
            internal Vector2Int Start;
            internal float Radius, CompletedAt, FailedUntil;
            internal int Index, Ticket, CompletedTicket, FailedVersion = -1;
            internal bool Pending, Avoid, LastSucceeded;
        }

        private readonly HumanNavigationGrid grid;
        private readonly Dictionary<TileHuman, Route> routes = new Dictionary<TileHuman, Route>(128);
        private readonly Queue<KeyValuePair<TileHuman, Route>> queue = new Queue<KeyValuePair<TileHuman, Route>>(128);
        private readonly HumanCongestionRoute search = new HumanCongestionRoute();
        private readonly HumanCongestionRoute dispatch = new HumanCongestionRoute();
        private readonly List<Vector3> candidate = new List<Vector3>(64);

        private TileHuman activeHuman;
        private Route active;
        private Vector3 searchOrigin;
        private int searchVersion, blockingVersion;
        private RectInt searchBounds;

        private static readonly ProfilerMarker SearchMarker = new ProfilerMarker("Human.Path.AStar.Search");
        private static readonly ProfilerMarker DispatchMarker = new ProfilerMarker("Human.Path.AStar.Dispatch");

        public HumanGridPathfinder(HumanNavigationGrid grid) => this.grid = grid;

        private static float Distance(Vector3 a, Vector3 b) => HumanMovementMath.FlatDistance(a, b);

        private Route GetRoute(TileHuman human, Vector3 target)
        {
            routes.TryGetValue(human, out Route route);

            var sensor = route != null ? route.Sensor : human.GetComponent<HumanAvoidanceSensor>();
            float radius = sensor == null ? 0f : Mathf.Max(sensor.AgentRadius, sensor.ScaledProbeRadius) + sensor.ScaledCollisionSkin;

            if (route != null && Distance(route.Target, target) < .0001f && Mathf.Abs(route.Radius - radius) < .0001f) return route;

            Forget(human);
            route = new Route { Target = target, Radius = radius, Sensor = sensor };
            routes.Add(human, route);
            return route;
        }

        public void Forget(TileHuman human)
        {
            if (ReferenceEquals(human, null)) return;

            routes.Remove(human);

            if (ReferenceEquals(activeHuman, human)) EndSearch();
        }

        public bool IsSearchPending(TileHuman human)
        {
            return human != null && routes.TryGetValue(human, out Route route) && route.Pending;
        }

        public bool TryGetCompletion(TileHuman human, out int ticket, out float time, out bool succeeded)
        {
            ticket = 0;
            time = 0f;
            succeeded = false;

            if (human == null || !routes.TryGetValue(human, out Route route) || route.CompletedTicket == 0) return false;

            ticket = route.CompletedTicket;
            time = route.CompletedAt;
            succeeded = route.LastSucceeded;
            return true;
        }

        public bool RequestRepath(TileHuman human, Vector3 target, int ticket, bool avoid, Vector3 avoidPoint)
        {
            if (human == null) return false;

            Route route = GetRoute(human, target);

            if (route.Pending) return false;

            route.Ticket = ticket;
            route.Avoid = avoid;
            route.AvoidPoint = avoidPoint;
            route.Pending = true;

            // Không xóa đường đã chốt.
            queue.Enqueue(new KeyValuePair<TileHuman, Route>(human, route));
            return true;
        }

        public bool HasPath(TileHuman human, Vector3 position, Vector3 target)
        {
            using var marker = DispatchMarker.Auto();

            if (human == null) return false;

            grid.Include(position);
            grid.Include(target);

            Route route = GetRoute(human, target);

            if (ValidatePath(human, route, position)) return true;
            if (route.FailedVersion == grid.Version && GameSpeed.Time < route.FailedUntil && Distance(position, route.FailedPosition) < .0001f) return false;

            dispatch.Begin(grid, human, human.GetInstanceID(), position, target, target, route.Radius, 1f, 1f, null, null, GameSpeed.Time, false, false, int.MaxValue);

            int budget = int.MaxValue;
            dispatch.Advance(ref budget, int.MaxValue);

            bool found = dispatch.Status == HumanCongestionRoute.State.Detour;

            if (found)
            {
                dispatch.CopyPath(route.Points);
                route.Start = grid.WorldToCell(position);
                route.Index = 0;
                route.FailedVersion = -1;
            }
            else
            {
                route.FailedVersion = grid.Version;
                route.FailedPosition = position;
                route.FailedUntil = GameSpeed.Time + .5f;
            }

            dispatch.Reset();
            return found;
        }

        private bool ValidatePath(TileHuman human, Route route, Vector3 position)
        {
            if (route.Points.Count == 0) return false;

            for (int i = route.Index; i < route.Points.Count; i++)
            {
                if (!grid.CanTraverseRadius(position, route.Points[i], human, route.Radius)) return false;
                position = route.Points[i];
            }

            return true;
        }

        private void UpdateCursor(Route route, Vector3 position)
        {
            Vector2Int cell = grid.WorldToCell(position);

            // ORCA có thể đưa Human tới một ô phía trước trên cùng đường.
            for (int i = route.Index; i < route.Points.Count; i++)
            {
                if (grid.WorldToCell(route.Points[i]) != cell) continue;
                route.Index = i;
                break;
            }

            float tolerance = Mathf.Max(.001f, grid.WorldCellSize * .01f);

            while (route.Index < route.Points.Count - 1 && Distance(position, route.Points[route.Index]) <= tolerance) route.Index++;
        }

        public bool NeedsRepath(TileHuman human, Vector3 position, Vector3 target)
        {
            Route route = GetRoute(human, target);

            if (route.Points.Count == 0) return true;

            UpdateCursor(route, position);

            Vector2Int cell = grid.WorldToCell(position);
            Vector2Int previous = route.Index == 0 ? route.Start : grid.WorldToCell(route.Points[route.Index - 1]);
            Vector2Int next = grid.WorldToCell(route.Points[route.Index]);

            return (cell != previous && cell != next) || !TryGetSteeringTarget(human, position, target, out _) || !ValidatePath(human, route, position);
        }

        public bool TryGetSteeringTarget(TileHuman human, Vector3 position, Vector3 target, out Vector3 waypoint)
        {
            waypoint = position;

            if (human == null) return false;

            Route route = GetRoute(human, target);

            if (route.Points.Count == 0) return false;

            UpdateCursor(route, position);

            Vector3 point = route.Points[route.Index];
            Vector2Int delta = grid.WorldToCell(point) - grid.WorldToCell(position);

            // Không đi tắt tới waypoint cách nhiều ô.
            if (Mathf.Abs(delta.x) > 1 || Mathf.Abs(delta.y) > 1) return false;

            if (delta.x != 0 && delta.y != 0)
            {
                Vector2Int cell = grid.WorldToCell(position);
                if (!grid.IsWalkable(cell + new Vector2Int(delta.x, 0), human) || !grid.IsWalkable(cell + new Vector2Int(0, delta.y), human)) return false;
            }

            if (!grid.CanTraverseRadius(position, point, human, route.Radius)) return false;

            waypoint = point;
            return true;
        }

        public bool TryGetAheadSample(TileHuman human, Vector3 position, int steps, out Vector3 sample)
        {
            sample = position;

            if (human == null || !routes.TryGetValue(human, out Route route)) return false;

            Vector2Int previous = grid.WorldToCell(position);
            int count = 0;

            for (int i = route.Index; i < route.Points.Count; i++)
            {
                Vector2Int cell = grid.WorldToCell(route.Points[i]);

                if (cell == previous) continue;

                previous = cell;

                if (++count < steps) continue;

                sample = route.Points[i];
                return true;
            }

            return false;
        }

        public void ProcessSearches(ref int budget)
        {
            using var marker = SearchMarker.Auto();

            int transitions = 64;

            while (budget > 0 && transitions-- > 0)
            {
                if (active == null)
                {
                    while (queue.Count > 0)
                    {
                        var item = queue.Dequeue();

                        if (item.Key == null || !routes.TryGetValue(item.Key, out Route current) || !ReferenceEquals(current, item.Value)) continue;

                        if (!CanSearch(item.Key))
                        {
                            item.Value.Pending = false;
                            continue;
                        }

                        activeHuman = item.Key;
                        active = item.Value;
                        BeginSearch();
                        break;
                    }

                    if (active == null) return;
                }

                if (!CanSearch(activeHuman) || !routes.TryGetValue(activeHuman, out Route registered) || !ReferenceEquals(registered, active))
                {
                    active.Pending = false;
                    EndSearch();
                    continue;
                }

                // Ô được mở thêm không hủy lượt tìm đang chạy.
                if (blockingVersion != grid.BlockingVersion) BeginSearch();

                search.Advance(ref budget, 64);

                if (search.Status == HumanCongestionRoute.State.Searching) continue;

                // Không kết luận thất bại theo grid cũ khi vừa có lối mở.
                if (search.Status != HumanCongestionRoute.State.Detour && (searchVersion != grid.Version || !searchBounds.Equals(grid.Bounds)))
                {
                    BeginSearch();
                    continue;
                }

                bool succeeded = false;

                if (search.Status == HumanCongestionRoute.State.Detour)
                {
                    search.CopyPath(candidate);

                    Vector3 position = activeHuman.transform.position;
                    Vector2Int cell = grid.WorldToCell(position);
                    int join = cell == grid.WorldToCell(searchOrigin) ? 0 : -1;

                    if (join < 0)
                    {
                        for (int i = 0; i < candidate.Count; i++)
                        {
                            if (grid.WorldToCell(candidate[i]) != cell) continue;
                            join = i;
                            break;
                        }
                    }

                    // Chỉ chốt nếu đường mới còn nối được từ vị trí hiện tại.
                    if (join >= 0 && join < candidate.Count && grid.CanTraverseRadius(position, candidate[join], activeHuman, active.Radius))
                    {
                        active.Points.Clear();
                        active.Points.AddRange(candidate);
                        active.Start = grid.WorldToCell(searchOrigin);
                        active.Index = join;
                        succeeded = true;
                    }
                }

                // Thất bại hoặc kết quả cũ: giữ nguyên đường đã chốt.
                active.LastSucceeded = succeeded;
                active.CompletedTicket = active.Ticket;
                active.CompletedAt = GameSpeed.Time;
                active.Pending = false;
                EndSearch();
            }
        }

        private static bool CanSearch(TileHuman human)
        {
            return human != null && human.isActiveAndEnabled && human.CurrentState == human.RunState && !human.IsBoarding && !human.HasBoarded;
        }

        private void BeginSearch()
        {
            searchOrigin = activeHuman.transform.position;
            grid.Include(searchOrigin);
            grid.Include(active.Target);
            searchVersion = grid.Version;
            blockingVersion = grid.BlockingVersion;
            searchBounds = grid.Bounds;
            search.Begin(grid, activeHuman, activeHuman.GetInstanceID(), searchOrigin, active.Target, active.AvoidPoint, active.Radius, 1f, 1f, null, null, GameSpeed.Time, false, active.Avoid, int.MaxValue);
        }

        private void EndSearch()
        {
            search.Reset();
            active = null;
            activeHuman = null;
        }

        public bool HasAnyExit(TileHuman[,] humans, int color, Vector3 target)
        {
            foreach (TileHuman human in humans)
            {
                if (human != null && human.CanDispatch && human.color == color && HasPath(human, human.transform.position, target)) return true;
            }

            return false;
        }
    }
}