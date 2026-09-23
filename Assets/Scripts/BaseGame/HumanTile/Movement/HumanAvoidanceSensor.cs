using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanAvoidanceSensor
    {
        private readonly HumanMovementContext context;
        private readonly Collider[] overlapBuffer = new Collider[32];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[32];

        private int humanMask;

        public HumanAvoidanceSensor(HumanMovementContext context)
        {
            this.context = context;
            RefreshMask();
        }

        public void RefreshMask()
        {
            humanMask = context.Config.humanMask.value;

            if (humanMask != 0) return;

            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);

            if (layer >= 0)
            {
                humanMask = 1 << layer;
            }
        }

        public Vector3 GetSeparation(out int neighborCount)
        {
            neighborCount = 0;

            Vector3 origin = context.Transform.position;
            Vector3 result = Vector3.zero;

            int count = Physics.OverlapSphereNonAlloc(
                origin,
                context.Config.separationRadius,
                overlapBuffer,
                humanMask,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < count; i++)
            {
                TileHuman other = GetHuman(overlapBuffer[i]);

                if (!CanAvoid(other)) continue;

                Vector3 away = origin - other.transform.position;

                away.y = 0f;

                float distance = away.magnitude;

                if (distance <= .001f) continue;
                if (distance >= context.Config.separationRadius) continue;

                float strength = 1f - distance / context.Config.separationRadius;

                result += away.normalized * strength;

                neighborCount++;
            }

            if (result.sqrMagnitude > 1f)
            {
                result.Normalize();
            }

            return result;
        }

        public float GetCrowdScore(Vector3 direction)
        {
            Vector3 center = context.Transform.position + direction * context.Config.crowdProbeDistance;

            int count = Physics.OverlapSphereNonAlloc(
                center,
                context.Config.crowdProbeRadius,
                overlapBuffer,
                humanMask,
                QueryTriggerInteraction.Ignore
            );

            int humans = 0;

            for (int i = 0; i < count; i++)
            {
                TileHuman other = GetHuman(overlapBuffer[i]);

                if (CanAvoid(other))
                {
                    humans++;
                }
            }

            return 1f / (1f + humans);
        }

        public float GetClearance(Vector3 direction)
        {
            Vector3 origin = context.Transform.position + Vector3.up * context.Config.probeHeight;

            int count = Physics.SphereCastNonAlloc(
                origin,
                context.Config.probeRadius,
                direction,
                hitBuffer,
                context.Config.lookAhead,
                context.Config.obstacleMask,
                QueryTriggerInteraction.Ignore
            );

            float closest = context.Config.lookAhead;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];

                if (ShouldIgnoreObstacle(hit.collider)) continue;
                if (hit.distance >= closest) continue;

                closest = hit.distance;
                found = true;
            }

            if (!found) return 1f;

            return Mathf.Clamp01(closest / Mathf.Max(.01f, context.Config.lookAhead));
        }

        public float GetAllowedDistance(Vector3 direction, float wantedDistance)
        {
            Vector3 origin = context.Transform.position + Vector3.up * context.Config.probeHeight;
            float castDistance = wantedDistance + context.Config.collisionSkin;

            int count = Physics.SphereCastNonAlloc(
                origin,
                context.Config.probeRadius,
                direction,
                hitBuffer,
                castDistance,
                context.Config.obstacleMask,
                QueryTriggerInteraction.Ignore
            );

            float allowed = wantedDistance;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];

                if (ShouldIgnoreObstacle(hit.collider)) continue;

                float distance = Mathf.Max(0f, hit.distance - context.Config.collisionSkin);

                allowed = Mathf.Min(allowed, distance);
            }

            return allowed;
        }

        private TileHuman GetHuman(Collider collider)
        {
            if (collider == null) return null;
            return collider.GetComponentInParent<TileHuman>();
        }

        private bool CanAvoid(TileHuman other)
        {
            if (other == null) return false;
            if (other == context.Human) return false;
            if (!other.gameObject.activeInHierarchy) return false;
            if (other.HasBoarded) return false;
            if (other.IsBoarding) return false;
            if (other.CurrentState != other.RunState) return false;

            return true;
        }

        private bool ShouldIgnoreObstacle(Collider collider)
        {
            if (collider == null) return true;
            if (collider.transform == context.Transform) return true;
            if (collider.transform.IsChildOf(context.Transform)) return true;

            TileHuman other = collider.GetComponentInParent<TileHuman>();

            if (other != null)
            {
                if (other == context.Human) return true;
                if (other.HasBoarded) return true;
                if (other.IsBoarding) return true;
                if (other.CurrentState == other.RunState) return true;

                return false;
            }

            Car car = collider.GetComponentInParent<Car>();

            if (car != null && car == context.Target)
            {
                return true;
            }

            return false;
        }
    }
}