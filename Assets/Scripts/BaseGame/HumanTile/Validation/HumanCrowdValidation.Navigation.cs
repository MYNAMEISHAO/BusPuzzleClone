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

        private static void ValidatePaths()
        {
            var map = NewObject("Map");
            var grid = new HumanNavigationGrid(map.transform, Vector3.zero, Vector2.one, 6, 2);
            var pathfinder = new HumanGridPathfinder(grid);
            var human = HumanAt(Vector2Int.zero);
            grid.SetWall(human, true);
            Vector3 goalWorld = grid.CellWorld(new Vector2Int(4, 4), 0f);

            // [FLOW FIELD UPDATE]: Kiểm tra hướng đi Flow Field thay vì dò mảng Waypoint
            Check(pathfinder.TryGetFlowDirection(human, human.transform.position, goalWorld, out Vector3 dir), "Own occupied start must be escapable.");

            Check(pathfinder.TryGetFlowTarget(human, human.transform.position, goalWorld, out Vector3 exit), "Occupied own cell gets exit.");
            Vector2Int exitCell = grid.WorldToCell(exit);
            Check(Mathf.Abs(exitCell.x) <= 1 && Mathf.Abs(exitCell.y) <= 1 && exitCell != Vector2Int.zero,
                "Flow escape returns immediate verified cell.");
            Check(grid.CanTraverse(human.transform.position, exit, human), "Escape segment is traversable.");
            Vector3 sameCellTarget = human.transform.position + Vector3.right * .2f;
            Check(pathfinder.TryGetFlowDirection(human, human.transform.position, sameCellTarget, out var inCellDirection)
                && inCellDirection.x > .9f, "Same-cell goal retains direction until actual arrival.");
            var second = HumanAt(new Vector2Int(1, 0));
            Check(pathfinder.TryGetFlowDirection(second, second.transform.position, goalWorld, out _), "Second start shares the goal field.");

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
            Check(!pathfinder.TryGetFlowDirection(human, human.transform.position, goalWorld, out _), "Enclosed start must fail after invalidation.");

            grid.SetWall(blockers[0], false);
            Check(pathfinder.TryGetFlowDirection(human, human.transform.position, goalWorld, out _), "Opening an exit invalidates failed field.");

            grid.Include(new Vector3(20, 0, 20));
            Vector3 farGoal = grid.CellWorld(new Vector2Int(20, 20), 0f);
            Check(pathfinder.TryGetFlowDirection(human, human.transform.position, farGoal, out _), "Bounds expansion supports a new goal.");
            Check(pathfinder.TryGetFlowDirection(human, human.transform.position, human.transform.position, out _) == true, "Already at goal returns true.");
        }

    }
}
#endif
