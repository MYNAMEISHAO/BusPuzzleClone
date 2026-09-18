using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [Header("Chỉ số cơ bản")]
        [SerializeField, Min(.1f)] float speed = 5f;
        [SerializeField, Min(0f)] float baseTurnSpeed = 10f; // Tốc độ xoay gốc

        [Header("Né tránh 1 tia")]
        [SerializeField, Min(0f)] float obstacleCheckDistance = 1f;
        [SerializeField] LayerMask obstacleMask = ~0;
        [SerializeField] bool drawDebugRays = true;

        [SerializeField] CapsuleCollider body;

        readonly List<Vector3> route = new List<Vector3>();
        int waypoint;
        Car target;
        bool initialized;

        public void Initialize(TileHuman owner, float cellDistance)
        {
            if (body == null)
            {
                var bodies = ComponentCache.Collect<CapsuleCollider>(transform);
                if (bodies.Length == 1) body = bodies[0];
            }
            if (body == null || !body.transform.IsChildOf(transform))
                throw new System.InvalidOperationException("Assign Human CapsuleCollider to Body.");

            //foreach (var collider in ComponentCache.Collect<Collider>(transform))
            //    collider.isTrigger = true;

            body.enabled = true;
            initialized = true;
            Stop();
        }

        public void Stop()
        {
            route.Clear();
            waypoint = 0;
            target = null;
        }

        public bool TrySetRouteAndTarget(List<Vector3> points, Car carTarget)
        {
            Stop();
            if (!initialized || points == null || points.Count == 0 || carTarget == null || !carTarget.IsParked)
                return false;

            target = carTarget;
            foreach (var point in points)
            {
                route.Add(new Vector3(point.x, transform.position.y, point.z));
            }
            return true;
        }

        public bool MoveTowards(float dt)
        {
            if (!initialized || target == null || !target.IsParked || dt <= 0f) return false;

            if (waypoint < route.Count)
            {
                Vector3 currentDest = route[waypoint];
                currentDest.y = transform.position.y;
                if (Vector3.Distance(transform.position, currentDest) < 0.2f)
                {
                    waypoint++;
                }
            }

            Vector3 goal = target.transform.position;
            goal.y = transform.position.y;
            if (Vector3.Distance(transform.position, goal) < 0.2f)
            {
                Stop();
                return true;
            }

            Vector3 desiredPos = waypoint < route.Count ? route[waypoint] : goal;
            Vector3 desiredDir = (desiredPos - transform.position).normalized;

            Vector3 rayOrigin = body.bounds.center;
            Vector3 lookDirection = desiredDir;

            if (Physics.Raycast(rayOrigin, transform.forward, out RaycastHit hit, obstacleCheckDistance, obstacleMask))
            {
                if (hit.collider.gameObject != gameObject && !hit.collider.transform.IsChildOf(target.transform))
                {
                    Vector3 cross = Vector3.Cross(transform.forward, hit.normal);
                    float turnDir = cross.y > 0 ? 1f : -1f;

                    if (Mathf.Abs(cross.y) < 0.05f) turnDir = 1f;

                    lookDirection = Quaternion.Euler(0, 90f * turnDir, 0) * transform.forward;

                    if (drawDebugRays) Debug.DrawRay(rayOrigin, transform.forward * hit.distance, Color.red);
                }
            }
            else
            {
                if (drawDebugRays) Debug.DrawRay(rayOrigin, transform.forward * obstacleCheckDistance, Color.green);
            }

            // --- CẬP NHẬT GỌI TỪ GLOBAL CONFIG Ở ĐÂY ---
            lookDirection.y = 0;
            if (lookDirection != Vector3.zero)
            {
                float angleDifference = Vector3.Angle(transform.forward, lookDirection);
                float curveTime = angleDifference / 180f;

                // Lấy giá trị Curve từ Config Singleton
                float speedMultiplier = GlobalCurveConfig.Instance.HumanTurnSpeedCurve.Evaluate(curveTime);
                float dynamicTurnSpeed = baseTurnSpeed * speedMultiplier;

                Quaternion targetRot = Quaternion.LookRotation(lookDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dynamicTurnSpeed * dt);
            }

            transform.position += transform.forward * speed * dt;

            return false;
        }
    }
}