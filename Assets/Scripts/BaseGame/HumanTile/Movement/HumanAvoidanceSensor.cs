using UnityEngine;
namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanAvoidanceSensor : MonoBehaviour
    {
        [Min(.01f)] public float probeRadius = .18f;
        [Min(0f)] public float probeHeight = .5f;
        public LayerMask humanMask;
        public LayerMask obstacleMask;
        [Min(0f)] public float collisionSkin = .03f;
        public float ScaledProbeRadius { get; private set; }
        public float ScaledProbeHeight { get; private set; }
        public float ScaledCollisionSkin { get; private set; }
        internal float AgentRadius { get; private set; }
        internal float NeighbourDistance { get; private set; }
        private HumanMovementContext context;
        private int wallMask;
        private bool tracking;
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private readonly int[] nearbyWallIds = new int[64];
        internal int NearbyWallCount { get; private set; }
        // Static constraints are captured on the main thread, then solved with
        // moving-neighbour constraints in Burst. No Physics calls inside jobs.
        internal Unity.Collections.FixedList4096Bytes<HumanOrcaMath.Line> CollectWallConstraints(float dt)
        {
            Unity.Collections.FixedList4096Bytes<HumanOrcaMath.Line> lines = default;
            NearbyWallCount = 0;

            float horizon = Mathf.Max(dt, Mathf.Min(.25f, context.Steering.timeHorizon));
            float reach = Mathf.Max(.1f, context.Motor.maxSpeed) * horizon;
            Vector3 origin = context.Motor.Position + Vector3.up * ScaledProbeHeight;
            int count = Physics.OverlapSphereNonAlloc(origin, reach + ScaledProbeRadius + ScaledCollisionSkin,
                overlapBuffer, obstacleMask.value | wallMask, QueryTriggerInteraction.Ignore);

            bool mustStop = count == overlapBuffer.Length;
            for (int i = 0; i < count; i++)
            {
                Collider collider = overlapBuffer[i];
                if (ShouldIgnoreObstacle(collider)) continue;
                Vector3 away = origin - collider.ClosestPoint(origin);
                if (Mathf.Abs(away.y) > ScaledProbeRadius) continue;
                TileHuman wallHuman = ComponentCache.HumanOwner(collider);
                if (wallHuman != null || (wallMask & (1 << collider.gameObject.layer)) != 0)
                {
                    int id = wallHuman != null ? wallHuman.GetInstanceID() : collider.gameObject.GetInstanceID();
                    bool duplicate = false;
                    for (int j = 0; j < NearbyWallCount; j++) if (nearbyWallIds[j] == id) { duplicate = true; break; }
                    if (!duplicate) nearbyWallIds[NearbyWallCount++] = id;
                }
                away.y = 0f;
                float distance = away.magnitude;
                if (distance < .00001f) { mustStop = true; continue; }
                var normal = new Unity.Mathematics.float2(away.x / distance, away.z / distance);


                float clearance = Mathf.Max(0, distance - ScaledProbeRadius - ScaledCollisionSkin);
                lines.Add(HumanOrcaMath.WallConstraint(normal, clearance, horizon));
            }

            if (mustStop) AddStopConstraints(ref lines);
            return lines;
        }
        private static void AddStopConstraints(ref Unity.Collections.FixedList4096Bytes<HumanOrcaMath.Line> lines)
        {
            lines.Clear();
            lines.Add(HumanOrcaMath.WallConstraint(new Unity.Mathematics.float2(1, 0), 0, 1));
            lines.Add(HumanOrcaMath.WallConstraint(new Unity.Mathematics.float2(-1, 0), 0, 1));
            lines.Add(HumanOrcaMath.WallConstraint(new Unity.Mathematics.float2(0, 1), 0, 1));
            lines.Add(HumanOrcaMath.WallConstraint(new Unity.Mathematics.float2(0, -1), 0, 1));
        }
        internal void Initialize(HumanMovementContext value) => context = value;
        public void RefreshMask()
        {
            var root = context.Transform;
            float scale = Mathf.Max(.0001f, Mathf.Max(root.TransformVector(Vector3.right).magnitude,
                root.TransformVector(Vector3.forward).magnitude));
            ScaledProbeRadius = probeRadius * scale;
            ScaledProbeHeight = probeHeight * root.TransformVector(Vector3.up).magnitude;
            ScaledCollisionSkin = collisionSkin * scale;
            AgentRadius = Mathf.Max(ScaledProbeRadius, context.Steering.agentRadius * scale);
            NeighbourDistance = Mathf.Max(AgentRadius * 2, context.Steering.neighbourDistance * scale);
            int layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_WALL);
            wallMask = layer < 0 ? 0 : 1 << layer;
        }
        internal void SetTrackingMovement(bool value)
        {
            tracking = value;
            if (tracking && isActiveAndEnabled) HumanNeighbourGrid.Register(this);
            else HumanNeighbourGrid.Unregister(this);
        }
        private void OnEnable() { if (tracking) HumanNeighbourGrid.Register(this); }
        private void OnDisable() => HumanNeighbourGrid.Unregister(this);
        internal bool TryGetNeighbour(out HumanNeighbourGrid.Neighbour entry)
        {
            entry = default;
            var human = context?.Human;
            if (!tracking || human == null || !human.isActiveAndEnabled || human.IsBoarding || human.HasBoarded
                || human.CurrentState != human.RunState) return false;
            entry = new HumanNeighbourGrid.Neighbour { Human = human, Position = context.Transform.position,
                Velocity = context.Motor.Velocity, Radius = AgentRadius, Layers = 1 << human.gameObject.layer,
                Id = context.HumanId
            };
            return true;
        }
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
        public float GetAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f) return 0f;
            Vector3 position = context.Motor.Position;
            Vector3 origin = position + Vector3.up * context.Sensor.ScaledProbeHeight;
            float skin = context.Sensor.ScaledCollisionSkin;
            int mask = context.Sensor.obstacleMask.value | wallMask;
            int count = Physics.SphereCastNonAlloc(origin, context.Sensor.ScaledProbeRadius, direction, hitBuffer, wantedDistance + skin, mask, QueryTriggerInteraction.Ignore);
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
