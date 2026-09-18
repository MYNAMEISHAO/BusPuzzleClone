using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        // Thông số di chuyển
        [SerializeField, Min(.1f)] float speed = 5f;
        [SerializeField, Min(0)] float turnSpeed = 12f;

        // Thông số dò đường (Steering)
        [SerializeField, Min(0)] float obstacleCheckRadius;
        [SerializeField, Min(0)] float obstacleCheckDistance;
        [SerializeField, Range(8, 32)] int directionCount = 16;

        // Mask & Component vật lý
        [SerializeField] LayerMask obstacleMask = ~0;
        [SerializeField] Rigidbody rigid;
        [SerializeField] CapsuleCollider body;

        // Bộ đệm (Cache) để tối ưu NonAlloc
        readonly RaycastHit[] hits = new RaycastHit[200];
        readonly List<Vector3> route = new List<Vector3>();

        // Trạng thái cục bộ
        Vector3 previousDirection;
        float radius, spacing;
        int waypoint;
        Car target;
        bool initialized;

        Vector3 Center => body.transform.TransformPoint(body.center);

        public void Initialize(TileHuman owner, float cellDistance)
        {
            if (body == null)
            {
                var bodies = ComponentCache.Collect<CapsuleCollider>(transform);
                if (bodies.Length == 1) body = bodies[0];
            }

            if (body == null || !body.transform.IsChildOf(transform))
                throw new System.InvalidOperationException("Assign Human CapsuleCollider to Body.");

            // Tối ưu cách lấy Rigidbody không sinh mảng rác
            if (rigid == null && !TryGetComponent(out rigid))
            {
                rigid = gameObject.AddComponent<Rigidbody>();
            }

            foreach (var collider in ComponentCache.Collect<Collider>(transform))
            {
                collider.isTrigger = true;
            }

            body.enabled = true;
            rigid.isKinematic = false;

            // Khóa hoàn toàn trục Y, tắt trọng lực để bỏ luôn FixedUpdate quét đất
            rigid.useGravity = false;
            rigid.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;

            var scale = body.transform.lossyScale;
            radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            spacing = Mathf.Max(.01f, cellDistance);

            initialized = true;
            Stop();
        }

        public void Stop()
        {
            route.Clear();
            waypoint = 0;
            target = null;
            previousDirection = Vector3.zero;

            if (rigid != null && !rigid.isKinematic)
            {
                rigid.linearVelocity = Vector3.zero;
            }
        }

        // Gộp chung hàm set đường đi và đích đến để tránh gán biến target thừa thãi mỗi frame
        public void SetRouteAndTarget(List<Vector3> points, Car carTarget)
        {
            route.Clear();
            if (points != null) route.AddRange(points);

            waypoint = 0;
            target = carTarget;
        }

        // Lọc vật cản
        bool Blocks(Collider collider)
        {
            return collider != null &&
                   !collider.transform.IsChildOf(transform) &&
                   (target == null || !collider.transform.IsChildOf(target.transform)) &&
                   collider.bounds.max.y > body.bounds.min.y + .01f;
        }

        // Kiểm tra khoảng cách an toàn về một hướng
        float Clearance(Vector3 direction, float distance, float castRadius)
        {
            int n = Physics.SphereCastNonAlloc(Center, castRadius, direction, hits, distance, obstacleMask, QueryTriggerInteraction.Collide);
            float free = distance;

            if (n == hits.Length) return 0;

            for (int i = 0; i < n; i++)
            {
                if (Blocks(hits[i].collider))
                {
                    free = Mathf.Min(free, hits[i].distance);
                }
            }

            return free;
        }

        // Hàm di chuyển chính (Context Steering)
        public bool MoveTowards(float dt)
        {
            if (!initialized || target == null || !target.IsParked || dt <= 0) return false;

            Vector3 goal = target.transform.position - transform.position;
            goal.y = 0;

            float arrival = Mathf.Max(radius * .6f, speed * dt);

            // Đã tới đích
            if (goal.magnitude <= arrival)
            {
                Stop();
                return true;
            }

            // Đi theo các điểm Waypoint trên Grid
            while (waypoint < route.Count)
            {
                Vector3 offset = route[waypoint] - transform.position;
                offset.y = 0;

                if (offset.magnitude > Mathf.Max(spacing * .15f, speed * dt)) break;

                waypoint++;
            }

            Vector3 desired = waypoint < route.Count ? route[waypoint] - transform.position : goal;
            desired.y = 0;
            desired.Normalize();

            float probe = obstacleCheckDistance > 0 ? obstacleCheckDistance : Mathf.Max(spacing * 2, speed * dt * 2);
            float sensor = obstacleCheckRadius > 0 ? obstacleCheckRadius : radius;

            Vector3 best = desired;
            float bestScore = float.NegativeInfinity;

            // 1. CHẤM ĐIỂM CHỌN HƯỚNG TỐI ƯU
            for (int i = 0; i < directionCount; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(i * 360f / directionCount, Vector3.up) * desired;
                float free = Clearance(direction, probe, sensor);
                float dotTarget = Vector3.Dot(direction, desired);

                // Điểm cơ bản: Ưu tiên đường thoáng và hướng về mục tiêu
                float score = (free / probe) * 4f + dotTarget * 2f;

                // Phá vỡ vòng xoáy tam giác (Phạt nặng đi lùi hoặc đi ngang)
                if (dotTarget < 0.2f)
                {
                    score -= 5f;
                }

                // Quán tính nhỏ giúp quỹ đạo mượt mà
                score += Vector3.Dot(direction, previousDirection) * 0.5f;

                // Chống kẹt lắc lư đối xứng
                score += Random.Range(-0.01f, 0.01f);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = direction;
                }

                Debug.DrawRay(Center, direction * free, free < radius ? Color.red : Color.yellow);
            }

            // 2. HỆ THỐNG ĐẠP PHANH (YIELDING)
            float forwardClearance = Clearance(best, probe, sensor);
            float currentSpeed = speed;

            if (forwardClearance < radius * 0.8f)
            {
                // Kẹt sát mặt -> Đứng im chờ đợi
                currentSpeed = 0f;
                best = desired;
            }
            else if (Vector3.Dot(best, desired) < 0.5f)
            {
                // Đang phải lách gắt -> Giảm tốc độ
                currentSpeed *= 0.6f;
            }

            // 3. THỰC THI DI CHUYỂN
            previousDirection = best;

            // Cập nhật vận tốc (trục Y luôn bằng 0 vì đã bị khóa)
            rigid.linearVelocity = new Vector3(best.x * currentSpeed, 0f, best.z * currentSpeed);

            // Cập nhật góc xoay
            rigid.MoveRotation(Quaternion.Slerp(rigid.rotation, Quaternion.LookRotation(best), 1 - Mathf.Exp(-turnSpeed * dt)));

            Debug.DrawRay(Center, best * probe, Color.green);

            return false;
        }
    }
}