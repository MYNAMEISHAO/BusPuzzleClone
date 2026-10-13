using Unity.Collections;
using UnityEngine;
using System.Collections.Generic;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class HumanAvoidanceSensor : MonoBehaviour
    {
        [Header("Neighbour Refresh")]
        [SerializeField, Min(.02f)] private float neighbourRefreshCooldown = .1f;
        internal readonly List<int> CachedNeighbourIds = new List<int>(32);
        private float nextNeighbourRefresh;

        internal bool ShouldRefreshNeighbours => GameSpeed.Time >= nextNeighbourRefresh;
        [Min(.01f)] public float probeRadius = .18f;
        [Min(0f)] public float collisionSkin = .03f;
        public LayerMask humanMask;

        // HumanCrowdValidation còn tham chiếu các thành phần này.
        [Min(0f)] public float probeHeight = .5f;
        public LayerMask obstacleMask;
        public float ScaledProbeHeight { get; private set; }

        public float ScaledProbeRadius { get; private set; }
        public float ScaledCollisionSkin { get; private set; }
        internal float AgentRadius { get; private set; }
        internal float NeighbourDistance { get; private set; }

        private HumanMovementContext context;
        private bool tracking;

        internal void Initialize(HumanMovementContext value) => context = value;

        public void RefreshMask()
        {
            Transform root = context.Transform;
            float scale = Mathf.Max(.0001f, Mathf.Max(root.TransformVector(Vector3.right).magnitude, root.TransformVector(Vector3.forward).magnitude));
            ScaledProbeRadius = probeRadius * scale;
            ScaledProbeHeight = probeHeight * root.TransformVector(Vector3.up).magnitude;
            ScaledCollisionSkin = collisionSkin * scale;
            AgentRadius = Mathf.Max(ScaledProbeRadius, context.Steering.agentRadius * scale);
            NeighbourDistance = Mathf.Max(AgentRadius * 2f, context.Steering.neighbourDistance * scale);
        }

        internal FixedList4096Bytes<HumanOrcaMath.Line> CollectWallConstraints(float dt)
        {
            var grid = context.Human.Owner?.NavigationGrid;
            if (grid == null) return default;
            float horizon = Mathf.Max(.0001f, Mathf.Max(dt, Mathf.Min(.25f, context.Steering.timeHorizon)));
            float reach = Mathf.Max(.1f, context.Motor.maxSpeed) * horizon;
            return grid.WallQuery.Collect(context.Human, context.Motor.Position, context.Transform.forward, ScaledProbeRadius, ScaledCollisionSkin, reach, horizon, out _);
        }

        internal void SetTrackingMovement(bool value)
        {
            tracking = value;
            ClearNeighbourCache();
            if (tracking && isActiveAndEnabled) HumanNeighbourGrid.Register(this);
            else HumanNeighbourGrid.Unregister(this);
        }

        private void OnEnable()
        {
            if (tracking) HumanNeighbourGrid.Register(this);
        }

        private void OnDisable()
        {
            ClearNeighbourCache();
            HumanNeighbourGrid.Unregister(this);
        }

        internal bool TryGetNeighbour(out HumanNeighbourGrid.Neighbour entry)
        {
            entry = default;
            var human = context?.Human;
            if (!tracking || human == null || !human.isActiveAndEnabled || human.IsBoarding || human.HasBoarded || human.CurrentState != human.RunState) return false;
            entry = new HumanNeighbourGrid.Neighbour { Human = human, Position = context.Transform.position, Velocity = context.Motor.Velocity, Radius = AgentRadius, Layers = 1 << human.gameObject.layer, Id = context.HumanId };
            return true;
        }

        public float GetAllowedDistance(Vector3 direction, float wantedDistance)
        {
            if (wantedDistance <= 0f) return 0f;
            var grid = context.Human.Owner?.NavigationGrid;
            if (grid == null) return 0f;
            direction.y = 0f;
            if (direction.sqrMagnitude < .000001f) return 0f;
            direction.Normalize();
            Vector3 position = context.Motor.Position;
            grid.Include(position);
            grid.Include(position + direction * wantedDistance);
            return grid.GetAllowedDistance(position, direction, wantedDistance, context.Human);
        }
        internal void FinishNeighbourRefresh()
        {
            nextNeighbourRefresh = GameSpeed.Time + Mathf.Max(.02f, neighbourRefreshCooldown);
        }

        internal void ClearNeighbourCache()
        {
            CachedNeighbourIds.Clear();
            nextNeighbourRefresh = float.NegativeInfinity;
        }
    }
}