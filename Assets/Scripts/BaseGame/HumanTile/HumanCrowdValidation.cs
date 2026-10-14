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
                ValidateOrcaDynamics();
                ValidateResponsibility();
                ValidateMerge();
                ValidateCongestion();
                ValidateLaneMode();
                ValidatePhysics();
                ValidateCommit();
                File.WriteAllText(report, "PASS: " + checks + " assertions. Shared routes, ORCA, motion, static wall safety, lifecycle and main-thread transform application.");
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

        private static void ValidateLaneMode()
        {
            var grid = new HumanNavigationGrid(NewObject("Lane grid").transform, Vector3.zero, Vector2.one, 4, 2);
            grid.SetWall(HumanAt(new Vector2Int(0, -1)), true);
            grid.SetWall(HumanAt(new Vector2Int(0, 1)), true);
            Check(grid.IsNarrowPassage(Vector3.zero, Vector3.right, null), "Side Wall pair enables lane mode.");
            Check(!grid.IsNarrowPassage(Vector3.right * 3, Vector3.right, null), "Leaving Wall pair restores ORCA.");
            var self = new HumanOrcaMath.Agent { Radius = .3f };
            var other = new HumanOrcaMath.Agent { Radius = .3f, Position = new float2(.65f, 0) };
            float speed = HumanOrcaMath.LaneStepSpeed(self, other, new float2(1, 0), 4, .02f);
            Check(speed > 0 && speed * .02f <= .05f, "Lane movement fits immediate gap.");
            other.Position = new float2(2, 0);
            Check(HumanOrcaMath.LaneStepSpeed(self, other, new float2(1, 0), 4, .02f) == 4,
                "Lane mode does not brake for distant leader.");
        }

        private static void ValidateCongestion()
        {
            var root = NewObject("Congestion grid").transform;
            var grid = new HumanNavigationGrid(root, Vector3.zero, Vector2.one, 4, 2);
            var agents = new List<HumanOrcaMath.Agent>();
            var reservations = new List<HumanCongestionRoute.Reservation>();
            var blocker = new HumanOrcaMath.Agent { Id = 2, Radius = .2f, Position = new float2(1, 0), Velocity = new float2(0, 2) };
            Check(!HumanOrcaMath.OccupiesAtArrival(new float2(1, 0), .2f, blocker, .5f), "Vacating agent does not block arrival.");
            blocker.Velocity = float2.zero; agents.Add(blocker);
            Check(HumanOrcaMath.OccupiesAtArrival(new float2(1, 0), .2f, blocker, .5f), "Stationary agent blocks arrival.");
            var route = new HumanCongestionRoute();
            Vector3 goal = new Vector3(3, 0, 0);
            route.Begin(grid, null, 1, Vector3.zero, goal, Vector3.right, .2f, 2, 2, agents, reservations, 0);
            int budget = 0; route.Advance(ref budget);
            Check(route.Status == HumanCongestionRoute.State.Searching, "Budget exhaustion is not no alternative.");
            for (int i = 0; i < 100 && route.Status == HumanCongestionRoute.State.Searching; i++)
            { budget = 4; route.Advance(ref budget, 4); }
            Check(route.Status == HumanCongestionRoute.State.Detour, "Detour found incrementally.");
            Vector3 position = Vector3.zero;
            for (int i = 0; i < 40 && route.TryWaypoint(position, out var point); i++)
            {
                Check(grid.CanTraverseRadius(position, point, null, .2f), "Detour fits footprint.");
                Check(grid.WorldToCell(point) != Vector2Int.right, "Detour does not rejoin blocked cell.");
                position = point;
            }
            Check((position - goal).sqrMagnitude < .001f, "Detour reaches destination.");
            route.Reset();
            Check(route.Status == HumanCongestionRoute.State.Clear, "Pooling clears congestion state.");
            // Closed corridor: the blocked cell is its only exit towards the goal.
            for (int x = -1; x <= 4; x++)
            { grid.SetWall(HumanAt(new Vector2Int(x, -1)), true); grid.SetWall(HumanAt(new Vector2Int(x, 1)), true); }
            grid.SetWall(HumanAt(new Vector2Int(-1, 0)), true); grid.SetWall(HumanAt(new Vector2Int(4, 0)), true);
            route.Begin(grid, null, 1, Vector3.zero, goal, Vector3.right, .2f, 2, 2, agents, reservations, 0);
            for (int i = 0; i < 100 && route.Status == HumanCongestionRoute.State.Searching; i++)
            { budget = 4; route.Advance(ref budget, 4); }
            Check(route.Status == HumanCongestionRoute.State.NoAlternative, "Only corridor must queue.");
            reservations.Add(new HumanCongestionRoute.Reservation { Id = 9, Position = new float2(0, 1), Radius = .2f, Arrival = .5f });
            Check(HumanCongestionRoute.Occupied(Vector3.forward, .5f, .2f, 1, agents, reservations, 0, 2), "Shared route arrival is reserved.");
            Check(!HumanCongestionRoute.Occupied(Vector3.forward, 1f, .2f, 1, agents, reservations, 0, 2), "Reservation is not a permanent wall.");
        }

        private static void ValidateMerge()
        {
            var a = new HumanOrcaMath.Agent { Id = 1, Radius = .3f, Position = new float2(-.6f, 0) };
            var b = new HumanOrcaMath.Agent { Id = 2, Radius = .3f, Position = new float2(.6f, 0) };
            var va = new float2(1, 2);
            var vb = new float2(-1, 2);
            Check(HumanOrcaMath.MergeConflict(a, b, va, vb, 1), "Converging streams detected before contact.");
            Check(HumanOrcaMath.MergeLeader(a, b, va, vb) == HumanOrcaMath.MergeLeader(b, a, vb, va),
                "Merge priority independent of pair traversal order.");
            Check(!HumanOrcaMath.MergeConflict(a, b, va, va, 1), "Parallel streams do not yield unnecessarily.");
            Check(!HumanOrcaMath.MergeConflict(a, b, va, -va, 1), "Opposing traffic is not treated as merging.");
            Check(!HumanOrcaMath.MergeConflict(a, b, vb, va, 1), "Diverging streams do not yield.");
            Check(HumanOrcaMath.MergeYieldScale(a, b, va, 1) < 1, "Yield begins before touching.");
            b.Position = new float2(.6f, 1);
            Check(HumanOrcaMath.MergeLeader(a, b, va, vb) == b.Id, "Forward human has priority.");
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
            Vector3 goal = grid.CellWorld(new Vector2Int(4, 4), 0f);
            Check(pathfinder.HasPath(human, human.transform.position, goal), "A*: own wall cell is an allowed start.");
            Check(pathfinder.TryGetSteeringTarget(human, human.transform.position, goal, out Vector3 first), "A*: cached route supplies steering.");
            Check(grid.CanTraverseRadius(human.transform.position, first, human, 0f), "A*: look-ahead segment is traversable.");

            grid.SetWall(human, false);
            human.transform.position = first;
            Check(pathfinder.TryGetSteeringTarget(human, first, goal, out Vector3 next), "A*: reaching look-ahead advances the cursor.");
            Check(HumanMovementMath.FlatDistance(next, goal) < HumanMovementMath.FlatDistance(first, goal), "A*: open-space cursor does not return to skipped points.");
            human.transform.position = Vector3.zero;
            pathfinder.Forget(human);
            grid.SetWall(human, true);

            Vector3 nearGoal = Vector3.right * .2f;
            Check(pathfinder.HasPath(human, human.transform.position, nearGoal), "A*: same-cell destination exists.");
            Check(pathfinder.TryGetSteeringTarget(human, human.transform.position, nearGoal, out Vector3 nearPoint) && nearPoint.x > .1f, "A*: same-cell target is not discarded.");

            var second = HumanAt(new Vector2Int(1, 0));
            Check(pathfinder.HasPath(second, second.transform.position, goal), "A*: second human has its own route.");

            var blockers = new List<TileHuman>();
            foreach (var offset in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var blocker = HumanAt(offset);
                blockers.Add(blocker);
                grid.SetWall(blocker, true);
            }
            Check(!pathfinder.HasPath(human, human.transform.position, goal), "A*: enclosed start fails without corner cutting.");
            human.transform.position = new Vector3(3, 0, 3);
            Check(pathfinder.HasPath(human, human.transform.position, goal), "A*: failed cache is specific to the start position.");
            human.transform.position = Vector3.zero;
            grid.SetWall(blockers[0], false);
            Check(pathfinder.HasPath(human, human.transform.position, goal), "A*: opened exit allows a new search.");

            Vector3 farGoal = grid.CellWorld(new Vector2Int(20, 20), 0f);
            Check(pathfinder.HasPath(human, human.transform.position, farGoal), "A*: bounds expand for a distant target.");
            Check(pathfinder.HasPath(human, human.transform.position, human.transform.position), "A*: already at target succeeds.");
        }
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

        private static float2 SolvePair(HumanOrcaMath.Agent self, HumanOrcaMath.Agent other, float2 preferred)
        {
            FixedList4096Bytes<HumanOrcaMath.Line> lines = default;
            lines.Add(HumanOrcaMath.Constraint(self, other, .8f, .02f, 0.5f, 2f));
            return HumanOrcaMath.Solve(ref lines, preferred, 2f);
        }
        private static void ValidateOrcaDynamics()
        {
            FixedList4096Bytes<HumanOrcaMath.Line> minimumLines = default;
            var minimum = HumanOrcaMath.Solve(ref minimumLines, new float2(.2f, 0), 2, 0, .8f);
            Check(math.abs(math.length(minimum) - .8f) < 1e-5f, "Unconstrained minimum speed is applied.");
            minimumLines.Add(HumanOrcaMath.WallConstraint(new float2(-1, 0), .05f, .25f));
            minimum = HumanOrcaMath.Solve(ref minimumLines, new float2(1, 0), 2, 1, .8f);
            Check(minimum.x <= .20001f, "Minimum speed cannot override a wall constraint.");
            FixedList4096Bytes<HumanOrcaMath.Line> walls = default;
            walls.Add(HumanOrcaMath.WallConstraint(new float2(-1, 0), 0, .25f));
            var sliding = HumanOrcaMath.Solve(ref walls, new float2(1, 1), 2, 1);
            Check(sliding.x <= .0001f && sliding.y > .9f, "Wall constraint preserves tangential travel.");
            walls.Add(HumanOrcaMath.WallConstraint(new float2(0, -1), 0, .25f));
            var corner = HumanOrcaMath.Solve(ref walls, new float2(1, 1), 2, 2);
            Check(corner.x <= .0001f && corner.y <= .0001f, "Closed corner remains blocked.");
            var a = new HumanOrcaMath.Agent { Id = 1, Radius = .3f, Position = new float2(-1, 0), Velocity = new float2(1, 0) };
            var b = new HumanOrcaMath.Agent { Id = 2, Radius = .3f, Position = new float2(1, 0), Velocity = new float2(-1, 0) };
            for (int i = 0; i < 200; i++)
            {
                var va = SolvePair(a, b, new float2(1, 0));
                var vb = SolvePair(b, a, new float2(-1, 0));
                a.Velocity = va; b.Velocity = vb;
                a.Position += va * .02f; b.Position += vb * .02f;
                Check(math.distance(a.Position, b.Position) >= .599f, "Opposing agents do not intersect.");
            }
            Check(a.Position.x > 0 && b.Position.x < 0, "Symmetric head-on pair passes rather than deadlocks.");
            a.Position = b.Position = float2.zero; a.Velocity = b.Velocity = float2.zero;
            var first = SolvePair(a, b, float2.zero); var second = SolvePair(b, a, float2.zero);
            Check(math.all(math.isfinite(first)) && math.length(first) > 0, "Coincident agents get finite escape velocities.");
            Check(math.length(first + second) < 1e-5f, "Coincident agents escape in opposite directions.");
            a.Position = float2.zero; b.Position = new float2(1, 0);
            a.Velocity = b.Velocity = new float2(1, 0);
            Check(math.distance(SolvePair(a, b, a.Velocity), a.Velocity) < 1e-5f, "Free same-direction following does not slow.");
            var random = new System.Random(42);
            for (int n = 0; n < 1000; n++)
            {
                FixedList4096Bytes<HumanOrcaMath.Line> lines = default;
                a.Position = float2.zero; a.Velocity = new float2(.2f, .4f);
                for (int j = 0; j < 16; j++)
                {
                    b.Id = j + 2;
                    b.Position = new float2((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                    b.Velocity = new float2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
                    lines.Add(HumanOrcaMath.Constraint(a, b, .8f, .02f, 0.5f, 2f));
                }
                var result = HumanOrcaMath.Solve(ref lines, new float2(1, 0), 2);
                Check(math.all(math.isfinite(result)) && math.length(result) <= 2.0001f, "Dense infeasible solve remains finite and bounded.");
                var constrained = walls;
                for (int j = 0; j < lines.Length; j++) constrained.Add(lines[j]);
                result = HumanOrcaMath.Solve(ref constrained, new float2(1, 1), 2, 2);
                Check(math.all(math.isfinite(result)) && result.x <= .0001f && result.y <= .0001f,
                    "Crowd constraints cannot override static walls.");
            }
        }

        private static void ValidateResponsibility()
        {
            FixedList4096Bytes<HumanOrcaMath.Line> wall = default, open = default;
            wall.Add(HumanOrcaMath.WallConstraint(new float2(1, 0), 0, .25f));
            var a = new HumanOrcaMath.Agent { Id = 1, Radius = .3f };
            var b = new HumanOrcaMath.Agent { Id = 2, Radius = .3f, Position = new float2(.4f, 0) };
            var correction = new float2(-.4f, 0);
            float own = HumanOrcaMath.Responsibility(a, b, correction, ref wall, ref open, 2, 2);
            float other = HumanOrcaMath.Responsibility(b, a, -correction, ref open, ref wall, 2, 2);
            Check(own < .001f && other > .999f, "Agent against wall hands correction to free neighbour.");
            Check(math.abs(own + other - 1) < 1e-5f, "Pair shares complementary responsibility.");
            wall.Add(HumanOrcaMath.WallConstraint(new float2(-1, 0), 0, .25f));
            Check(HumanOrcaMath.CorrectionCapacity(a, new float2(1, 0), ref wall, 2) == 0,
                "Opposing walls must not cancel.");
            Check(HumanOrcaMath.CorrectionCapacity(a, new float2(0, 1), ref wall, 2) > .99f,
                "Agent can still slide along corridor.");
            b.Position = new float2(1, 0); b.Velocity = new float2(.2f, 0);
            Check(HumanOrcaMath.FollowingSpeed(a, b, new float2(2, 0), .8f) < 2, "Slower same-lane leader reduces preference.");
            b.Position = new float2(1, .7f);
            Check(HumanOrcaMath.FollowingSpeed(a, b, new float2(2, 0), .8f) == 2, "Adjacent row does not brake follower.");
            b.Position = new float2(1, 0); b.Velocity = new float2(0, 1);
            Check(HumanOrcaMath.FollowingSpeed(a, b, new float2(2, 0), .8f) == 2, "Crossing traffic is handled by ORCA.");
            b.Velocity = new float2(-1, 0);
            Check(HumanOrcaMath.FollowingSpeed(a, b, new float2(2, 0), .8f) == 2, "Opposing traffic is not a leader.");
            var random = new System.Random(76);
            for (int i = 0; i < 1000; i++)
            {
                FixedList4096Bytes<HumanOrcaMath.Line> wa = default, wb = default;
                wa.Add(HumanOrcaMath.WallConstraint(new float2(1, 0), (float)random.NextDouble(), .25f));
                wb.Add(HumanOrcaMath.WallConstraint(new float2(-1, 0), (float)random.NextDouble(), .25f));
                a.Velocity = b.Velocity = float2.zero;
                var u = new float2((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                float x = HumanOrcaMath.Responsibility(a, b, u, ref wa, ref wb, 2, 2);
                float y = HumanOrcaMath.Responsibility(b, a, -u, ref wb, ref wa, 2, 2);
                Check(math.abs(x + y - 1) < 1e-5f && x >= 0 && x <= 1, "Pair weight independent of traversal order.");
            }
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
            float expected = context.Sensor.GetAllowedDistance(Vector3.forward, 4f);
            Check(expected > 0f && expected < 2f, "Thin wall detected.");
            Check(context.Sensor.GetAllowedDistance(Vector3.back, 1f) > .99f, "Clear probe retains distance.");
            wall.transform.position = root.transform.position + new Vector3(0, context.Sensor.ScaledProbeHeight, .6f);
            Physics.SyncTransforms();
            var walls = context.Sensor.CollectWallConstraints(.02f);
            Check(walls.Length > 0, "Nearby static collider supplies velocity constraints.");
            var safeVelocity = HumanOrcaMath.Solve(ref walls, new float2(1, 5), 5, walls.Length);
            Check(safeVelocity.y < 5 && safeVelocity.x > .5f, "Static collider slows approach while allowing tangent travel.");

            // [FLOW FIELD UPDATE]: Cập nhật tên biến do logic Retry của A* đã bị xóa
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

