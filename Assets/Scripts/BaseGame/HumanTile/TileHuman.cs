using UnityEngine;
using UnityEngine.AI;

namespace BusPuzzle3D
{
    public class TileHuman : MonoBehaviour
    {
        public int x { get; private set; }
        public int y { get; private set; }
        public int color { get; private set; }
        public int ColorIndex => color;
        // Clear means the cell is logically vacated, including a person already dispatched and running.
        public bool isClear { get; private set; }
        public bool IsReserved => TargetCar != null;
        public bool HasBoarded { get; private set; }
        public int DispatchFrame { get; private set; } = -1;
        public NavMeshAgent Agent { get; private set; }
        public NavMeshObstacle Obstacle { get; private set; }
        public Car TargetCar { get; private set; }
        public IHumanState CurrentState { get; private set; }
        public IdleState IdleState { get; } = new IdleState();
        public RunState RunState { get; } = new RunState();
        private TileHumanContainer owner;
        private int navigationReadyFrame;
        private float nextPathAttempt;
        private bool destinationSet;
        public void OnInit(int x, int y, int color, TileHumanContainer owner)
        {
            this.x = x;
            this.y = y;
            this.color = color;
            this.owner = owner;
            isClear = color < 0;
            if (isClear) { gameObject.SetActive(false); return; }
            if (GetComponentsInChildren<Renderer>(true).Length == 0) {
            CubeVisual.Cube("Body", transform, new Vector3(0, .35f, 0), new Vector3(.48f, .65f, .42f), color);
            CubeVisual.Cube("Head", transform, new Vector3(0, .85f, 0), Vector3.one * .35f, color);
            }
            foreach(var renderer in GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial=GlobalColorConfig.Instance.Get(color).humanMaterial;
            Agent = GetComponent<NavMeshAgent>() ?? gameObject.AddComponent<NavMeshAgent>();
            Agent.enabled = false;
            Agent.radius = .26f;
            Agent.height = 1.2f;
            Agent.speed = 5;
            Agent.acceleration = 24;
            Agent.angularSpeed = 720;
            Agent.stoppingDistance = .16f;
            Agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            Agent.avoidancePriority = 30 + (x * 17 + y * 7) % 40;
            Agent.autoRepath = true;
            Obstacle = GetComponent<NavMeshObstacle>() ?? gameObject.AddComponent<NavMeshObstacle>();
            Obstacle.enabled = false;
            Obstacle.shape = NavMeshObstacleShape.Box;
            Obstacle.center = new Vector3(0, .5f, 0);
            Obstacle.size = new Vector3(.5f, 1.1f, .5f);
            Obstacle.carving = true;
            Obstacle.carveOnlyStationary = false;
            ChangeState(IdleState);
        }
        // Idle agents are disabled intentionally: grid eligibility, not agent attachment, gates dispatch.
        public bool CanDispatch => !isClear && !HasBoarded && CurrentState == IdleState && Agent != null;
        public bool BeginRun(Car car)
        {
            if (!CanDispatch || !car.TryReserveSeat(this)) return false;

            TargetCar = car;
            isClear = true;
            DispatchFrame = Time.frameCount;
            ChangeState(RunState);
            return true;
        }
        public void EnableIdleObstacle()
        {
            StopNavigation();
            Obstacle.enabled = !HasBoarded;
        }
        public void PrepareNavigation()
        {
            Obstacle.enabled = false;
            StopNavigation();
            // Carving removal is asynchronous. Every member of the batch enters Run now,
            // then waits for its original position to become walkable before enabling its agent.
            navigationReadyFrame = Time.frameCount + 2;
            nextPathAttempt = 0;
        }
        public bool UpdateNavigation()
        {
            if (TargetCar == null || Time.frameCount < navigationReadyFrame) return false;
            if (!Agent.enabled)
            {
                if (Time.time < nextPathAttempt) return false;
                nextPathAttempt = Time.time + .1f;
                var filter = new NavMeshQueryFilter { agentTypeID = Agent.agentTypeID, areaMask = Agent.areaMask };
                // Keep the sample local; never snap a person across an adjacent occupied cell.
                if (!NavMesh.SamplePosition(transform.position, out var hit, .18f, filter)) return false;
                Agent.enabled = true;
                if (!Agent.Warp(hit.position) || !Agent.isOnNavMesh)
                {
                    Agent.enabled = false;
                    return false;
                }
                Agent.isStopped = false;
                destinationSet = Agent.SetDestination(TargetCar.transform.position);
                nextPathAttempt = Time.time + .25f;
            }
            if (!Agent.isOnNavMesh)
            {
                Agent.enabled = false;
                destinationSet = false;
                return false;
            }
            if (!Agent.pathPending && (!destinationSet || Agent.pathStatus != NavMeshPathStatus.PathComplete) && Time.time >= nextPathAttempt)
            {
                destinationSet = Agent.SetDestination(TargetCar.transform.position);
                nextPathAttempt = Time.time + .25f;
            }
            return destinationSet;
        }

        public void StopNavigation()
        {
            if (Agent == null) return;
            if (Agent.enabled && Agent.isOnNavMesh)
            {
                Agent.isStopped = true;
                Agent.ResetPath();
            }
            Agent.enabled = false;
            destinationSet = false;
        }

        public void ChangeState(IHumanState state)
        {
            if (CurrentState == state) return;

            CurrentState?.Exit(this);
            CurrentState = state;
            CurrentState?.Enter(this);
        }
        void Update()
        {
            CurrentState?.Tick(this);
        }

        public void Arrive()
        {
            if (HasBoarded || TargetCar == null) return;

            HasBoarded = true;
            var car = TargetCar;

            ChangeState(IdleState);
            owner.OnBoarded();
            car.Board(this);
            gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        public void SetEditorPreview(int gridX, int gridY, int colorIndex)
        {
            x = gridX;
            y = gridY;
            color = colorIndex;
            isClear = false;

            foreach (var agent in GetComponentsInChildren<
                         UnityEngine.AI.NavMeshAgent>(true))
            {
                agent.enabled = false;
            }

            foreach (var obstacle in GetComponentsInChildren<
                         UnityEngine.AI.NavMeshObstacle>(true))
            {
                obstacle.enabled = false;
            }

            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(colorIndex).humanMaterial;
            }
        }
#endif
    }
}

