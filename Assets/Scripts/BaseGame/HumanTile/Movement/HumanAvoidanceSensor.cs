using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanAvoidanceSensor
    {
        private readonly HumanMovementContext context;
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private int humanMask;
        private Collider[] bodyColliders;
        private Collider[] recoveryBuffer = new Collider[64];
        private Collider[] recoveryCandidates = new Collider[64];

        public HumanAvoidanceSensor(HumanMovementContext context)
        {
            this.context = context;
        }

        public void RefreshMask()
        {
            bodyColliders = context.Transform.GetComponentsInChildren<Collider>();
            humanMask = context.Config.humanMask.value;
            if (humanMask != 0) return;
            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);
            if (layer >= 0) humanMask = 1 << layer;
        }

        // Returns true while overlapping, even when no safe correction is available.
        // Ordinary steering must not immediately undo the recovery displacement.
        public bool RecoverOverlaps(float deltaTime)
        {
            float budget = Mathf.Min(Mathf.Max(0f, context.Config.overlapMaxStep),
                Mathf.Max(0f, context.Config.overlapRecoverySpeed) * deltaTime);
            if (budget <= 0f || bodyColliders == null) return false;
            Physics.SyncTransforms();
            bool overlapping = false;
            for (int pass = 0; pass < Mathf.Clamp(context.Config.overlapRecoveryIterations, 1, 8); pass++)
            {
                bool moved = false;
                foreach (Collider body in bodyColliders)
                {
                    if (!IsRecoveryBody(body)) continue;
                    Bounds bounds = body.bounds;
                    int count = CollectRecoveryNeighbours(bounds, budget);
                    if (recoveryCandidates.Length < count) System.Array.Resize(ref recoveryCandidates, recoveryBuffer.Length);
                    System.Array.Copy(recoveryBuffer, recoveryCandidates, count);
                    for (int i = 0; i < count; i++)
                    {
                        Collider other = recoveryCandidates[i];
                        if (IgnoreRecoveryCollider(other)) continue;
                        TileHuman human = other.GetComponentInParent<TileHuman>();
                        if (human == null) continue;
                        if (!Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out Vector3 away, out float depth)) continue;
                        if (depth <= .00001f) continue;
                        overlapping = true;
                        away.y = 0f;
                        if (away.sqrMagnitude <= .000001f) continue;
                        away.Normalize();
                        Vector3 delta = body.bounds.center - other.bounds.center;
                        delta.y = 0f;
                        // Give coincident pairs opposite, stable escape directions.
                        if (delta.sqrMagnitude <= .000001f)
                            away = context.Human.GetInstanceID() < human.GetInstanceID() ? Vector3.left : Vector3.right;
                        float step = Mathf.Min(depth + .0001f, budget);
                        HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
                        if (!context.PathGuide.IsLocalMode && grid != null)
                            step = Mathf.Min(step, grid.GetAllowedDistance(context.Transform.position, away, step, context.Human));
                        // Back off when another neighbour or a wall prevents the full correction.
                        bool corrected = false;
                        for (int attempt = 0; attempt < 6 && step > .00001f; attempt++, step *= .5f)
                        {
                            Vector3 offset = away * step;
                            if (!IsSafeRecovery(offset)) continue;
                            context.Transform.position += offset;
                            budget -= step;
                            Physics.SyncTransforms();
                            moved = true;
                            corrected = true;
                            break;
                        }
                        // Refresh the overlap query after a successful correction.
                        if (corrected) break;
                    }
                    if (budget <= .00001f) return overlapping;
                }
                if (!moved) break;
            }
            return overlapping;
        }

        private int CollectRecoveryNeighbours(Bounds bounds, float padding)
        {
            int count;
            // Grow instead of silently missing neighbours in a dense crowd.
            while ((count = Physics.OverlapBoxNonAlloc(bounds.center,
                bounds.extents + Vector3.one * padding, recoveryBuffer, Quaternion.identity,
                context.Config.obstacleMask.value | humanMask, QueryTriggerInteraction.Ignore)) == recoveryBuffer.Length)
                System.Array.Resize(ref recoveryBuffer, recoveryBuffer.Length * 2);
            return count;
        }

        private bool IsSafeRecovery(Vector3 offset)
        {
            foreach (Collider body in bodyColliders)
            {
                if (!IsRecoveryBody(body)) continue;
                Bounds bounds = body.bounds;
                int count = CollectRecoveryNeighbours(bounds, offset.magnitude);
                for (int i = 0; i < count; i++)
                {
                    Collider other = recoveryBuffer[i];
                    if (IgnoreRecoveryCollider(other)) continue;
                    Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float before);
                    bool penetrates = Physics.ComputePenetration(body, body.transform.position + offset, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float after);
                    if (penetrates && after > before + .000001f) return false;
                }
                // Sweep the body's enclosing box so even large user-configured steps cannot cross a thin wall.
                int hits = Physics.BoxCastNonAlloc(bounds.center, bounds.extents, offset.normalized,
                    hitBuffer, Quaternion.identity, offset.magnitude,
                    context.Config.obstacleMask.value | humanMask, QueryTriggerInteraction.Ignore);
                if (hits == hitBuffer.Length) return false;
                for (int i = 0; i < hits; i++)
                {
                    Collider other = hitBuffer[i].collider;
                    if (IgnoreRecoveryCollider(other)) continue;
                    bool alreadyOverlapping = Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out _);
                    if (!alreadyOverlapping) return false;
                }
            }
            return true;
        }

        private bool IsRecoveryBody(Collider body)
        {
            return body != null && body.enabled && body.gameObject.activeInHierarchy && !body.isTrigger
                && (body is BoxCollider || body is SphereCollider || body is CapsuleCollider
                    || body is MeshCollider mesh && mesh.convex);
        }

        private bool IgnoreRecoveryCollider(Collider collider)
        {
            if (collider == null || collider.transform == context.Transform || collider.transform.IsChildOf(context.Transform)) return true;
            TileHuman human = collider.GetComponentInParent<TileHuman>();
            if (human != null) return human == context.Human || !human.isActiveAndEnabled || human.HasBoarded || human.IsBoarding;
            Car car = collider.GetComponentInParent<Car>();
            return car != null && car == context.Target;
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
