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

    }
}
#endif
