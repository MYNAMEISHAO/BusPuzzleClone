using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class HumanAvoidanceJobs : MonoBehaviour
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker NarrowMarker = new Unity.Profiling.ProfilerMarker("Human.ORCA.Capture.NarrowPassage");

        private static readonly Unity.Profiling.ProfilerMarker WallCollectMarker = new Unity.Profiling.ProfilerMarker("Human.ORCA.Capture.CollectWalls");

        private static readonly Unity.Profiling.ProfilerMarker WallCheckMarker = new Unity.Profiling.ProfilerMarker("Human.ORCA.Capture.CheckBlocked");

        private static readonly Unity.Profiling.ProfilerMarker WriteRequestMarker = new Unity.Profiling.ProfilerMarker("Human.ORCA.Capture.WriteRequest");

#endif
        private const int NeighbourCapacity = 32;

        internal struct Request
        {
            public HumanOrcaMath.Agent Agent;
            public float2 Preferred;
            public float Horizon, DeltaTime, MaxSpeed, MinSpeed;
            public float LateralSpacing, LateralStrength;
            public float OverlapRecoveryTime, MaxOverlapRecoverySpeed;
            public bool AllowQueue, NarrowPassage, LaneMotion;
            public int Start, Count;
            public FixedList4096Bytes<HumanOrcaMath.Line> Walls;
        }

        private struct Pending
        {
            public HumanLocalMovement Movement;
            public HumanMovementContext Context;
            public int Version;
            public Vector3 Preferred;
            public float DeltaTime;
        }

        private static HumanAvoidanceJobs instance;

#if ENABLE_PROFILER
        private static readonly ProfilerMarker Marker = new ProfilerMarker("Human.ORCA.Batch");

        private static readonly ProfilerMarker RouteMarker = new ProfilerMarker("Human.Path.CongestionRoutes");

        private static readonly ProfilerMarker PairMarker = new ProfilerMarker("Human.ORCA.GridPairWeights");

        private static readonly ProfilerMarker BuffersMarker = new ProfilerMarker("Human.ORCA.PrepareBuffers");

        private static readonly ProfilerMarker CaptureMarker = new ProfilerMarker("Human.ORCA.CaptureRequests");

        private static readonly ProfilerMarker NeighboursMarker = new ProfilerMarker("Human.ORCA.CollectNeighbours");

        private static readonly ProfilerMarker ScheduleMarker = new ProfilerMarker("Human.ORCA.Schedule");

        private static readonly ProfilerMarker CompleteMarker = new ProfilerMarker("Human.ORCA.Complete");

        private static readonly ProfilerMarker ApplyMarker = new ProfilerMarker("Human.ORCA.ApplyResults");

#endif
        private readonly List<Pending> pending = new List<Pending>(128);

        private readonly List<HumanNeighbourGrid.Neighbour> neighbours = new List<HumanNeighbourGrid.Neighbour>(64);

        private readonly Dictionary<ulong, int> neighbourSlots = new Dictionary<ulong, int>(1024);

        private readonly Dictionary<int, int> snapshotIndices = new Dictionary<int, int>(128);

        private readonly List<HumanOrcaMath.Agent> trafficSnapshot = new List<HumanOrcaMath.Agent>(128);

        private readonly List<HumanCongestionRoute.Reservation> routeReservations = new List<HumanCongestionRoute.Reservation>(128);

        private readonly HumanCrowdDensity crowdDensity = new HumanCrowdDensity();

        private NativeArray<Request> requests;

        private NativeArray<HumanOrcaMath.Agent> points;

        private NativeArray<float2> results;

        private NativeArray<float> pairWeights;

        private int routeCursor;

        private int routeBudget;

        private int routeBudgetFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        public static void EnsureCreated()
        {
            if (instance == null) instance = new GameObject("Human ORCA Jobs").AddComponent<HumanAvoidanceJobs>();
        }

        internal static void Enqueue(HumanLocalMovement movement, int version, HumanMovementContext context, Vector3 preferred, float dt)
        {
            EnsureCreated();
            instance.pending.Add(new Pending { Movement = movement, Version = version, Context = context, Preferred = preferred, DeltaTime = dt });
        }

        internal static void ProcessPending()
        {
            if (instance != null && instance.isActiveAndEnabled) instance.Process();
        }

        private static float2 Flat(Vector3 value) => new float2(value.x, value.z);

        private static void Ensure<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }

        private void OnDisable()
        {
            crowdDensity.Clear();
            snapshotIndices.Clear();
            pending.Clear();
            trafficSnapshot.Clear();
            routeReservations.Clear();
            routeBudgetFrame = -1;
            routeCursor = 0;
            if (requests.IsCreated) requests.Dispose();
            if (points.IsCreated) points.Dispose();
            if (results.IsCreated) results.Dispose();
            if (pairWeights.IsCreated) pairWeights.Dispose();
            if (instance == this) instance = null;
        }

    }
}
