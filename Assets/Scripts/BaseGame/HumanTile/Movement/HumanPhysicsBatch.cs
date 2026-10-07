using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;

namespace BusPuzzle3D
{
    // Owns only scratch data. All queries finish before the manager moves any roots.
    internal sealed class HumanPhysicsBatch : IDisposable
    {
        private struct Probe
        {
            public HumanAvoidanceSensor Sensor;
            public Vector3 Direction;
            public float Distance;
            public bool IncludeHumans;
        }
        private readonly List<Probe> probes = new List<Probe>(512);
        private readonly List<float> clearances = new List<float>(512);
        private NativeArray<SpherecastCommand> commands;
        private NativeArray<RaycastHit> hits;
        private static readonly ProfilerMarker Marker = new ProfilerMarker("Human.Physics.DirectionBatch");
        public void Clear() { probes.Clear(); clearances.Clear(); }
        public int Add(HumanAvoidanceSensor sensor, Vector3 direction, float distance, bool includeHumans)
        {
            int index = probes.Count;
            probes.Add(new Probe { Sensor = sensor, Direction = direction, Distance = distance, IncludeHumans = includeHumans });
            clearances.Add(0f);
            return index;
        }
        public float this[int index] => clearances[index];
        public void Run()
        {
            if (probes.Count == 0) return;
            using (Marker.Auto())
            {
                if (!commands.IsCreated || commands.Length < probes.Count)
                {
                    Dispose();
                    int capacity = Mathf.NextPowerOfTwo(Mathf.Max(16, probes.Count));
                    commands = new NativeArray<SpherecastCommand>(capacity, Allocator.Persistent);
                    hits = new NativeArray<RaycastHit>(capacity, Allocator.Persistent);
                }
                for (int i = 0; i < probes.Count; i++)
                {
                    var p = probes[i];
                    commands[i] = p.Sensor.CreateForwardCommand(p.Direction, p.Distance, p.IncludeHumans);
                }
                var handle = SpherecastCommand.ScheduleBatch(commands.GetSubArray(0, probes.Count),
                    hits.GetSubArray(0, probes.Count), 16, 1);
                try
                {
                    JobHandle.ScheduleBatchedJobs();
                    // Grid tracing is independent main-thread work while PhysX queries run.
                    for (int i = 0; i < probes.Count; i++)
                        clearances[i] = probes[i].Sensor.GetGridClearance(probes[i].Direction, probes[i].Distance);
                    handle.Complete();
                    for (int i = 0; i < probes.Count; i++)
                    {
                        var p = probes[i];
                        clearances[i] = Mathf.Min(clearances[i],
                            p.Sensor.ResolveForwardCommand(hits[i], p.Direction, p.Distance, p.IncludeHumans, false));
                    }
                }
                finally { handle.Complete(); }
            }
        }
        public void Dispose()
        {
            if (commands.IsCreated) commands.Dispose();
            if (hits.IsCreated) hits.Dispose();
        }
    }
}
