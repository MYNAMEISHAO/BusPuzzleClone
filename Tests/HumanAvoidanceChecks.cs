using System;
using System.Collections.Generic;
using BusPuzzle3D;
using UnityEngine;

class AvoidanceChecks
{
    static int checks;
    static void Check(bool condition, string name)
    { if (!condition) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
    static void Main()
    {
        var planes = new List<HumanAvoidance.Plane>();
        Check(HumanAvoidance.Solve(new Vector2(3, 0), 2, planes, out var v) && Math.Abs(v.magnitude - 2) < .0001f,
            "Free movement respects speed limit");
        planes.Add(new HumanAvoidance.Plane(Vector2.right, .5f));
        planes.Add(new HumanAvoidance.Plane(Vector2.up, .5f));
        Check(HumanAvoidance.Solve(Vector2.zero, 2, planes, out v) && (v - new Vector2(.5f, .5f)).sqrMagnitude < .0001f,
            "Intersecting constraints remain satisfied");
        planes.Add(new HumanAvoidance.Plane(Vector2.left, 1));
        Check(!HumanAvoidance.Solve(Vector2.zero, 2, planes, out v) && v == Vector2.zero,
            "Impossible crowd stops without NaN");
        Check(HumanAvoidance.ClosestDistanceSq(new Vector2(2, -2), new Vector2(-2, 2), 2) < .0001f,
            "Departure catches crossing between sample times");
        Check(HumanAvoidance.ClosestDistanceSq(new Vector2(2, 0), Vector2.zero, 2) == 4,
            "Parallel separated traffic stays clear");
        var cornerRoute = new List<Vector3> { new Vector3(0, 0, 1), new Vector3(2, 0, 1) };
        var crossingRoute = new List<Vector3> { new Vector3(1, 0, 2) };
        Check(HumanAvoidance.RoutesConflict(cornerRoute, 0, Vector2.zero, 1,
            crossingRoute, 0, new Vector2(1, -1), 1, 3, .2f), "Departure detects conflict after a corner");
        Check(!HumanAvoidance.RoutesConflict(cornerRoute, 0, Vector2.zero, 1,
            crossingRoute, 0, new Vector2(1, -3), 1, 3, .2f), "Different arrival times allow departure");
        var finishedRoute = new List<Vector3> { new Vector3(1, 0, 1) };
        Check(HumanAvoidance.RoutesConflict(cornerRoute, 0, Vector2.zero, 1,
            finishedRoute, 1, new Vector2(1, 1), 1, 3, .2f), "Finished route stays occupied until boarding");
        var a = HumanAvoidance.Pair(Vector2.zero, Vector2.zero, Vector2.zero, 1, 1, .02f, .5f, Vector2.right);
        Check(!float.IsNaN(a.minimum) && a.normal.x == 1, "Coincident agents produce finite constraint");

        // Simulate a symmetric head-on encounter with the same right-side bias and constraints as the motor.
        Vector2 pa = new Vector2(-3, 0), pb = new Vector2(3, 0);
        Vector2 va = new Vector2(2, 0), vb = new Vector2(-2, 0);
        float minimumDistance = 100;
        for (int tick = 0; tick < 220; tick++)
        {
            planes.Clear();
            planes.Add(HumanAvoidance.Pair(pb - pa, va - vb, va, .8f, .65f, .02f, .5f, Vector2.right));
            HumanAvoidance.Solve(new Vector2(2, -.4f), 2, planes, out var nextA);
            planes.Clear();
            planes.Add(HumanAvoidance.Pair(pa - pb, vb - va, vb, .8f, .65f, .02f, .5f, Vector2.left));
            HumanAvoidance.Solve(new Vector2(-2, .4f), 2, planes, out var nextB);
            pa += nextA * .02f; pb += nextB * .02f;
            va = nextA; vb = nextB;
            minimumDistance = Math.Min(minimumDistance, (pb - pa).magnitude);
        }
        Check(minimumDistance >= .799f && pa.x > pb.x, "Head-on agents pass without disc overlap");

        var random = new System.Random(42);
        for (int trial = 0; trial < 1000; trial++)
        {
            planes.Clear();
            Vector2 feasible = new Vector2(.2f, -.3f);
            for (int j = 0; j < 8; j++)
            {
                double angle = random.NextDouble() * Math.PI * 2;
                Vector2 n = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                planes.Add(new HumanAvoidance.Plane(n, Vector2.Dot(n, feasible) - (float)random.NextDouble()));
            }
            if (!HumanAvoidance.Solve(new Vector2(2, -2), 2, planes, out v)) throw new Exception("Feasible solve failed");
            foreach (var plane in planes)
                if (Vector2.Dot(plane.normal, v) < plane.minimum - .0001f) throw new Exception("Constraint violated");
        }
        Check(true, "1000 feasible randomized half-plane solves");
        Console.WriteLine(checks + " checks passed");
    }
}
