#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace BusPuzzle3D
{
    // Small deterministic regression suite. Runs against real Unity/PhysX/Jobs,
    // never saves a scene or changes authored objects.
    public static partial class HumanCrowdValidation
    {
        private static HumanMotionMath.Input MotionInput() => new HumanMotionMath.Input {
            Position = new float3(1, 2, 3), Velocity = new float3(0, 0, 2), Rotation = quaternion.identity,
            DeltaTime = .02f, Allowed = 100, RotationSpeed = 720 };

        private static void ValidateMotion()
        {
            for (int i = 0; i < 100; i++)
            {
                var input = MotionInput(); input.Allowed = i * .0005f;
                var result = HumanMotionMath.Evaluate(input);
                Check(result.Distance <= input.Allowed + 1e-6f, "Wall cap respected.");
                Check(math.abs(result.Position.y - input.Position.y) < 1e-6f, "Height preserved.");
                Check(math.distance(result.Velocity * input.DeltaTime, result.Position - input.Position) < 1e-6f, "Snapshot velocity is actual displacement.");
            }
        }

        private static void ValidateCrowdIndices()
        {
            using var requestsOwner = new NativeArray<HumanAvoidanceJobs.Request>(2, Allocator.TempJob);
            var requests = requestsOwner;
            using var pointsOwner = new NativeArray<HumanOrcaMath.Agent>(2, Allocator.TempJob);
            var points = pointsOwner;
            using var results = new NativeArray<float2>(2, Allocator.TempJob);
            for (int i = 0; i < 2; i++)
            {
                var self = new HumanOrcaMath.Agent { Id = i, Radius = .3f, SnapshotIndex = i,
                    Position = new float2(i == 0 ? -.1f : .1f, 0) };
                points[1 - i] = self;
                requests[i] = new HumanAvoidanceJobs.Request { Agent = self, Start = i, Count = 1,
                    MaxSpeed = 2, DeltaTime = .02f, Horizon = .8f, OverlapRecoveryTime = .5f, MaxOverlapRecoverySpeed = 2 };
            }
            new HumanAvoidanceJobs.OrcaJob { Requests = requests, Neighbours = points, Results = results }.Schedule(2, 1).Complete();
            Check(results[0].x < 0 && results[1].x > 0, "Overlapping pair separates.");
            Check(math.length(results[0] + results[1]) < 1e-5f, "Reciprocal pair is symmetric.");
            Check(math.length(results[0]) <= 2.00001f, "Infeasible constraints respect speed bound.");
        }

        private static void ValidatePhysics()
        {
            var context = ContextFixture(out var root);
            var wall = NewObject("Wall");
            wall.transform.position = root.transform.position + new Vector3(0, context.Sensor.ScaledProbeHeight, 2f);
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(2f, 2f, .1f);
            wall.SetActive(true);
            Physics.SyncTransforms();
            float expected = context.Sensor.GetAllowedDistance(Vector3.forward, 4f);
            Check(expected > 0f && expected < 2f, "Thin wall detected.");
            Check(context.Sensor.GetAllowedDistance(Vector3.back, 1f) > .99f, "Clear probe retains distance.");
            wall.transform.position = root.transform.position + new Vector3(0, context.Sensor.ScaledProbeHeight, .6f);
            Physics.SyncTransforms();
            var walls = context.Sensor.CollectWallConstraints(.02f);
            Check(walls.Length > 0, "Nearby static collider supplies velocity constraints.");
            var safeVelocity = HumanOrcaMath.Solve(ref walls, new float2(1, 5), 5, walls.Length);
            Check(safeVelocity.y < 5 && safeVelocity.x > .5f, "Static collider slows approach while allowing tangent travel.");
            Set(context.PathGuide, "nextRouteCheck", GameSpeed.Time + .5f);
            context.PathGuide.ReportBlockedStep();
            var retry = typeof(HumanPathGuide).GetField("nextRouteCheck", BindingFlags.NonPublic | BindingFlags.Instance);
            Check((float)retry.GetValue(context.PathGuide) == 0f, "Blocked step resets route check immediately.");
            wall.SetActive(false);
        }

        private static void ValidateCommit()
        {
            var context = ContextFixture(out var root);
            root.SetActive(true);
            var input = MotionInput();
            input.Position = root.transform.position;

            input.Allowed = .03f;
            using var batch = new HumanMotionJobs();
            var versionField = typeof(HumanMovementMotor).GetField("motionVersion", BindingFlags.NonPublic | BindingFlags.Instance);
            int version = (int)versionField.GetValue(context.Motor);
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            batch.Process();
            Vector3 expected = root.transform.position;
            Check(Vector3.Distance(expected, input.Position) > 0f, "Main-thread apply moved the valid runner.");
            root.transform.position = input.Position;
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            batch.Process();
            Check(Vector3.Distance(root.transform.position, expected) < .00001f, "Repeated main-thread apply matches prior result.");
            root.transform.position = input.Position;
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            context.Motor.Stop();
            batch.Process();
            Check(Vector3.Distance(root.transform.position, input.Position) == 0f, "Stopped/pooled runner rejects stale output.");
            root.SetActive(false);
        }

    }
}
#endif
