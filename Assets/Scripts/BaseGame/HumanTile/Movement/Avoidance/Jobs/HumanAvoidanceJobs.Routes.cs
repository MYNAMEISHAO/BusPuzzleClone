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
        private void PrepareRoutes()
        {
#if ENABLE_PROFILER
            using var marker = RouteMarker.Auto();
#endif

            if (routeBudgetFrame != Time.frameCount)
            {
                routeBudgetFrame = Time.frameCount;
                routeBudget = 256;
            }

            trafficSnapshot.Clear();
            routeReservations.Clear();
            crowdDensity.Clear();

            for (int i = 0; i < pending.Count; i++)
            {
                var agent = requests[i].Agent;
                trafficSnapshot.Add(agent);
                crowdDensity.Add(pending[i].Context.Human.Owner.NavigationGrid, agent);
            }
            for (int i = 0; i < pending.Count; i++) pending[i].Context.PathGuide.PublishReservation(routeReservations);
            int first = routeCursor % pending.Count;

            for (int n = 0; n < pending.Count; n++)
            {
                int i = (first + n) % pending.Count;
                var request = requests[i];
                if (request.LaneMotion) continue;
                Vector3 preferred = new Vector3(request.Preferred.x, 0f, request.Preferred.y);
                pending[i].Context.PathGuide.ResolveCongestion(trafficSnapshot, routeReservations, crowdDensity, ref routeBudget, ref preferred, out request.AllowQueue);
                request.Preferred = Flat(preferred);
                requests[i] = request;
            }

            routeCursor = (first + 16) % pending.Count;
        }

    }
}
