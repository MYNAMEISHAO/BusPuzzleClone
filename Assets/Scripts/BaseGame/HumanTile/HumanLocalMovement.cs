using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        [Header("Chỉ số cơ bản")]
        [SerializeField, Min(.1f)] float speed = 5f;
        [SerializeField, Min(0f)] float baseTurnSpeed = 10f;

        [Header("Né tránh chướng ngại vật")]
        [SerializeField, Min(0f)] float obstacleCheckDistance = 1.2f;
        [SerializeField, Min(1f)] float carCheckDistanceMultiplier = 3f;
        [SerializeField, Range(1f, 15f)] float rayStepAngle = 3f;
        [SerializeField] float sweepRadius = 0.3f;
        [SerializeField, Range(10f, 180f)] float whiskerAngle = 45f;
        [SerializeField] LayerMask obstacleMask = ~0;
        [SerializeField] bool drawDebugRays = true;

        [SerializeField] CapsuleCollider body;

        public float CarCheckDistance => obstacleCheckDistance * carCheckDistanceMultiplier;

        readonly List<Vector3> route = new List<Vector3>();
        int waypoint;
        Car target;
        bool initialized;

        private static readonly RaycastHit[] hitCache = new RaycastHit[20];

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
        //Move
        public bool MoveTowards(float dt)
        {
            if (!initialized || target == null || !target.IsParked || dt <= 0f) return false;

            if (UpdatePath(out Vector3 desiredDir)) return true;

            Vector3 rayOrigin = body.bounds.center;
            Vector3 forwardDir = transform.forward;
            CalculateAvoidance(rayOrigin, forwardDir, desiredDir, out Vector3 lookDirection, out bool canMoveForward);

            ApplyMovement(lookDirection, canMoveForward, dt);

            return false;
        }
        private bool UpdatePath(out Vector3 desiredDir)
        {
            desiredDir = Vector3.zero;

            if (waypoint < route.Count)
            {
                Vector3 currentDest = route[waypoint];
                currentDest.y = transform.position.y;
                if (drawDebugRays) Debug.DrawLine(transform.position, currentDest, Color.magenta, 0.1f);

                if (Vector3.Distance(transform.position, currentDest) < 0.2f) waypoint++;
            }

            Vector3 goal = target.ApproachPosition;
            goal.y = transform.position.y;

            if (Vector3.Distance(transform.position, goal) < 0.2f)
            {
                Stop();
                return true;
            }

            Vector3 desiredPos = waypoint < route.Count ? route[waypoint] : goal;
            desiredDir = (desiredPos - transform.position).normalized;
            return false;
        }

        private void CalculateAvoidance(Vector3 rayOrigin, Vector3 forwardDir, Vector3 desiredDir, out Vector3 lookDirection, out bool canMoveForward)
        {
            lookDirection = desiredDir;
            canMoveForward = true;

            if (CheckCarAtDistance(rayOrigin, forwardDir))
            {
                lookDirection = -forwardDir;
                if (drawDebugRays) Debug.DrawRay(rayOrigin, forwardDir * CarCheckDistance, Color.red);
                return; 
            }
            if (CheckObstacle(rayOrigin, forwardDir, obstacleCheckDistance, out _))
            {
                if (TryGetClearWhisker(rayOrigin, forwardDir, out Vector3 clearDir))
                {
                    lookDirection = clearDir;
                }
                else
                {
                    lookDirection = desiredDir;
                    canMoveForward = false;
                }
            }
            else
            {
                if (drawDebugRays) Debug.DrawRay(rayOrigin, forwardDir * obstacleCheckDistance, Color.green);
            }
        }

        private bool CheckCarAtDistance(Vector3 rayOrigin, Vector3 forwardDir)
        {
            float scaledRadius = sweepRadius * transform.lossyScale.x;
            float scaledCarDist = CarCheckDistance * transform.lossyScale.z;

            int hitCount = Physics.SphereCastNonAlloc(rayOrigin, scaledRadius, forwardDir, hitCache, scaledCarDist, obstacleMask, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hitCache[i];
                if (hit.collider.gameObject == gameObject) continue;

                Car hitCar = hit.collider.GetComponentInParent<Car>();
                bool isMagnetZone = hit.collider.GetComponent<CarMagnet>() != null;

                if ((hitCar != null && hitCar != target) || (isMagnetZone && hitCar != target))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryGetClearWhisker(Vector3 rayOrigin, Vector3 forwardDir, out Vector3 clearDir)
        {
            for (float angle = rayStepAngle; angle <= whiskerAngle; angle += rayStepAngle)
            {
                Vector3 rightDir = Quaternion.Euler(0, angle, 0) * forwardDir;
                if (!CheckObstacle(rayOrigin, rightDir, obstacleCheckDistance, out _))
                {
                    clearDir = Quaternion.Euler(0, 90f, 0) * forwardDir;
                    return true;
                }
                Vector3 leftDir = Quaternion.Euler(0, -angle, 0) * forwardDir;
                if (!CheckObstacle(rayOrigin, leftDir, obstacleCheckDistance, out _))
                {
                    clearDir = Quaternion.Euler(0, -90f, 0) * forwardDir;
                    return true;
                }
            }

            clearDir = Vector3.zero;
            return false;
        }

        private void ApplyMovement(Vector3 lookDirection, bool canMoveForward, float dt)
        {
            lookDirection.y = 0;
            float moveSpeedMultiplier = 1f;
            if (lookDirection != Vector3.zero)
            {
                float angleDifference = Vector3.Angle(transform.forward, lookDirection);
                float curveTime = Mathf.Clamp01(angleDifference / 180f);
                float speedMultiplier = GlobalCurveConfig.Instance.HumanTurnSpeedCurve.Evaluate(curveTime);
                float dynamicTurnSpeed = baseTurnSpeed * speedMultiplier;

                Quaternion targetRot = Quaternion.LookRotation(lookDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dynamicTurnSpeed * dt);
                moveSpeedMultiplier = Mathf.Lerp(1f, 0.2f, angleDifference / 180f);
            }

            if (canMoveForward)
            {
                transform.position += transform.forward * speed * moveSpeedMultiplier * dt;
            }
        }

        // ====================================================================
        // UTILITIES & GIZMOS
        // ====================================================================
        private bool CheckObstacle(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            float scaledRadius = sweepRadius * transform.lossyScale.x;
            float scaledDistance = distance * transform.lossyScale.z;

            if (Physics.SphereCast(origin, scaledRadius, direction, out hit, scaledDistance, obstacleMask, QueryTriggerInteraction.Collide))
            {
                if (hit.collider.gameObject == gameObject) return false;
                if (target != null && hit.collider.transform.IsChildOf(target.transform)) return false;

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
            return !CheckObstacle(origin, direction, obstacleCheckDistance, out _);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!drawDebugRays) return;

            Vector3 origin = body != null ? body.bounds.center : transform.position + Vector3.up;
            Vector3 forwardDir = transform.forward;
            float scaledRadius = sweepRadius * transform.lossyScale.x;
            float scaledDistance = obstacleCheckDistance * transform.lossyScale.z;

            // 1. Quét tia ngắn
            bool isFrontBlocked = CheckObstacle(origin, forwardDir, obstacleCheckDistance, out _);
            Gizmos.color = isFrontBlocked ? Color.red : Color.green;
            Gizmos.DrawWireSphere(origin, scaledRadius);
            Gizmos.DrawWireSphere(origin + forwardDir * scaledDistance, scaledRadius);
            Gizmos.DrawLine(origin, origin + forwardDir * scaledDistance);

            // 2. Quét tia xa tìm xe
            float scaledCarDist = CarCheckDistance * transform.lossyScale.z;
            Gizmos.color = new Color(0f, 1f, 1f, 0.4f);
            Gizmos.DrawWireSphere(origin + forwardDir * scaledCarDist, scaledRadius);
            Gizmos.DrawLine(origin, origin + forwardDir * scaledCarDist);

            // 3. Quét tia hình quạt
            for (float angle = rayStepAngle; angle <= whiskerAngle; angle += rayStepAngle)
            {
                Vector3 rightDir = Quaternion.Euler(0, angle, 0) * forwardDir;
                bool rBlocked = CheckObstacle(origin, rightDir, obstacleCheckDistance, out _);
                Gizmos.color = rBlocked ? Color.red : Color.yellow;
                Gizmos.DrawRay(origin, rightDir * scaledDistance);

                Vector3 leftDir = Quaternion.Euler(0, -angle, 0) * forwardDir;
                bool lBlocked = CheckObstacle(origin, leftDir, obstacleCheckDistance, out _);
                Gizmos.color = lBlocked ? Color.red : Color.yellow;
                Gizmos.DrawRay(origin, leftDir * scaledDistance);
            }
        }
#endif
    }
}