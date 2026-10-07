using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanAvoidanceSensor : MonoBehaviour
    {
        [Tooltip("Distances are authored at unit Human root scale, then scaled to world size on spawn.")]
        [Min(.1f)] public float lookAhead = 1.2f;
        [Min(.01f)] public float probeRadius = .18f;
        [Min(0f)] public float probeHeight = .5f;
        [Min(0f)] public float forwardReactionTime = .15f;
        [Tooltip("Wait in game seconds after overlap is first detected before testing escape steps.")]
        [Min(0f)] public float overlapWaitTime = .2f;
        [Tooltip("Escape step at unit Human scale. Scaled to world size on spawn; the human walks this distance normally.")]
        [Min(.01f)] public float overlapEscapeStep = .5f;
        [Tooltip("Neighbour search radius, also used to fade lateral separation near the boarding zone.")]
        [Min(.1f)] public float separationRadius = .7f;
        [Min(.1f)] public float crowdProbeDistance = .8f;
        [Min(.1f)] public float crowdProbeRadius = .45f;
        [Tooltip("Centre distance at unit Human scale below which running humans push apart. Scaled on spawn. Zero disables contact pushing.")]
        [Min(0f)] public float pushDistance = .6f;
        public LayerMask humanMask;
        [Tooltip("Game seconds between movement safety casts on the same heading. Direction or grid changes require a fresh cast. Zero checks every movement tick.")]
        [Min(0f)] public float coolDownCast = .1f;
        public LayerMask obstacleMask;
        [Min(0f)] public float collisionSkin = .03f;

        // World-space distances cached once per initialization, including pool reuse.
        public float ScaledLookAhead { get; private set; }
        public float ScaledProbeRadius { get; private set; }
        public float ScaledProbeHeight { get; private set; }
        public float ScaledOverlapEscapeStep { get; private set; }
        public float ScaledSeparationRadius { get; private set; }
        public float ScaledCrowdProbeDistance { get; private set; }
        public float ScaledCrowdProbeRadius { get; private set; }
        public float ScaledPushDistance { get; private set; }
        public float ScaledCollisionSkin { get; private set; }

        private HumanMovementContext context;
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private int cachedHumanMask;
        private int wallMask;
        private Collider[] bodyColliders;
        private Collider[] recoveryBuffer = new Collider[64];
        private float overlapStartedAt = -1f;
        private float nextOverlapCheck;
        private int neighbourId;
        private readonly System.Collections.Generic.List<HumanNeighbourGrid.Neighbour> neighbours =
            new System.Collections.Generic.List<HumanNeighbourGrid.Neighbour>(32);

        private bool trackingMovement;
        private void OnEnable()
        {
            if (trackingMovement) HumanNeighbourGrid.Register(this);
        }

        internal void SetTrackingMovement(bool running)
        {
            trackingMovement = running;
            if (running && isActiveAndEnabled) HumanNeighbourGrid.Register(this);
            else
            {
                HumanNeighbourGrid.Unregister(this);
                neighbours.Clear();
            }
        }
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
            entry = new HumanNeighbourGrid.Neighbour { Human = human, Position = transform.position, Layers = layers, Id = neighbourId };
            return layers != 0;
        }

        public void BeginAvoidanceScan()
        {
            float radius = Mathf.Max(ScaledSeparationRadius, Mathf.Abs(ScaledCrowdProbeDistance) + ScaledCrowdProbeRadius);
            if (context.Motor.pushStrength > 0f && context.Motor.maxPushSpeed > 0f)
                radius = Mathf.Max(radius, ScaledPushDistance);
            HumanNeighbourGrid.Collect(transform.position, Mathf.Max(.01f, radius), cachedHumanMask, neighbours);
        }

        internal void Initialize(HumanMovementContext context)
        {
            this.context = context;
        }

        public void RefreshMask()
        {
            neighbourId = context.Human.GetInstanceID();
            // PlaceHuman sets the final root scale before initialization. Include parent
            // scaling too; using only HumanLayoutScale misses changes in map/grid size.
            // Inspector distances describe a human at unit world scale.
            Transform root = context.Transform;
            float horizontalScale = Mathf.Max(.0001f, Mathf.Max(
                root.TransformVector(Vector3.right).magnitude,
                root.TransformVector(Vector3.forward).magnitude));
            float verticalScale = Mathf.Max(.0001f, root.TransformVector(Vector3.up).magnitude);
            ScaledLookAhead = lookAhead * horizontalScale;
            ScaledProbeRadius = probeRadius * horizontalScale;
            ScaledProbeHeight = probeHeight * verticalScale;
            ScaledOverlapEscapeStep = overlapEscapeStep * horizontalScale;
            ScaledSeparationRadius = separationRadius * horizontalScale;
            ScaledCrowdProbeDistance = crowdProbeDistance * horizontalScale;
            ScaledCrowdProbeRadius = crowdProbeRadius * horizontalScale;
            ScaledPushDistance = pushDistance * horizontalScale;
            ScaledCollisionSkin = collisionSkin * horizontalScale;
            int wallLayer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_WALL);
            wallMask = wallLayer >= 0 ? 1 << wallLayer : 0;
            bodyColliders ??= context.Transform.GetComponentsInChildren<Collider>(true);
            cachedHumanMask = context.Sensor.humanMask.value;
            if (cachedHumanMask != 0) return;
            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);
            if (layer >= 0) cachedHumanMask = 1 << layer;
        }

        public void ResetOverlapWait()
        {
            overlapStartedAt = -1f;
            nextOverlapCheck = 0f;
        }

        public bool TryFindOverlapStep(Vector3 currentDirection, out Vector3 escapeDirection)
        {
            escapeDirection = Vector3.zero;
            float now = GameSpeed.Time;
            if (now < nextOverlapCheck) return false;
            nextOverlapCheck = now + Mathf.Max(.01f, context.Movement.avoidanceCooldown);
            // HumanAvoidanceJobs synchronized the shared physics snapshot before
            // the forward batch; no running root is written until motion commit.
            bool overlapping = false;
            Vector3 pendingOffset = context.Motor.Position - context.Transform.position;
            foreach (Collider body in bodyColliders)
            {
                if (!IsRecoveryBody(body)) continue;
                Bounds bounds = body.bounds;
                bounds.center += pendingOffset;
                int count = CollectRecoveryNeighbours(bounds, 0f);
                for (int i = 0; i < count; i++)
                {
                    Collider other = recoveryBuffer[i];
                    if (IgnoreRecoveryCollider(other) || ComponentCache.HumanOwner(other) == null) continue;
                    if (!bounds.Intersects(other.bounds)) continue;
                    if (Physics.ComputePenetration(body, body.transform.position + pendingOffset, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > .00001f)
                    { overlapping = true; break; }
                }
                if (overlapping) break;
            }
            if (!overlapping) { overlapStartedAt = -1f; return false; }
            if (overlapStartedAt < 0f) overlapStartedAt = GameSpeed.Time;
            if (now - overlapStartedAt < Mathf.Max(0f, overlapWaitTime))
            {
                nextOverlapCheck = Mathf.Max(nextOverlapCheck, overlapStartedAt + Mathf.Max(0f, overlapWaitTime));
                return false;
            }

            currentDirection.y = 0f;
            if (currentDirection.sqrMagnitude < .000001f) currentDirection = context.Transform.forward;
            currentDirection = currentDirection.normalized;
            int countDirections = Mathf.Max(5, context.Steering.sampleCount);
            float step = Mathf.Max(.01f, context.Sensor.ScaledOverlapEscapeStep);
            // Same angular samples as avoidance, deliberately excluding the current heading.
            for (int i = 1; i < countDirections; i++)
            {
                float angle = ((i + 1) / 2) * context.Steering.maxAngle / (countDirections / 2)
                    * (i % 2 == 1 ? context.SidePreference : -context.SidePreference);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * currentDirection;
                HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
                if (!context.PathGuide.IsLocalMode && grid != null
                    && grid.GetAllowedDistance(context.Motor.Position, direction, step, context.Human) < step - .0001f) continue;
                if (!IsSafeRecovery(direction * step)) continue;
                escapeDirection = direction;
                ResetOverlapWait();
                return true;
            }
            // Reuse the authored overlap wait for unsuccessful escape retries.
            nextOverlapCheck = now + Mathf.Max(.01f, Mathf.Max(context.Movement.avoidanceCooldown, overlapWaitTime));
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
            Vector3 pendingOffset = context.Motor.Position - context.Transform.position;
            foreach (Collider body in bodyColliders)
            {
                if (!IsRecoveryBody(body)) continue;
                Bounds bounds = body.bounds;
                bounds.center += pendingOffset;
                int count = CollectRecoveryNeighbours(bounds, offset.magnitude);
                for (int i = 0; i < count; i++)
                {
                    Collider other = recoveryBuffer[i];
                    if (IgnoreRecoveryCollider(other)) continue;
                    bool penetrates = Physics.ComputePenetration(body, body.transform.position + pendingOffset + offset, body.transform.rotation,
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
                    bool alreadyOverlapping = Physics.ComputePenetration(body, body.transform.position + pendingOffset, body.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out _);
                    if (!alreadyOverlapping || !CanAvoid(ComponentCache.HumanOwner(other))) return false;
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
            TileHuman human = ComponentCache.HumanOwner(collider);
            if (human != null) return human == context.Human || !human.isActiveAndEnabled || human.HasBoarded || human.IsBoarding;
            Car car = ComponentCache.CarOwner(collider);
            return car != null && car == context.Target;
        }

        // Mode selection must not consult grid cells or moving humans.
        public bool HasClearWallPath(Vector3 target)
        {
            if (wallMask == 0) return false;
            Vector3 delta = target - context.Motor.Position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= .001f) return true;
            Vector3 origin = context.Motor.Position + Vector3.up * context.Sensor.ScaledProbeHeight;
            int overlaps = Physics.OverlapSphereNonAlloc(origin, context.Sensor.ScaledProbeRadius,
                overlapBuffer, wallMask, QueryTriggerInteraction.Ignore);
            if (overlaps == overlapBuffer.Length) return false;
            for (int i = 0; i < overlaps; i++)
                if (!ShouldIgnoreObstacle(overlapBuffer[i])) return false;
            int hits = Physics.SphereCastNonAlloc(origin, context.Sensor.ScaledProbeRadius,
                delta / distance, hitBuffer, distance + Mathf.Max(0f, context.Sensor.ScaledCollisionSkin),
                wallMask, QueryTriggerInteraction.Ignore);
            if (hits == hitBuffer.Length) return false;
            for (int i = 0; i < hits; i++)
                if (!ShouldIgnoreObstacle(hitBuffer[i].collider)) return false;
            return true;
        }

        internal System.Collections.Generic.List<HumanNeighbourGrid.Neighbour> Neighbours => neighbours;
        private Vector3 separationResult;
        private float[] crowdResults = new float[32];

        internal void ApplyCrowdResult(HumanAvoidanceJobs.Result result,
            Unity.Collections.NativeArray<float> crowd, int start, int count)
        {
            separationResult = result.Separation;
            if (crowdResults.Length < count) System.Array.Resize(ref crowdResults, Mathf.NextPowerOfTwo(count));
            for (int i = 0; i < count; i++) crowdResults[i] = crowd[start + i];
        }

        public Vector3 GetSeparation() => separationResult;
        public float GetCrowdScore(int sampleIndex) => crowdResults[sampleIndex];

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
            Vector3 position = context.Motor.Position;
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
                float distance = Mathf.Max(wantedDistance, context.Motor.maxSpeed * interval + context.Sensor.ScaledCollisionSkin);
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

        // Only used for a nonzero push. Never move waiting humans or reuse a
        // forward clearance for a sideways displacement.
        public float GetPushAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= .00001f) return 0f;
            Vector3 origin = context.Motor.Position + Vector3.up * ScaledProbeHeight;
            int count = Physics.OverlapSphereNonAlloc(origin, ScaledProbeRadius, overlapBuffer,
                obstacleMask.value | wallMask, QueryTriggerInteraction.Ignore);
            if (count == overlapBuffer.Length) return 0f;
            for (int i = 0; i < count; i++)
                if (!ShouldIgnoreObstacle(overlapBuffer[i])) return 0f;
            return GetAllowedDistance(direction, wantedDistance, true);
        }

        // Resolve contact pressure before the motor combines it with walking.
        // Both candidates are swept from the same position: never cut a corner
        // by combining two independently valid displacements.
        internal Vector3 ResolvePushStep(Vector3 step, Vector3 preferredDirection)
        {
            float distance = step.magnitude;
            if (distance <= .00001f) return Vector3.zero;
            Vector3 heading = step / distance;
            float allowed = GetPushAllowedDistance(heading, distance);
            Vector3 direct = heading * allowed;
            if (allowed >= distance - .00001f) return direct;

            Vector3 origin = context.Motor.Position + Vector3.up * ScaledProbeHeight;
            int count = Physics.SphereCastNonAlloc(origin, ScaledProbeRadius, heading,
                hitBuffer, distance + ScaledCollisionSkin, obstacleMask.value | wallMask,
                QueryTriggerInteraction.Ignore);
            if (count >= hitBuffer.Length) return direct;
            float nearest = float.PositiveInfinity;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (ShouldIgnoreObstacle(hit.collider) || hit.distance >= nearest) continue;
                Vector3 planarNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
                if (planarNormal.sqrMagnitude < .000001f) continue;
                nearest = hit.distance;
                normal = planarNormal.normalized;
            }
            // Grid-only blockage has no reliable surface normal.
            if (normal.sqrMagnitude < .000001f) return direct;
            Vector3 tangent = Vector3.ProjectOnPlane(step, normal);
            if (tangent.sqrMagnitude < distance * distance * .0001f)
            {
                tangent = Vector3.Cross(Vector3.up, normal);
                float preference = Vector3.Dot(tangent, preferredDirection);
                if (preference < 0f || (Mathf.Abs(preference) < .00001f && context.SidePreference < 0))
                    tangent = -tangent;
                tangent *= distance;
            }
            float slideDistance = Mathf.Min(distance, tangent.magnitude);
            Vector3 slideHeading = tangent.normalized;
            float slideAllowed = GetPushAllowedDistance(slideHeading, slideDistance);
            // A second wall or an existing overlap can reject sliding entirely.
            Vector3 slide = slideHeading * slideAllowed;
            return slide.sqrMagnitude > direct.sqrMagnitude ? slide : direct;
        }

        public float GetAllowedDistance(Vector3 direction, float wantedDistance, bool pushing = false)
        {
            if (wantedDistance <= 0f) return 0f;
            Vector3 position = context.Motor.Position;
            Vector3 origin = position + Vector3.up * context.Sensor.ScaledProbeHeight;
            float skin = context.Sensor.ScaledCollisionSkin;
            int mask = context.Sensor.obstacleMask.value | (pushing ? wallMask : 0);
            int count = Physics.SphereCastNonAlloc(origin, context.Sensor.ScaledProbeRadius, direction, hitBuffer, wantedDistance + skin, mask, QueryTriggerInteraction.Ignore);
            if (count >= hitBuffer.Length) return 0f;
            float allowed = wantedDistance;
            for (int i = 0; i < count; i++)
            {
                if (ShouldIgnoreObstacle(hitBuffer[i].collider)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hitBuffer[i].distance - skin));
            }
            HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
            if ((pushing || !context.PathGuide.IsLocalMode) && grid != null) allowed = Mathf.Min(allowed, grid.GetAllowedDistance(position, direction, wantedDistance, context.Human));
            return allowed;
        }

        // Movement probes include running humans. Path-guide probes deliberately do not,
        // so a moving neighbour does not invalidate the static route to the car.
        public float GetMovementAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f || direction.sqrMagnitude <= .000001f) return 0f;
            Vector3 position = context.Motor.Position;
            Vector3 origin = position + Vector3.up * context.Sensor.ScaledProbeHeight;
            float skin = Mathf.Max(0f, context.Sensor.ScaledCollisionSkin);
            int mask = context.Sensor.obstacleMask.value | cachedHumanMask;
            int count = Physics.SphereCastNonAlloc(origin, context.Sensor.ScaledProbeRadius,
                direction, hitBuffer, wantedDistance + skin, mask, QueryTriggerInteraction.Ignore);
            if (count >= hitBuffer.Length) return 0f;
            float allowed = wantedDistance;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hitBuffer[i].collider;
                if (collider == null || collider.transform == context.Transform
                    || collider.transform.IsChildOf(context.Transform)) continue;
                TileHuman other = ComponentCache.HumanOwner(collider);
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

        internal SpherecastCommand CreateForwardCommand(Vector3 direction, float distance, bool includeHumans = true)
        {
            var query = new QueryParameters(obstacleMask.value | (includeHumans ? cachedHumanMask : 0), false,
                QueryTriggerInteraction.Ignore, Physics.queriesHitBackfaces);
            return new SpherecastCommand(context.Motor.Position + Vector3.up * ScaledProbeHeight,
                ScaledProbeRadius, direction.normalized, query, distance + Mathf.Max(0f, ScaledCollisionSkin));
        }

        internal float ResolveForwardCommand(RaycastHit hit, Vector3 direction, float distance, bool includeHumans = true, bool checkGrid = true)
        {
            float allowed = distance;
            Collider collider = hit.collider;
            if (collider != null)
            {
                TileHuman other = ComponentCache.HumanOwner(collider);
                bool ignored = !includeHumans ? ShouldIgnoreObstacle(collider) : collider.transform == context.Transform || collider.transform.IsChildOf(context.Transform)
                    || (other != null ? other == context.Human || !other.isActiveAndEnabled || other.HasBoarded || other.IsBoarding
                        : ShouldIgnoreObstacle(collider));
                // A single-hit batch cannot see past an ignored collider. Preserve
                // the existing multi-hit filtering in this exceptional case.
                if (ignored) return includeHumans ? GetMovementAllowedDistance(direction, distance) : GetAllowedDistance(direction, distance);
                allowed = Mathf.Max(0f, hit.distance - Mathf.Max(0f, ScaledCollisionSkin));
            }
            HumanNavigationGrid grid = context.Human.Owner.NavigationGrid;
            if (checkGrid && !context.PathGuide.IsLocalMode && grid != null)
                allowed = Mathf.Min(allowed, grid.GetAllowedDistance(context.Motor.Position, direction, distance, context.Human));
            return Mathf.Min(distance, allowed);
        }

        internal float GetGridClearance(Vector3 direction, float distance)
        {
            var grid = context.Human.Owner.NavigationGrid;
            return !context.PathGuide.IsLocalMode && grid != null
                ? grid.GetAllowedDistance(context.Motor.Position, direction, distance, context.Human) : distance;
        }

        private bool CanAvoid(TileHuman other)
        {
            return other != null && other != context.Human && other.isActiveAndEnabled && !other.HasBoarded && !other.IsBoarding && other.CurrentState == other.RunState;
        }

        private bool ShouldIgnoreObstacle(Collider collider)
        {
            if (collider == null || collider.transform == context.Transform || collider.transform.IsChildOf(context.Transform)) return true;
            TileHuman other = ComponentCache.HumanOwner(collider);
            if (other != null) return other == context.Human || other.HasBoarded || other.IsBoarding || other.CurrentState == other.RunState;
            Car car = ComponentCache.CarOwner(collider);
            return car != null && car == context.Target;
        }
    }
}
