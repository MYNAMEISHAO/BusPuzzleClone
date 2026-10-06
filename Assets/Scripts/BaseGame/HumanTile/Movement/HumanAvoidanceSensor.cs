using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanAvoidanceSensor : MonoBehaviour
    {
        [Min(.1f)] public float lookAhead = 1.2f;
        [Min(.01f)] public float probeRadius = .18f;
        [Min(0f)] public float probeHeight = .5f;
        [Min(0f)] public float forwardReactionTime = .15f;
        [Tooltip("Wait in game seconds after overlap is first detected before testing escape steps.")]
        [Min(0f)] public float overlapWaitTime = .2f;
        [Tooltip("World-space distance of the simulated escape step. The human walks this distance normally.")]
        [Min(.01f)] public float overlapEscapeStep = .5f;
        [Tooltip("Neighbour search radius, also used to fade lateral separation near the boarding zone.")]
        [Min(.1f)] public float separationRadius = .7f;
        [Min(.1f)] public float crowdProbeDistance = .8f;
        [Min(.1f)] public float crowdProbeRadius = .45f;
        public LayerMask humanMask;
        [Tooltip("Game seconds between movement safety casts on the same heading. Direction or grid changes require a fresh cast. Zero checks every movement tick.")]
        [Min(0f)] public float coolDownCast = .1f;
        public LayerMask obstacleMask;
        [Min(0f)] public float collisionSkin = .03f;

        private HumanMovementContext context;
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private int cachedHumanMask;
        private int wallMask;
        private Collider[] bodyColliders;
        private Collider[] recoveryBuffer = new Collider[64];
        private float overlapStartedAt = -1f;
        private readonly System.Collections.Generic.List<HumanNeighbourGrid.Neighbour> neighbours =
            new System.Collections.Generic.List<HumanNeighbourGrid.Neighbour>(32);

        private void OnEnable() => HumanNeighbourGrid.Register(this);
        private void OnDisable()
        {
            HumanNeighbourGrid.Unregister(this);
            neighbours.Clear();
        }

        internal bool TryGetNeighbour(out HumanNeighbourGrid.Neighbour entry)
        {
            entry = default;
            TileHuman human = context?.Human;
            if (human == null || !human.isActiveAndEnabled || human.HasBoarded || human.IsBoarding
                || human.CurrentState != human.RunState || bodyColliders == null) return false;
            int layers = 0;
            foreach (Collider body in bodyColliders)
                if (body != null && body.enabled && !body.isTrigger && body.gameObject.activeInHierarchy)
                    layers |= 1 << body.gameObject.layer;
            entry = new HumanNeighbourGrid.Neighbour { Human = human, Position = transform.position, Layers = layers };
            return layers != 0;
        }

        public void BeginAvoidanceScan()
        {
            float radius = Mathf.Max(separationRadius, Mathf.Abs(crowdProbeDistance) + crowdProbeRadius);
            HumanNeighbourGrid.Collect(transform.position, Mathf.Max(.01f, radius), cachedHumanMask, neighbours);
        }

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        public void RefreshMask()
        {
            int wallLayer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_WALL);
            wallMask = wallLayer >= 0 ? 1 << wallLayer : 0;
            bodyColliders = context.Transform.GetComponentsInChildren<Collider>();
            cachedHumanMask = context.Sensor.humanMask.value;
            if (cachedHumanMask != 0) return;
            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);
            if (layer >= 0) cachedHumanMask = 1 << layer;
        }

        public void ResetOverlapWait() => overlapStartedAt = -1f;

        public bool TryFindOverlapStep(Vector3 currentDirection, out Vector3 escapeDirection)
        {
            escapeDirection = Vector3.zero;
            Physics.SyncTransforms();
            bool overlapping = false;
            foreach (Collider body in bodyColliders)
            {
                if (!IsRecoveryBody(body)) continue;
                int count = CollectRecoveryNeighbours(body.bounds, 0f);
                for (int i = 0; i < count; i++)
                {
                    Collider other = recoveryBuffer[i];
                    if (IgnoreRecoveryCollider(other) || other.GetComponentInParent<TileHuman>() == null) continue;
                    if (Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > .00001f)
                    { overlapping = true; break; }
                }
                if (overlapping) break;
            }
            if (!overlapping) { ResetOverlapWait(); return false; }
            if (overlapStartedAt < 0f) overlapStartedAt = GameSpeed.Time;
            if (GameSpeed.Time - overlapStartedAt < Mathf.Max(0f, context.Sensor.overlapWaitTime)) return false;

            currentDirection.y = 0f;
            if (currentDirection.sqrMagnitude < .000001f) currentDirection = context.Transform.forward;
            currentDirection = currentDirection.normalized;
            int countDirections = Mathf.Max(5, context.Steering.sampleCount);
            float step = Mathf.Max(.01f, context.Sensor.overlapEscapeStep);
            // Same angular samples as avoidance, deliberately excluding the current heading.
            for (int i = 1; i < countDirections; i++)
            {
                float angle = ((i + 1) / 2) * context.Steering.maxAngle / (countDirections / 2)
                    * (i % 2 == 1 ? context.SidePreference : -context.SidePreference);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * currentDirection;
                HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
                if (!context.PathGuide.IsLocalMode && grid != null
                    && grid.GetAllowedDistance(context.Transform.position, direction, step, context.Human) < step - .0001f) continue;
                if (!IsSafeRecovery(direction * step)) continue;
                escapeDirection = direction;
                ResetOverlapWait();
                return true;
            }
            return false;
        }

        private int CollectRecoveryNeighbours(Bounds bounds, float padding)
        {
            int count;
            // Grow instead of silently missing neighbours in a dense crowd.
            while ((count = Physics.OverlapBoxNonAlloc(bounds.center,
                bounds.extents + Vector3.one * padding, recoveryBuffer, Quaternion.identity,
                context.Sensor.obstacleMask.value | cachedHumanMask, QueryTriggerInteraction.Ignore)) == recoveryBuffer.Length)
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
                    bool penetrates = Physics.ComputePenetration(body, body.transform.position + offset, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float after);
                    if (penetrates && after > .00001f) return false;
                }
                // Sweep the body's enclosing box so even large user-configured steps cannot cross a thin wall.
                int hits = Physics.BoxCastNonAlloc(bounds.center, bounds.extents, offset.normalized,
                    hitBuffer, Quaternion.identity, offset.magnitude,
                    context.Sensor.obstacleMask.value | cachedHumanMask, QueryTriggerInteraction.Ignore);
                if (hits == hitBuffer.Length) return false;
                for (int i = 0; i < hits; i++)
                {
                    Collider other = hitBuffer[i].collider;
                    if (IgnoreRecoveryCollider(other)) continue;
                    bool alreadyOverlapping = Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out _);
                    if (!alreadyOverlapping || !CanAvoid(other.GetComponentInParent<TileHuman>())) return false;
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

        // Mode selection must not consult grid cells or moving humans.
        public bool HasClearWallPath(Vector3 target)
        {
            if (wallMask == 0) return false;
            Vector3 delta = target - context.Transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= .001f) return true;
            Vector3 origin = context.Transform.position + Vector3.up * context.Sensor.probeHeight;
            int overlaps = Physics.OverlapSphereNonAlloc(origin, context.Sensor.probeRadius,
                overlapBuffer, wallMask, QueryTriggerInteraction.Ignore);
            if (overlaps == overlapBuffer.Length) return false;
            for (int i = 0; i < overlaps; i++)
                if (!ShouldIgnoreObstacle(overlapBuffer[i])) return false;
            int hits = Physics.SphereCastNonAlloc(origin, context.Sensor.probeRadius,
                delta / distance, hitBuffer, distance + Mathf.Max(0f, context.Sensor.collisionSkin),
                wallMask, QueryTriggerInteraction.Ignore);
            if (hits == hitBuffer.Length) return false;
            for (int i = 0; i < hits; i++)
                if (!ShouldIgnoreObstacle(hitBuffer[i].collider)) return false;
            return true;
        }

        public Vector3 GetSideSeparation(Vector3 heading)
        {
            float radius = Mathf.Max(.01f, context.Sensor.separationRadius);
            Vector3 right = Vector3.Cross(Vector3.up, heading).normalized;
            Vector3 origin = context.Transform.position;
            float force = 0f;
            for (int i = 0; i < neighbours.Count; i++)
            {
                TileHuman other = neighbours[i].Human;
                if (!CanAvoid(other)) continue;
                Vector3 away = Vector3.ProjectOnPlane(origin - neighbours[i].Position, Vector3.up);
                float distance = away.magnitude;
                if (distance >= radius) continue;
                float side = Vector3.Dot(away, right);
                if (Mathf.Abs(side) < .001f)
                {
                    // Stable pair ordering also handles coincident positions without random jitter.
                    float canonical = right.x < 0f || (Mathf.Abs(right.x) < .001f && right.z < 0f) ? -1f : 1f;
                    side = (context.Human.GetInstanceID() < other.GetInstanceID() ? -1f : 1f) * canonical;
                }
                force += Mathf.Sign(side) * (1f - distance / radius);
            }
            return right * Mathf.Clamp(force, -1f, 1f);
        }

        public Vector3 GetSeparation()
        {
            Vector3 origin = context.Transform.position;
            Vector3 result = Vector3.zero;
            for (int i = 0; i < neighbours.Count; i++)
            {
                TileHuman other = neighbours[i].Human;
                if (!CanAvoid(other)) continue;
                Vector3 away = origin - neighbours[i].Position;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance <= .001f || distance >= context.Sensor.separationRadius) continue;
                result += away.normalized * (1f - distance / context.Sensor.separationRadius);
            }
            return Vector3.ClampMagnitude(result, 1f);
        }

        public float GetCrowdScore(Vector3 direction)
        {
            Vector3 center = context.Transform.position + direction * context.Sensor.crowdProbeDistance;
            int humans = 0;
            float radiusSquared = crowdProbeRadius * crowdProbeRadius;
            for (int i = 0; i < neighbours.Count; i++)
            {
                if (!CanAvoid(neighbours[i].Human)) continue;
                Vector3 delta = neighbours[i].Position - center;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSquared) humans++;
            }
            return 1f / (1f + humans);
        }

        public float GetClearance(Vector3 direction)
        {
            float distance = Mathf.Max(.01f, context.Sensor.lookAhead);
            return Mathf.Clamp01(GetMovementAllowedDistance(direction, distance) / distance);
        }

        private bool hasMovementCast;
        private Vector3 castOrigin, castDirection;
        private float castClearance, nextMovementCastTime;
        private int castGridVersion;
        private bool castLocalMode;

        public void ResetMovementCast() => hasMovementCast = false;

        public float GetCachedMovementDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f || direction.sqrMagnitude < .000001f) return 0f;
            direction.Normalize();
            Vector3 position = context.Transform.position;
            Vector3 travelled = position - castOrigin;
            float forward = Vector3.Dot(travelled, castDirection);
            Vector3 lateral = travelled - castDirection * forward;
            int version = context.Human.Owner.NavigationGrid?.Version ?? -1;
            bool localMode = context.PathGuide.IsLocalMode;
            // A cached clearance is valid only on the original tested segment.
            bool invalid = !hasMovementCast || Vector3.Dot(direction, castDirection) < .999999f
                || lateral.sqrMagnitude > .00000001f || forward < 0f
                || castGridVersion != version || castLocalMode != localMode;
            if (invalid || GameSpeed.Time >= nextMovementCastTime)
            {
                float interval = Mathf.Max(0f, context.Sensor.coolDownCast);
                float distance = Mathf.Max(wantedDistance, context.Motor.maxSpeed * interval + context.Sensor.collisionSkin);
                castClearance = GetAllowedDistance(direction, distance);
                castOrigin = position;
                castDirection = direction;
                castGridVersion = version;
                castLocalMode = localMode;
                nextMovementCastTime = GameSpeed.Time + interval;
                hasMovementCast = true;
                forward = 0f;
            }
            return Mathf.Min(wantedDistance, Mathf.Max(0f, castClearance - forward));
        }

        public float GetAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f) return 0f;
            Vector3 position = context.Transform.position;
            Vector3 origin = position + Vector3.up * context.Sensor.probeHeight;
            float skin = context.Sensor.collisionSkin;
            int count = Physics.SphereCastNonAlloc(origin, context.Sensor.probeRadius, direction, hitBuffer, wantedDistance + skin, context.Sensor.obstacleMask, QueryTriggerInteraction.Ignore);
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
            Vector3 origin = position + Vector3.up * context.Sensor.probeHeight;
            float skin = Mathf.Max(0f, context.Sensor.collisionSkin);
            int mask = context.Sensor.obstacleMask.value | cachedHumanMask;
            int count = Physics.SphereCastNonAlloc(origin, context.Sensor.probeRadius,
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
