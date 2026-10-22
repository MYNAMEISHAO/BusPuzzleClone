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
        private void Process()
        {
            if (pending.Count == 0) return;
#if ENABLE_PROFILER
            using var marker = Marker.Auto();
#endif
            JobHandle handle = default;

            try
            {
#if ENABLE_PROFILER
                using (BuffersMarker.Auto())
#endif
                {
                    Ensure(ref requests, pending.Count);
                    Ensure(ref results, pending.Count);
                    Ensure(ref points, pending.Count * NeighbourCapacity);
                    Ensure(ref pairWeights, pending.Count * NeighbourCapacity);
                }

#if ENABLE_PROFILER
                using (CaptureMarker.Auto())
#endif
                {
                    CaptureRequests();
                }

#if ENABLE_PROFILER
                using (NeighboursMarker.Auto())
#endif
                {
                    CollectNeighbours();
                }

                // Hai hàm này đã có marker bên trong.
                PrepareRoutes();
                PrepareGridPairWeights();

#if ENABLE_PROFILER
                using (ScheduleMarker.Auto())
#endif
                {
                    handle = new OrcaJob { Requests = requests, Neighbours = points, PairWeights = pairWeights, Results = results }.Schedule(pending.Count, 16);
                }

#if ENABLE_PROFILER
                using (CompleteMarker.Auto())
#endif
                {
                    handle.Complete();
                }

#if ENABLE_PROFILER
                using (ApplyMarker.Auto())
#endif
                {
                    for (int i = 0; i < pending.Count; i++)
                    {
                        var item = pending[i];
                        Vector3 velocity = new Vector3(results[i].x, 0f, results[i].y);
                        if (item.Movement != null) item.Movement.ApplyOrca(item.Version, velocity, item.DeltaTime);
                    }
                }
            }
            finally
            {
                handle.Complete();
                pending.Clear();
                snapshotIndices.Clear();
            }
        }

        private void CaptureRequests()
        {
            snapshotIndices.Clear();

            for (int i = 0; i < pending.Count; i++)
            {
                var item = pending[i];
                var c = item.Context;
                float2 preferred = Flat(item.Preferred);

                bool narrow;
#if ENABLE_PROFILER
                using (NarrowMarker.Auto())
#endif
                narrow = c.PathGuide.IsNarrowPassage(item.Preferred);
                bool stuck = item.Movement != null && item.Movement.BypassOrcaWhileStuck;
                bool bypassOrca = narrow || stuck;

                FixedList4096Bytes<HumanOrcaMath.Line> walls = default;

                // Chỉ dựng ràng buộc Wall khi Human thực sự dùng ORCA.
                if (!bypassOrca)
                {
#if ENABLE_PROFILER
                    using (WallCollectMarker.Auto())
#endif
                    walls = c.Sensor.CollectWallConstraints(item.DeltaTime);

#if ENABLE_PROFILER
                    using (WallCheckMarker.Auto())
#endif
                    for (int j = 0; j < walls.Length; j++)
                    {
                        if (HumanOrcaMath.Det(walls[j].Direction, walls[j].Point - preferred) <= .0001f) continue;
                        c.PathGuide.ReportBlockedStep();
                        break;
                    }
                }

#if ENABLE_PROFILER
                using var writeScope = WriteRequestMarker.Auto();
#endif
                var agent = new HumanOrcaMath.Agent { Position = Flat(c.Transform.position), Velocity = Flat(c.Motor.Velocity), Radius = c.Sensor.AgentRadius, Id = c.HumanId, SnapshotIndex = i };
                requests[i] = new Request
                {
                    Agent = agent,
                    Preferred = preferred,
                    Horizon = Mathf.Max(.05f, c.Steering.timeHorizon),
                    DeltaTime = item.DeltaTime,
                    MaxSpeed = c.Motor.EffectiveMaxSpeed,
                    MinSpeed = 0f,
                    LateralSpacing = c.Steering.lateralSpacing,
                    LateralStrength = bypassOrca ? 0f : c.Steering.lateralSpreadStrength * BoardingSpreadFade(c),
                    NarrowPassage = narrow,
                    LaneMotion = bypassOrca,
                    OverlapRecoveryTime = Mathf.Max(.01f, c.Steering.overlapRecoveryTime),
                    MaxOverlapRecoverySpeed = c.Steering.maxOverlapRecoverySpeed,
                    Start = i * NeighbourCapacity,
                    Walls = walls
                };
                snapshotIndices[c.HumanId] = i;

            }
        }

    }
}
