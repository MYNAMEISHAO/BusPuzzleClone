using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace BusPuzzle3D
{
    [RequireComponent(typeof(NavMeshAgent), typeof(NavMeshObstacle))]
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [Header("Thông số NavMesh")]
        [SerializeField] private float runSpeed = 5f;
        [SerializeField] private float acceleration = 20f;
        [SerializeField] private float angularSpeed = 720f;

        private NavMeshAgent agent;
        private NavMeshObstacle obstacle;
        private TileHuman human;
        private bool isRunning;

        public float WorldRadius => agent != null ? agent.radius : 0.35f;
        public float WorldHeight => agent != null ? agent.height : 1f;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            obstacle = GetComponent<NavMeshObstacle>();

            // Setup tĩnh cơ bản
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;

            agent.speed = runSpeed;
            agent.acceleration = acceleration;
            agent.angularSpeed = angularSpeed;
            agent.autoTraverseOffMeshLink = false;
        }

        public void Initialize(TileHuman owner)
        {
            human = owner;
            isRunning = false;
            StopAllCoroutines();

            // Đảm bảo tắt sạch 100% khi vừa kéo từ Pool ra
            if (agent.enabled) agent.enabled = false;
            if (obstacle.enabled) obstacle.enabled = false;
        }

        public void SetAsStationaryObstacle()
        {
            agent.enabled = false;
            obstacle.enabled = true; // Bắt đầu Carve lên NavMesh
        }

        public void StartNavMeshRun(Vector3 destination)
        {
            StartCoroutine(RunRoutine(destination));
        }

        private IEnumerator RunRoutine(Vector3 destination)
        {
            // 1. Tắt Obstacle để trả lại vùng Walkable cho bản thân và người khác
            obstacle.enabled = false;

            // 2. CHỜ 2 FRAMES (Bắt buộc để luồng C++ vá xong lỗ hổng NavMesh)
            yield return null;
            yield return null;

            // 3. Bật Agent và bắt đầu lao tới đích
            agent.enabled = true;
            agent.SetDestination(destination);
            isRunning = true;
        }

        private void Update()
        {
            if (!isRunning || !agent.enabled) return;

            if (human != null && human.TargetCar != null && human.TargetCar.magnet != null)
            {
                if (human.TargetCar.magnet.IsWithinRange(human))
                {
                    Stop(); // Tắt Agent
                    human.Arrive(); // Gọi xe hút vào
                    return;
                }
            }

            if (!agent.pathPending)
            {
                float distanceToTarget = Vector3.Distance(transform.position, agent.destination);

                if (distanceToTarget <= 0.3f || agent.remainingDistance <= agent.stoppingDistance)
                {
                    Stop(); // Tắt Agent
                    human.Arrive(); // Báo TileHuman là đã đến đích
                }
            }
        }

        public void Stop()
        {
            isRunning = false;
            StopAllCoroutines();
            if (agent != null && agent.enabled) agent.enabled = false;
            if (obstacle != null && obstacle.enabled) obstacle.enabled = false;
        }
    }
}