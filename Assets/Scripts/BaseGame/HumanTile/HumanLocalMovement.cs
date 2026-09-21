using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BusPuzzle3D
{
    /// <summary>NavMesh movement + avoidance. No external RVO simulator is used.</summary>
    [DisallowMultipleComponent]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 5f;
        [SerializeField, Min(0f)] private float turnSpeed = 15f;
        [SerializeField] private CapsuleCollider body;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private NavMeshObstacle idleObstacle;
        [SerializeField, Min(0.001f)] private float arrivalDistance = 0.04f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.25f;

        private readonly List<Vector3> route = new();
        private NavMeshPath path;
        private TileHuman human;
        private LevelNavMesh navigation;
        private Car target;
        private int waypoint;
        private int enableAgentFrame;
        private float nextRepath;
        private Vector3 destination;
        private bool hasDestination;
        private bool initialized;
        private bool suspended;
        private bool warned;
        private float groundY;

        public float WorldRadius => body == null ? 0.35f :
            Mathf.Max(0.01f, Mathf.Max(body.bounds.extents.x, body.bounds.extents.z));
        public float WorldHeight => body == null ? 1.8f : Mathf.Max(0.1f, body.bounds.size.y);

        public void Initialize(TileHuman owner, float cellDistance)
        {
            human = owner;
            if (path == null) path = new NavMeshPath();
            if (body == null)
            {
                var bodies = ComponentCache.Collect<CapsuleCollider>(transform);
                if (bodies.Length == 1) body = bodies[0];
            }
            if (body == null || !body.transform.IsChildOf(transform))
                throw new System.InvalidOperationException("Assign Human CapsuleCollider to Body.");

            // Add components while the root is temporarily inactive, avoiding an
            // agent trying to attach before the runtime NavMesh exists.
            bool active = gameObject.activeSelf;
            if (agent == null || idleObstacle == null)
            {
                if (active) gameObject.SetActive(false);
                if (agent == null) agent = GetComponent<NavMeshAgent>();
                if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
                agent.enabled = false;
                if (idleObstacle == null) idleObstacle = GetComponent<NavMeshObstacle>();
                if (idleObstacle == null) idleObstacle = gameObject.AddComponent<NavMeshObstacle>();
                idleObstacle.enabled = false;
                if (active) gameObject.SetActive(true);
            }

            initialized = true;
            suspended = false;
            warned = false;
            groundY = transform.position.y;
            navigation = null;
            ConfigureComponents();
            Stop();
        }

        private void ConfigureComponents()
        {
            agent.enabled = false;
            idleObstacle.enabled = false;
            agent.speed = speed;
            agent.acceleration = Mathf.Max(8f, speed * 6f);
            agent.angularSpeed = Mathf.Max(1f, turnSpeed * 60f);
            agent.radius = WorldRadius;
            agent.height = WorldHeight;
            agent.baseOffset = 0f;
            agent.stoppingDistance = Mathf.Max(0.001f, arrivalDistance);
            agent.autoBraking = true;
            agent.autoRepath = true;
            agent.autoTraverseOffMeshLink = false;
            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            // Stable variation reduces symmetrical crowd ties.
            agent.avoidancePriority = 30 + (int)((uint)GetInstanceID() % 40u);

            float scale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
            float yScale = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y));
            idleObstacle.shape = NavMeshObstacleShape.Capsule;
            idleObstacle.center = transform.InverseTransformPoint(body.bounds.center);
            idleObstacle.radius = WorldRadius / scale;
            idleObstacle.height = WorldHeight / yScale;
            idleObstacle.carving = true;
            idleObstacle.carveOnlyStationary = false;
            idleObstacle.carvingMoveThreshold = 0.01f;
            idleObstacle.carvingTimeToStationary = 0f;
        }

        public void SetNavigation(LevelNavMesh value)
        {
            navigation = value;
            agent.agentTypeID = value.AgentTypeId;
            warned = false;
        }

        public void Stop()
        {
            route.Clear();
            waypoint = 0;
            target = null;
            hasDestination = false;
            nextRepath = 0f;
            DisableAgent();
            if (idleObstacle != null)
                idleObstacle.enabled = initialized && !suspended && isActiveAndEnabled &&
                    human != null && !human.HasBoarded && !human.IsBoarding;
        }

        public void SuspendForBoarding()
        {
            suspended = true;
            Stop();
            if (idleObstacle != null) idleObstacle.enabled = false;
        }

        public void ResumeAfterBoardingCancelled()
        {
            if (!initialized || !gameObject.activeInHierarchy) return;
            suspended = false;
            groundY = transform.position.y;
            Stop();
        }

        private void DisableAgent()
        {
            if (agent == null || !agent.enabled) return;
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
        }

        public bool TrySetRouteAndTarget(List<Vector3> points, Car carTarget)
        {
            if (!initialized || suspended || navigation == null || !navigation.IsReady ||
                points == null || points.Count == 0 || carTarget == null || !carTarget.IsParked)
                return false;
            Stop();
            target = carTarget;
            foreach (var point in points) route.Add(new Vector3(point.x, groundY, point.z));
            idleObstacle.enabled = false;
            // Carving is asynchronous: do not enable the agent in its own old hole.
            enableAgentFrame = Time.frameCount + 2;
            return true;
        }

        private bool BindAgent()
        {
            if (agent.enabled && agent.isOnNavMesh) return true;
            if (Time.frameCount < enableAgentFrame || Time.time < nextRepath) return false;
            nextRepath = Time.time + repathInterval;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.AgentTypeId, areaMask = NavMesh.AllAreas };
            float tolerance = Mathf.Max(0.1f, WorldRadius * 0.35f);
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, tolerance, filter))
            {
                if (!warned)
                {
                    Debug.LogWarning("Human cannot attach to NavMesh. Check overlapping idle obstacles / collider size.", this);
                    warned = true;
                }
                return false;
            }
            transform.position = hit.position;
            agent.enabled = true;
            if (!agent.isOnNavMesh) { agent.enabled = false; return false; }
            agent.isStopped = false;
            nextRepath = 0f;
            hasDestination = false;
            warned = false;
            return true;
        }

        private void Update()
        {
            if (!initialized || target == null || suspended || human == null ||
                human.IsBoarding || human.HasBoarded || navigation == null || !navigation.IsReady) return;
            if (!human.enabled || human.CurrentState != human.RunState ||
                !GameManager.Instance.IsState(GameState.Play))
            {
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                return;
            }
            if (!target.IsParked || !BindAgent()) return;
            agent.isStopped = false;
            agent.speed = speed;
            agent.autoBraking = waypoint >= route.Count;

            float tolerance = Mathf.Max(arrivalDistance, 0.03f);
            if (hasDestination && !agent.pathPending &&
                agent.pathStatus == NavMeshPathStatus.PathComplete &&
                agent.remainingDistance <= tolerance)
            {
                if (waypoint < route.Count) { waypoint++; hasDestination = false; }
            }

            Vector3 requested = waypoint < route.Count ? route[waypoint] : target.ApproachPosition;
            requested.y = groundY;
            bool moved = (requested - destination).sqrMagnitude > tolerance * tolerance;
            if ((hasDestination && !moved && agent.hasPath &&
                 agent.pathStatus == NavMeshPathStatus.PathComplete) || Time.time < nextRepath) return;

            nextRepath = Time.time + repathInterval;
            var filter = new NavMeshQueryFilter { agentTypeID = navigation.AgentTypeId, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(requested, out NavMeshHit hit, Mathf.Max(0.1f, WorldRadius * 0.35f), filter))
                return;
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                // Never declare an unreachable/partial route as arrival.
                if (!warned) { Debug.LogWarning("Human path is blocked; waiting for a complete NavMesh path.", this); warned = true; }
                return;
            }
            if (agent.SetPath(path))
            {
                destination = requested;
                hasDestination = true;
                warned = false;
            }
        }

        public bool MoveTowards(float dt)
        {
            return dt > 0f && initialized && target != null && !suspended &&
                waypoint >= route.Count && hasDestination && agent.enabled && agent.isOnNavMesh &&
                !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                agent.remainingDistance <= Mathf.Max(arrivalDistance, 0.03f);
        }

        public bool IsSurroundClear(Vector3 nextWaypoint) =>
            initialized && !suspended && navigation != null && navigation.IsReady;
        public bool IsFrontClear(Vector3 nextWaypoint) => IsSurroundClear(nextWaypoint);

        private void OnDisable()
        {
            DisableAgent();
            if (idleObstacle != null) idleObstacle.enabled = false;
            route.Clear();
            target = null;
            hasDestination = false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (body == null) return;
            Gizmos.color = agent != null && agent.enabled ? Color.green : Color.yellow;
            Gizmos.DrawWireSphere(body.bounds.center, WorldRadius);
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || !agent.hasPath) return;
            var corners = agent.path.corners;
            Gizmos.color = Color.cyan;
            for (int i = 1; i < corners.Length; i++) Gizmos.DrawLine(corners[i - 1], corners[i]);
        }
#endif
    }
}


