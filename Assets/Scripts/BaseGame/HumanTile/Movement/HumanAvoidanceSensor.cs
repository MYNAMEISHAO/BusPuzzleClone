using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanAvoidanceSensor
    {
        private readonly HumanMovementContext context;
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private int humanMask;

        public HumanAvoidanceSensor(HumanMovementContext context)
        {
            this.context = context;
        }

        public void RefreshMask()
        {
            humanMask = context.Config.humanMask.value;
            if (humanMask != 0) return;
            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);
            if (layer >= 0) humanMask = 1 << layer;
        }

        public Vector3 GetSeparation(out int neighborCount)
        {
            neighborCount = 0;
            Vector3 origin = context.Transform.position;
            Vector3 result = Vector3.zero;
            int count = Physics.OverlapSphereNonAlloc(origin, context.Config.separationRadius, overlapBuffer, humanMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                TileHuman other = overlapBuffer[i].GetComponentInParent<TileHuman>();
                if (!CanAvoid(other)) continue;
                Vector3 away = origin - other.transform.position;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance <= .001f || distance >= context.Config.separationRadius) continue;
                result += away.normalized * (1f - distance / context.Config.separationRadius);
                neighborCount++;
            }
            return Vector3.ClampMagnitude(result, 1f);
        }

        public float GetCrowdScore(Vector3 direction)
        {
            Vector3 center = context.Transform.position + direction * context.Config.crowdProbeDistance;
            int count = Physics.OverlapSphereNonAlloc(center, context.Config.crowdProbeRadius, overlapBuffer, humanMask, QueryTriggerInteraction.Ignore);
            int humans = 0;
            for (int i = 0; i < count; i++)
            {
                if (CanAvoid(overlapBuffer[i].GetComponentInParent<TileHuman>())) humans++;
            }
            return 1f / (1f + humans);
        }

        public float GetClearance(Vector3 direction)
        {
            float distance = Mathf.Max(.01f, context.Config.lookAhead);
            return Mathf.Clamp01(GetMovementAllowedDistance(direction, distance) / distance);
        }

        public float GetAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f) return 0f;
            Vector3 position = context.Transform.position;
            Vector3 origin = position + Vector3.up * context.Config.probeHeight;
            float skin = context.Config.collisionSkin;
            int count = Physics.SphereCastNonAlloc(origin, context.Config.probeRadius, direction, hitBuffer, wantedDistance + skin, context.Config.obstacleMask, QueryTriggerInteraction.Ignore);
            if (count >= hitBuffer.Length) return 0f;
            float allowed = wantedDistance;
            for (int i = 0; i < count; i++)
            {
                if (ShouldIgnoreObstacle(hitBuffer[i].collider)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hitBuffer[i].distance - skin));
            }
            HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
            if (!context.PathGuide.IsLocalMode && grid != null) allowed = Mathf.Min(allowed, grid.GetAllowedDistance(position, direction, wantedDistance, context.Human));
            return allowed;
        }

        // Movement probes include running humans. Path-guide probes deliberately do not,
        // so a moving neighbour does not invalidate the static route to the car.
        public float GetMovementAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f || direction.sqrMagnitude <= .000001f) return 0f;
            Vector3 position = context.Transform.position;
            Vector3 origin = position + Vector3.up * context.Config.probeHeight;
            float skin = Mathf.Max(0f, context.Config.collisionSkin);
            int mask = context.Config.obstacleMask.value | humanMask;
            int count = Physics.SphereCastNonAlloc(origin, context.Config.probeRadius,
                direction, hitBuffer, wantedDistance + skin, mask, QueryTriggerInteraction.Ignore);
            if (count >= hitBuffer.Length) return 0f;
            float allowed = wantedDistance;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hitBuffer[i].collider;
                if (collider == null || collider.transform == context.Transform
                    || collider.transform.IsChildOf(context.Transform)) continue;
                TileHuman other = collider.GetComponentInParent<TileHuman>();
                if (other != null)
                {
                    if (other == context.Human || !other.isActiveAndEnabled || other.HasBoarded || other.IsBoarding) continue;
                }
                else if (ShouldIgnoreObstacle(collider)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hitBuffer[i].distance - skin));
            }
            HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
            if (!context.PathGuide.IsLocalMode && grid != null) allowed = Mathf.Min(allowed,
                grid.GetAllowedDistance(position, direction, wantedDistance, context.Human));
            return allowed;
        }

        private bool CanAvoid(TileHuman other)
        {
            return other != null && other != context.Human && other.isActiveAndEnabled && !other.HasBoarded && !other.IsBoarding && other.CurrentState == other.RunState;
        }

        private bool ShouldIgnoreObstacle(Collider collider)
        {
            if (collider == null || collider.transform == context.Transform || collider.transform.IsChildOf(context.Transform)) return true;
            TileHuman other = collider.GetComponentInParent<TileHuman>();
            if (other != null) return other == context.Human || other.HasBoarded || other.IsBoarding || other.CurrentState == other.RunState;
            Car car = collider.GetComponentInParent<Car>();
            return car != null && car == context.Target;
        }
    }
}
