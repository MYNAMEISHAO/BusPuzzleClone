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
    public static class HumanCrowdValidation
    {
        private static readonly List<GameObject> objects = new List<GameObject>();
        private static int checks;

        [MenuItem("Tools/Bus Puzzle/Validate Crowd Pipeline")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run validation outside Play Mode.");
            checks = 0;
            string report = Path.Combine(Path.GetTempPath(), "BusPuzzleCrowdValidation.txt");
            var previousScene = SceneManager.GetActiveScene();
            var testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(testScene);
            try
            {
                ValidatePaths();
                ValidateMotion();
                ValidateCrowdIndices();
                ValidatePhysics();
                ValidateCommit();
                File.WriteAllText(report, "PASS: " + checks + " assertions. Shared routes, motion jobs, neighbour indices, physics batches, lifecycle and transform modes.");
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Crowd validation", "Passed " + checks + " checks.\n" + report, "OK");
            }
            catch (Exception error)
            {
                File.WriteAllText(report, "FAIL\n" + error);
                throw;
            }
            finally
            {
                for (int i = objects.Count - 1; i >= 0; i--)
                    if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
                objects.Clear();
                ComponentCache.ClearColliderOwners();
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
        }

        private static GameObject NewObject(string name)
        {
            var go = new GameObject("Validation " + name);
            go.SetActive(false);
            objects.Add(go);
            return go;
        }
        private static void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Set(object target, string name, object value)
        {
            var type = target.GetType();
            var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null) property.SetValue(target, value);
            else type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
        }
        private static TileHuman HumanAt(Vector2Int cell)
        {
            var go = NewObject("Human");
            go.transform.position = new Vector3(cell.x, 0f, cell.y);
            return go.AddComponent<TileHuman>();
        }

        private static void ValidatePaths()
        {
            var map = NewObject("Map");
            var grid = new HumanNavigationGrid(map.transform, Vector3.zero, Vector2.one, 6, 2);
            var pathfinder = new HumanGridPathfinder(grid);
            var human = HumanAt(Vector2Int.zero);
            grid.SetWall(human, true);
            var path = new List<Vector2Int>();
            var goal = new Vector2Int(4, 4);
            Check(pathfinder.TryBuildPath(human, Vector2Int.zero, goal, path), "Own occupied start must be escapable.");
            Check(path.Count == 8 && path[path.Count - 1] == goal, "Shared field shortest route.");
            var second = HumanAt(new Vector2Int(1, 0));
            Check(pathfinder.TryBuildPath(second, new Vector2Int(1, 0), goal, path) && path.Count == 7, "Second start shares the goal field.");
            var fields = (System.Collections.IDictionary)typeof(HumanGridPathfinder)
                .GetField("reachableByGoal", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pathfinder);
            Check(fields.Count == 1, "One field per unchanged goal.");
            var blockers = new List<TileHuman>();
            foreach (var offset in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var blocker = HumanAt(offset);
                blockers.Add(blocker);
                grid.SetWall(blocker, true);
            }
            Check(!pathfinder.TryBuildPath(human, Vector2Int.zero, goal, path) && path.Count == 0, "Enclosed start must fail after invalidation.");
            grid.SetWall(blockers[0], false);
            Check(pathfinder.TryBuildPath(human, Vector2Int.zero, goal, path), "Opening an exit invalidates failed field.");
            Vector2Int previous = Vector2Int.zero;
            foreach (var cell in path)
            {
                Check(grid.IsWalkable(cell, human) && Mathf.Abs(cell.x - previous.x) + Mathf.Abs(cell.y - previous.y) == 1, "Route crosses only adjacent walkable cells.");
                previous = cell;
            }
            grid.Include(new Vector3(20, 0, 20));
            Check(pathfinder.TryBuildPath(human, Vector2Int.zero, new Vector2Int(20, 20), path), "Bounds expansion supports a new goal.");
            Check(pathfinder.TryBuildPath(human, Vector2Int.zero, Vector2Int.zero, path) && path.Count == 0, "Already at goal.");
        }

        private static HumanMotionMath.Input MotionInput()
        {
            return new HumanMotionMath.Input { Position = new float3(1, 2, 3), Rotation = quaternion.identity,
                Direction = new float3(0, 0, 1), Best = new float3(0, 0, 1), Desired = new float3(0, 0, 1),
                DeltaTime = .02f, Allowed = 100f, SteeringDistance = 100f, Clearance = 1f,
                MaxSpeed = 5f, MinSpeed = .8f, Acceleration = 8f, StartupDuration = .2f,
                RotationSpeed = 720f, DirectionSmooth = 12f, MaxAngle = 170f, TurnSlow = .6f, ObstacleSlow = .8f, Mode = 1 };
        }
        private static void ValidateMotion()
        {
            const int count = 512;
            using var inputsOwner = new NativeArray<HumanMotionMath.Input>(count, Allocator.TempJob);
            var inputs = inputsOwner;
            using var outputs = new NativeArray<HumanMotionMath.Output>(count, Allocator.TempJob);
            for (int i = 0; i < count; i++)
            {
                var data = MotionInput();
                float yaw = math.radians(i * 37f);
                data.Best = new float3(math.sin(yaw), 0, math.cos(yaw));
                data.Allowed = i % 9 * .007f;
                data.SteeringDistance = i % 7 * .01f;
                data.Speed = i % 6;
                data.Startup = i % 3 == 0 ? 0f : 1f;
                data.Mode = i % 2 + 1;
                inputs[i] = data;
            }
            new HumanMotionJobs.MotionJob { Inputs = inputs, Outputs = outputs }.Schedule(count, 16).Complete();
            for (int i = 0; i < count; i++)
            {
                var data = inputs[i];
                var result = outputs[i];
                Check(math.all(math.isfinite(result.Position)) && math.all(math.isfinite(result.Rotation.value)), "Finite motion output.");
                Check(result.Distance <= data.Allowed + 1e-6f && result.Distance <= data.SteeringDistance + 1e-6f, "Motion cannot exceed wall or waypoint clearance.");
                Check(math.abs(result.Position.y - data.Position.y) < 1e-6f, "Planar travel preserves height.");
                float angle = math.degrees(2f * math.acos(math.clamp(math.abs(math.dot(result.Rotation.value, data.Rotation.value)), 0f, 1f)));
                Check(angle <= data.RotationSpeed * data.DeltaTime + .01f, "Rotation is bounded per step.");
                var expected = HumanMotionMath.Evaluate(data);
                Check(math.distance(result.Position, expected.Position) < .00001f, "Scheduled motion matches scalar reference.");
            }
            var initial = HumanMotionMath.Evaluate(MotionInput());
            Check(initial.Speed > 0f && initial.Speed < .8f, "Startup must not force minimum run speed.");
            var paused = MotionInput(); paused.DeltaTime = 0f;
            Check(math.distance(HumanMotionMath.Evaluate(paused).Position, paused.Position) == 0f, "Paused motion stays still.");
            var opposite = HumanMotionMath.BlendDirection(new float3(0, 0, 1), new float3(0, 0, -1), 12f, .02f);
            Check(math.all(math.isfinite(opposite)) && math.abs(math.length(opposite) - 1f) < .00001f, "Opposite headings remain normalized.");
        }

        private static void ValidateCrowdIndices()
        {
            using var pointsOwner = new NativeArray<HumanAvoidanceJobs.Neighbour>(2, Allocator.TempJob);
            var points = pointsOwner;
            using var indicesOwner = new NativeArray<int>(2, Allocator.TempJob);
            var indices = indicesOwner;
            using var requestsOwner = new NativeArray<HumanAvoidanceJobs.Request>(2, Allocator.TempJob);
            var requests = requestsOwner;
            using var results = new NativeArray<HumanAvoidanceJobs.Result>(2, Allocator.TempJob);
            using var crowd = new NativeArray<float>(10, Allocator.TempJob);
            points[0] = new HumanAvoidanceJobs.Neighbour { Id = 1, Position = new float3(-.1f, 0, 0) };
            points[1] = new HumanAvoidanceJobs.Neighbour { Id = 2, Position = new float3(.1f, 0, 0) };
            indices[0] = 1; indices[1] = 0;
            for (int i = 0; i < 2; i++) requests[i] = new HumanAvoidanceJobs.Request
            {
                Origin = points[i].Position, Id = points[i].Id, Heading = new float3(0, 0, 1), Desired = new float3(0, 0, 1),
                Start = i, Count = 1, SampleStart = i * 5, SampleCount = 5, MaxAngle = 170f,
                SeparationRadius = 1f, CrowdRadius = 1f, CrowdDistance = 0f, PushDistance = .6f
            };
            new HumanAvoidanceJobs.CrowdJob { Requests = requests, Neighbours = points, Indices = indices, Results = results, Crowd = crowd }.Schedule(2, 1).Complete();
            Check(results[0].Push.x < 0 && results[1].Push.x > 0, "Shared indices retain opposite push directions.");
            Check(math.length(results[0].Push + results[1].Push) < .00001f, "Pair push stays symmetric.");
            for (int i = 0; i < 10; i++) Check(math.abs(crowd[i] - .5f) < .00001f, "Crowd scores use indexed neighbours.");
        }

        private static HumanMovementContext ContextFixture(out GameObject root)
        {
            root = NewObject("Runner");
            root.transform.position = new Vector3(1000, 1000, 1000);
            var human = root.AddComponent<TileHuman>();
            var movement = root.AddComponent<HumanLocalMovement>();
            var container = NewObject("Container").AddComponent<TileHumanContainer>();
            container.transform.position = root.transform.position;
            var grid = new HumanNavigationGrid(container.transform, Vector3.zero, Vector2.one, 20, 2);
            Set(container, "NavigationGrid", grid);
            Set(human, "owner", container);
            Set(human, "CurrentState", human.RunState);
            var context = new HumanMovementContext(root.transform, movement);
            context.Initialize(human);
            context.Sensor.obstacleMask = 1;
            context.Sensor.humanMask = 1 << 6;
            context.Sensor.RefreshMask();
            var car = NewObject("Car").AddComponent<Car>();
            Set(car, "IsParked", true);
            context.SetTarget(car);
            return context;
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
            using var batch = new HumanPhysicsBatch();
            batch.Add(context.Sensor, Vector3.forward, 4f, false);
            batch.Add(context.Sensor, Vector3.back, 1f, false);
            batch.Run();
            float expected = context.Sensor.GetAllowedDistance(Vector3.forward, 4f);
            Check(expected > 0f && expected < 2f, "Thin wall detected.");
            Check(Mathf.Abs(batch[0] - expected) < .001f, "Batch wall clearance matches synchronous cast.");
            Check(Mathf.Abs(batch[1] - 1f) < .001f, "Clear probe retains requested distance.");
            wall.SetActive(false);
        }

        private static void ValidateCommit()
        {
            var context = ContextFixture(out var root);
            root.SetActive(true);
            var input = MotionInput();
            input.Position = root.transform.position;
            input.Startup = 1f;
            input.Speed = 2f;
            input.Allowed = .03f;
            using var batch = new HumanMotionJobs();
            var versionField = typeof(HumanMovementMotor).GetField("motionVersion", BindingFlags.NonPublic | BindingFlags.Instance);
            int version = (int)versionField.GetValue(context.Motor);
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            batch.Process(false);
            Vector3 expected = root.transform.position;
            Check(Vector3.Distance(expected, input.Position) > 0f, "Main-thread apply moved the valid runner.");
            root.transform.position = input.Position;
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            batch.Process(true);
            Check(Vector3.Distance(root.transform.position, expected) < .00001f, "Transform job matches main-thread apply.");
            root.transform.position = input.Position;
            context.Motor.BeginSimulationStep();
            batch.Enqueue(context.Motor, version, input);
            context.Motor.Stop();
            batch.Process(false);
            Check(Vector3.Distance(root.transform.position, input.Position) == 0f, "Stopped/pooled runner rejects stale output.");
            root.SetActive(false);
        }
    }
}
#endif
