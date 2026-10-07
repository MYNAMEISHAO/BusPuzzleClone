using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Jobs;
using Input = BusPuzzle3D.HumanMotionMath.Input;
using Output = BusPuzzle3D.HumanMotionMath.Output;

namespace BusPuzzle3D
{
    internal sealed class HumanMotionJobs : IDisposable
    {
        private struct Pending { public HumanMovementMotor Motor; public int Version; public Input Input; }
        private readonly List<Pending> pending = new List<Pending>(128);
        private readonly Dictionary<HumanMovementMotor, int> slots = new Dictionary<HumanMovementMotor, int>();
        private readonly List<int> accepted = new List<int>(128);
        private NativeArray<Input> inputs;
        private NativeArray<Output> outputs, poses;
        private TransformAccessArray transforms;
        private static readonly ProfilerMarker ComputeMarker = new ProfilerMarker("Human.Motion.Compute");
        private static readonly ProfilerMarker ApplyMarker = new ProfilerMarker("Human.Motion.ApplyMainThread");
        private static readonly ProfilerMarker TransformMarker = new ProfilerMarker("Human.Motion.ApplyTransformJob");

        internal void Enqueue(HumanMovementMotor motor, int version, Input input)
        {
            var item = new Pending { Motor = motor, Version = version, Input = input };
            if (slots.TryGetValue(motor, out int index)) pending[index] = item;
            else { slots.Add(motor, pending.Count); pending.Add(item); }
        }

        internal void Process(bool useTransformJobs)
        {
            if (pending.Count == 0) return;
            try
            {
                Ensure(ref inputs, pending.Count); Ensure(ref outputs, pending.Count);
                for (int i = 0; i < pending.Count; i++) inputs[i] = pending[i].Input;
                using (ComputeMarker.Auto())
                {
                    var handle = new MotionJob { Inputs = inputs, Outputs = outputs }.Schedule(pending.Count, 16);
                    try
                    {
                        JobHandle.ScheduleBatchedJobs();
                        accepted.Clear();
                        for (int i = 0; i < pending.Count; i++)
                            if (pending[i].Motor != null && pending[i].Motor.CanCommit(pending[i].Version)) accepted.Add(i);
                        handle.Complete();
                    }
                    finally { handle.Complete(); }
                }
                if (useTransformJobs)
                {
                    using (TransformMarker.Auto())
                    {
                        Ensure(ref poses, accepted.Count);
                        if (!transforms.isCreated) transforms = new TransformAccessArray(Mathf.Max(16, accepted.Count));
                        while (transforms.length > 0) transforms.RemoveAtSwapBack(transforms.length - 1);
                        for (int i = 0; i < accepted.Count; i++)
                        {
                            int index = accepted[i];
                            poses[i] = outputs[index];
                            transforms.Add(pending[index].Motor.transform);
                        }
                        if (transforms.length > 0)
                        {
                            var handle = new ApplyJob { Poses = poses }.Schedule(transforms);
                            try { handle.Complete(); }
                            finally { handle.Complete(); }
                        }
                    }
                }
                using (ApplyMarker.Auto())
                    foreach (int index in accepted)
                    {
                        var item = pending[index];
                        var result = outputs[index];
                        if (!useTransformJobs) item.Motor.transform.SetPositionAndRotation(result.Position, result.Rotation);
                        item.Motor.Commit(result, item.Input.Mode);
                    }
            }
            finally { Clear(); }
        }

        internal void Clear() { pending.Clear(); slots.Clear(); accepted.Clear(); }
        private static void Ensure<T>(ref NativeArray<T> array, int count) where T : struct
        {
            if (array.IsCreated && array.Length >= count) return;
            if (array.IsCreated) array.Dispose();
            array = new NativeArray<T>(Mathf.NextPowerOfTwo(Mathf.Max(16, count)), Allocator.Persistent);
        }
        public void Dispose()
        {
            Clear();
            if (inputs.IsCreated) inputs.Dispose();
            if (outputs.IsCreated) outputs.Dispose();
            if (poses.IsCreated) poses.Dispose();
            if (transforms.isCreated) transforms.Dispose();
        }

        [BurstCompile]
        internal struct MotionJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Input> Inputs;
            [WriteOnly] public NativeArray<Output> Outputs;
            public void Execute(int index) => Outputs[index] = HumanMotionMath.Evaluate(Inputs[index]);
        }
        [BurstCompile]
        private struct ApplyJob : IJobParallelForTransform
        {
            [ReadOnly] public NativeArray<Output> Poses;
            public void Execute(int index, TransformAccess transform) => transform.SetPositionAndRotation(Poses[index].Position, Poses[index].Rotation);
        }
    }
}
