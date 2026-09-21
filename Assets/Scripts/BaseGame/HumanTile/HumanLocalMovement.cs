using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [Header("Chỉ số cơ bản")]
        [SerializeField, Min(.1f)] float speed = 5f;
        [SerializeField, Min(0f)] float baseTurnSpeed = 10f; // Tốc độ xoay gốc

        [Header("Né tránh 3 tia (Whiskers)")]
        [SerializeField, Min(0f)] float obstacleCheckDistance = 1.2f;
        [SerializeField, Range(10f, 90f)] float whiskerAngle = 45f; // Góc của 2 tia cảm biến phụ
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
            Vector3 lookDirection = desiredDir;
            Vector3 rayOrigin = body.bounds.center;
            Vector3 forwardDir = transform.forward;
            if (CheckObstacle(rayOrigin, forwardDir, obstacleCheckDistance, out RaycastHit hitFront))
            {
                Vector3 rightWhisker = Quaternion.Euler(0, whiskerAngle, 0) * forwardDir;
                Vector3 leftWhisker = Quaternion.Euler(0, -whiskerAngle, 0) * forwardDir;
                bool rightBlocked = CheckObstacle(rayOrigin, rightWhisker, obstacleCheckDistance, out _);
                bool leftBlocked = CheckObstacle(rayOrigin, leftWhisker, obstacleCheckDistance, out _);
                if (!rightBlocked)
                {
                    lookDirection = Quaternion.Euler(0, 90f, 0) * forwardDir;
                }
                else if (!leftBlocked)
                {
                    lookDirection = Quaternion.Euler(0, -90f, 0) * forwardDir;
                }
                else
                {
                    lookDirection = -forwardDir;
                }
                if (drawDebugRays)
                {
                    Debug.DrawRay(rayOrigin, forwardDir * hitFront.distance, Color.red);
                    Debug.DrawRay(rayOrigin, rightWhisker * obstacleCheckDistance, rightBlocked ? Color.red : Color.yellow);
                    Debug.DrawRay(rayOrigin, leftWhisker * obstacleCheckDistance, leftBlocked ? Color.red : Color.yellow);
                }
            }
            else
            {
                if (drawDebugRays) Debug.DrawRay(rayOrigin, forwardDir * obstacleCheckDistance, Color.green);
            }
            lookDirection.y = 0;
            if (lookDirection != Vector3.zero)
            {
                float angleDifference = Vector3.Angle(transform.forward, lookDirection);
                float curveTime = Mathf.Clamp01(angleDifference / 180f);
                float speedMultiplier = GlobalCurveConfig.Instance.HumanTurnSpeedCurve.Evaluate(curveTime);
                float dynamicTurnSpeed = baseTurnSpeed * speedMultiplier;
                Quaternion targetRot = Quaternion.LookRotation(lookDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dynamicTurnSpeed * dt);
            }
            transform.position += transform.forward * speed * dt;
            return false;
        }
        /// <summary>
        /// ----------------------------Check Tarrget-------------------
        /// </summary>
        private bool CheckObstacle(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            if (Physics.Raycast(origin, direction, out hit, distance, obstacleMask))
            {
                if (hit.collider.gameObject == gameObject)
                    return false;
                if (target != null && hit.collider.transform.IsChildOf(target.transform))
                    return false;

                return true;
            }
            return false;
        }
        public bool IsFrontClear(Vector3 nextWaypoint)
        {
            if (body == null) return false;
            Vector3 origin = body.bounds.center;
            Vector3 desiredPos = nextWaypoint;
            desiredPos.y = transform.position.y;
            Vector3 direction = (desiredPos - transform.position).normalized;
            bool isBlocked = CheckObstacle(origin, direction, obstacleCheckDistance, out RaycastHit hit);
            return !isBlocked;
        }
    }
}