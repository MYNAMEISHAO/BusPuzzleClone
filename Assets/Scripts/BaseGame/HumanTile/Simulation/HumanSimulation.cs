using System;
using System.Collections.Generic;

namespace BusPuzzle3D
{
    // Chủ sở hữu nhịp mô phỏng; Unity callback nằm ở HumanUpdateManager.
    internal sealed class HumanSimulation : IDisposable
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker RegistryMarker = new Unity.Profiling.ProfilerMarker("Human.Update.CaptureRegistry");
        private static readonly Unity.Profiling.ProfilerMarker NavigationMarker = new Unity.Profiling.ProfilerMarker("Human.Path.PrepareSharedFields");
        private static readonly Unity.Profiling.ProfilerMarker SimulationMarker = new Unity.Profiling.ProfilerMarker("Human.Update.SimulationTick");
#endif
        private readonly HumanUpdateRegistry<TileHuman> humans = new HumanUpdateRegistry<TileHuman>();
        private readonly HashSet<TileHumanContainer> navigationOwners = new HashSet<TileHumanContainer>();
        private readonly HumanMotionJobs motion = new HumanMotionJobs();
        private const int RouteGroupCount = 5;
        private int currentRouteGroup = -1;

        public void Add(TileHuman human) => humans.Add(human);
        public void Remove(TileHuman human) => humans.Remove(human);
        public void QueueMotion(HumanMovementMotor motor, int version, HumanMotionMath.Input input)
            => motion.Enqueue(motor, version, input);

        public bool CanRefreshRoute(int humanId)
        {
            uint hash = unchecked((uint)humanId);
            hash ^= hash >> 16;
            hash = unchecked(hash * 0x7feb352du);
            hash ^= hash >> 15;
            return (int)(hash % RouteGroupCount) == currentRouteGroup;
        }

        public void Tick()
        {
            currentRouteGroup = (currentRouteGroup + 1) % RouteGroupCount;
            List<KeyValuePair<TileHuman, int>> snapshot;
#if ENABLE_PROFILER
            using (RegistryMarker.Auto())
#endif
            snapshot = humans.Capture();
            PrepareNavigation(snapshot);
#if ENABLE_PROFILER
            using (SimulationMarker.Auto())
#endif
            foreach (var item in snapshot)
            {
                if (humans.Valid(item)) item.Key.ManualFixedUpdate();
            }

            // Giữ thứ tự: tạo yêu cầu -> giải ORCA -> kiểm tra và áp dụng motion.
            HumanAvoidanceJobs.ProcessPending();
            motion.Process();
        }

        private void PrepareNavigation(List<KeyValuePair<TileHuman, int>> snapshot)
        {
#if ENABLE_PROFILER
            using var scope = NavigationMarker.Auto();
#endif
            navigationOwners.Clear();
            foreach (var item in snapshot)
                if (humans.Valid(item) && item.Key.Owner != null) navigationOwners.Add(item.Key.Owner);
            foreach (var owner in navigationOwners) owner.PrepareNavigationStep();
            navigationOwners.Clear();
        }

        public void Dispose() => motion.Dispose();
    }
}
