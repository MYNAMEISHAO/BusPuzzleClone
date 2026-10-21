using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanPathGuide : MonoBehaviour
    {
        internal void ResolveCongestion(List<HumanOrcaMath.Agent> snapshot, List<HumanCongestionRoute.Reservation> reservations, HumanCrowdDensity density, ref int budget, ref Vector3 preferred, out bool allowQueue)
        {
            allowQueue = false;
            if (context.Target == null || context.Human?.Owner?.NavigationGrid == null) return;
            float now = GameSpeed.Time;
            float speed = preferred.magnitude;
            Vector3 position = context.Motor.Position;
            Vector3 target = context.Target.ApproachPosition;
            float radius = Mathf.Max(context.Sensor.AgentRadius, context.Sensor.ScaledProbeRadius) + context.Sensor.ScaledCollisionSkin;
            float horizon = Mathf.Max(.2f, context.Steering.timeHorizon * 2f);
            ResetInvalidCongestion(target);

            if (congestion.Status == HumanCongestionRoute.State.Searching && (HumanMovementMath.FlatDistance(position, searchOrigin) > Grid.WorldCellSize || now - searchStartedAt > Mathf.Max(1f, horizon * 2f)))
            {
                congestion.Reset();
                nextCongestionCheck = 0f;
            }

            if (speed < .05f) return;

            if (congestion.Status != HumanCongestionRoute.State.Searching && congestion.Status != HumanCongestionRoute.State.Detour && now < nextDetourSearchTime)
            {
                allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
                return;
            }

            if (congestion.TryWaypoint(position, out Vector3 waypoint))
            {
                if (now >= nextCongestionCheck)
                {
                    nextCongestionCheck = now + .1f;

                    if (IsOccupied(waypoint, position, speed, radius, now, horizon, snapshot, reservations))
                    {
                        congestion.Reset();
                        return;
                    }
                }

                ApplyWaypoint(position, waypoint, speed, now, reservations, ref preferred);
                return;
            }

            if (congestion.Status != HumanCongestionRoute.State.Searching)
            {
                if (now < nextDensityCheck || now < nextDetourSearchTime)
                {
                    allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
                    return;
                }

                nextDensityCheck = now + DensityCheckInterval;

                if (!IsDenseAhead(density, position, target, out Vector3 crowdedStep))
                {
                    congestion.Reset();
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                    return;
                }

                Grid.Include(target);
                congestion.Begin(Grid, context.Human, context.HumanId, position, target, crowdedStep, radius, speed, horizon, snapshot, reservations, now);
                searchOrigin = position;
                searchStartedAt = now;

                if (congestion.Status == HumanCongestionRoute.State.NoAlternative)
                {
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                    allowQueue = true;
                    return;
                }
            }

            var previousStatus = congestion.Status;
            congestion.Advance(ref budget);

            if (previousStatus == HumanCongestionRoute.State.Searching)
            {
                bool finished = congestion.Status == HumanCongestionRoute.State.Detour || congestion.Status == HumanCongestionRoute.State.NoAlternative;

                if (finished)
                {
                    nextDetourSearchTime = now + Mathf.Max(0f, detourSearchCooldown);
                }
                else if (congestion.Status == HumanCongestionRoute.State.Deferred)
                {
                    nextDensityCheck = now + DensityCheckInterval;
                }
            }
            if (congestion.TryWaypoint(position, out waypoint))
            {
                if (IsOccupied(waypoint, position, speed, radius, now, horizon, snapshot, reservations))
                {
                    congestion.Reset();
                    return;
                }

                ApplyWaypoint(position, waypoint, speed, now, reservations, ref preferred);
            }

            allowQueue = congestion.Status == HumanCongestionRoute.State.NoAlternative;
        }

        private void ResetInvalidCongestion(Vector3 target)
        {
            if (congestion.Status != HumanCongestionRoute.State.Clear && !congestion.Matches(Grid, target)) congestion.Reset();
        }

        private bool IsOccupied(Vector3 point, Vector3 position, float speed, float radius, float now, float horizon, List<HumanOrcaMath.Agent> snapshot, List<HumanCongestionRoute.Reservation> reservations)
        {
            float arrival = HumanMovementMath.FlatDistance(position, point) / speed;
            return HumanCongestionRoute.Occupied(point, arrival, radius, context.HumanId, snapshot, reservations, now, horizon);
        }

        private void ApplyWaypoint(Vector3 position, Vector3 waypoint, float speed, float now, List<HumanCongestionRoute.Reservation> reservations, ref Vector3 preferred)
        {
            float distance = HumanMovementMath.FlatDistance(position, waypoint);
            preferred = HumanMovementMath.FlatDirection(position, waypoint) * Mathf.Min(speed, distance / Mathf.Max(.001f, GameSpeed.FixedDeltaTime));
            Reserve(reservations, waypoint, speed, now);
        }

        internal void PublishReservation(List<HumanCongestionRoute.Reservation> reservations)
        {
            if (context.Target == null || congestion.Status != HumanCongestionRoute.State.Detour || !congestion.Matches(Grid, context.Target.ApproachPosition)) return;
            if (congestion.TryWaypoint(context.Motor.Position, out Vector3 point)) Reserve(reservations, point, Mathf.Max(.1f, context.Motor.ActualSpeed), GameSpeed.Time);
        }

        private void Reserve(List<HumanCongestionRoute.Reservation> reservations, Vector3 point, float speed, float now)
        {
            var value = new HumanCongestionRoute.Reservation { Id = context.HumanId, Position = new float2(point.x, point.z), Radius = context.Sensor.AgentRadius + context.Sensor.ScaledCollisionSkin, Arrival = now + HumanMovementMath.FlatDistance(context.Motor.Position, point) / Mathf.Max(.1f, speed) };

            for (int i = 0; i < reservations.Count; i++)
            {
                if (reservations[i].Id != value.Id) continue;
                reservations[i] = value;
                return;
            }

            reservations.Add(value);
        }

    }
}
