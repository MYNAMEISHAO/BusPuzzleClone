using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanLocalMovement : MonoBehaviour
    {
        public enum MovementState { Idle, Steering }

        [Header("Movement")]
        [SerializeField] private float maxSpeed = 5f;
        [SerializeField] private float minSpeed = 1.2f;
        [SerializeField] private float acceleration = 10f;
        [SerializeField] private float rotationSpeed = 720f;
        [SerializeField] private float arriveDistance = 0.25f;

        [Header("Direction Search")]
        [SerializeField] private int sampleCount = 25;
        [SerializeField] private float maxAngle = 170f;
        [SerializeField] private float lookAhead = 1.5f;
        [SerializeField] private float probeRadius = 0.2f;
        [SerializeField] private float probeHeight = 0.5f;

        [Header("Score")]
        [SerializeField] private float targetWeight = 4f;
        [SerializeField] private float clearanceWeight = 6f;
        [SerializeField] private float continuityWeight = 1.5f;
        [SerializeField] private float separationWeight = 4f;
        [SerializeField] private float crowdWeight = 3f;
        [SerializeField] private float sideBiasWeight = 0.2f;

        [Header("Human Avoidance")]
        [SerializeField] private float separationRadius = 0.9f;
        [SerializeField] private float crowdProbeDistance = 1f;
        [SerializeField] private float crowdProbeRadius = 0.5f;

        [Header("Hard Obstacles")]
        [SerializeField] private LayerMask obstacleMask;
        [SerializeField] private float collisionSkin = 0.03f;

        [Header("Pre Scan")]
        [SerializeField] private int viabilitySteps = 4;
        [SerializeField] private float viabilityStepDistance = 0.5f;
        [SerializeField] private float minimumViableClearance = 0.08f;

        [Header("Speed")]
        [SerializeField, Range(0f, 1f)] private float turnSlowAmount = 0.6f;
        [SerializeField, Range(0f, 1f)] private float obstacleSlowAmount = 0.8f;
        [SerializeField, Range(0f, 1f)] private float crowdSlowAmount = 0.45f;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[24];
        private TileHuman human;
        private Car targetCar;
        private MovementState state = MovementState.Idle;
        private Vector3 moveDirection;
        private float speed;
        private float currentClearance = 1f;
        private int nearbyHumans;
        private int sidePreference;

        public MovementState State => state;
        public bool IsRunning => state == MovementState.Steering;
        public Vector3 Velocity => moveDirection * speed;

        private void Awake()
        {
            sidePreference = (GetInstanceID() & 1) == 0 ? 1 : -1;
        }

        public void Initialize(TileHuman owner)
        {
            human = owner;
            Stop();
        }

        public bool HasViablePath(Car car)
        {
            if (human == null) return false;
            if (car == null) return false;
            if (!car.IsParked) return false;
            Vector3 position = transform.position;
            Vector3 direction = FlatDirection(position, car.ApproachPosition);
            if (direction.sqrMagnitude <= 0.001f) return true;
            for (int i = 0; i < Mathf.Max(1, viabilitySteps); i++)
            {
                Vector3 desired = FlatDirection(position, car.ApproachPosition);
                if (desired.sqrMagnitude <= 0.001f) return true;
                Vector3 separation = GetSeparation(position, out _);
                Vector3 best = FindBestDirection(position, desired, direction, separation, car, out float clearance);
                if (best.sqrMagnitude <= 0.001f) return false;
                if (clearance < minimumViableClearance) return false;
                float distance = Mathf.Min(viabilityStepDistance, FlatDistance(position, car.ApproachPosition));
                position += best * distance;
                direction = best;
            }
            return true;
        }

        public bool StartMove(Car car)
        {
            if (human == null) return false;
            if (car == null) return false;
            if (!car.IsParked) return false;
            targetCar = car;
            state = MovementState.Steering;
            speed = minSpeed;
            moveDirection = FlatDirection(transform.position, car.ApproachPosition);
            if (moveDirection.sqrMagnitude <= 0.001f) moveDirection = transform.forward;
            return true;
        }

        private void Update()
        {
            if (state != MovementState.Steering) return;
            UpdateSteering();
        }

        private void UpdateSteering()
        {
            if (human == null || targetCar == null || !targetCar.IsParked)
            {
                Stop();
                return;
            }
            if (targetCar.magnet != null && targetCar.magnet.IsWithinRange(human))
            {
                Stop();
                human.Arrive();
                return;
            }
            Vector3 desired = FlatDirection(transform.position, targetCar.ApproachPosition);
            float targetDistance = FlatDistance(transform.position, targetCar.ApproachPosition);
            if (targetDistance <= arriveDistance && targetCar.magnet != null)
            {
                Stop();
                human.Arrive();
                return;
            }
            if (desired.sqrMagnitude <= 0.001f) return;
            Vector3 separation = GetSeparation(transform.position, out nearbyHumans);
            Vector3 best = FindBestDirection(transform.position, desired, moveDirection, separation, targetCar, out currentClearance);
            if (best.sqrMagnitude <= 0.001f)
            {
                speed = Mathf.MoveTowards(speed, 0f, acceleration * Time.deltaTime);
                return;
            }
            UpdateSpeed(desired, best);
            SmoothDirection(best);
            Move();
            Rotate(moveDirection);
        }

        private Vector3 FindBestDirection(Vector3 origin, Vector3 desired, Vector3 previous, Vector3 separation, Car ignoredCar, out float bestClearance)
        {
            Vector3 best = Vector3.zero;
            float highestScore = float.MinValue;
            bestClearance = 0f;
            int count = Mathf.Max(5, sampleCount);
            for (int i = 0; i < count; i++)
            {
                float angle = GetSampleAngle(i, count);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * desired;
                direction.y = 0f;
                if (direction.sqrMagnitude <= 0.001f) continue;
                direction.Normalize();
                float clearance = GetObstacleClearance(origin, direction, ignoredCar);
                if (clearance <= 0.001f) continue;
                float targetScore = ScoreDot(direction, desired);
                float continuityScore = ScoreDot(direction, previous);
                float separationScore = separation.sqrMagnitude > 0.001f ? ScoreDot(direction, separation) : 0.5f;
                float crowdScore = GetCrowdScore(origin, direction);
                float sideScore = GetSideScore(angle);
                float score = targetScore * targetWeight;
                score += clearance * clearanceWeight;
                score += continuityScore * continuityWeight;
                score += separationScore * separationWeight;
                score += crowdScore * crowdWeight;
                score += sideScore * sideBiasWeight;
                if (score <= highestScore) continue;
                highestScore = score;
                best = direction;
                bestClearance = clearance;
            }
            return best;
        }

        private float GetSampleAngle(int index, int count)
        {
            if (index == 0) return 0f;
            int pair = (index + 1) / 2;
            float step = maxAngle / Mathf.Max(1, count / 2);
            float angle = pair * step;
            return index % 2 == 1 ? angle : -angle;
        }

        private float GetSideScore(float angle)
        {
            if (Mathf.Abs(angle) <= 0.001f) return 0.5f;
            bool preferred = sidePreference > 0 ? angle > 0f : angle < 0f;
            return preferred ? 1f : 0f;
        }

        private Vector3 GetSeparation(Vector3 origin, out int count)
        {
            count = 0;
            Vector3 result = Vector3.zero;
            TileHumanContainer owner = human != null ? human.Owner : null;
            if (owner == null || owner.Grid == null) return result;
            foreach (TileHuman other in owner.Grid)
            {
                if (!IsAvoidableHuman(other)) continue;
                Vector3 away = origin - other.transform.position;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance <= 0.001f || distance >= separationRadius) continue;
                float strength = 1f - distance / separationRadius;
                result += away.normalized * strength;
                count++;
            }
            if (result.sqrMagnitude > 1f) result.Normalize();
            return result;
        }

        private float GetCrowdScore(Vector3 origin, Vector3 direction)
        {
            TileHumanContainer owner = human != null ? human.Owner : null;
            if (owner == null || owner.Grid == null) return 1f;
            Vector3 probe = origin + direction * crowdProbeDistance;
            int count = 0;
            foreach (TileHuman other in owner.Grid)
            {
                if (!IsAvoidableHuman(other)) continue;
                Vector3 delta = other.transform.position - probe;
                delta.y = 0f;
                if (delta.sqrMagnitude > crowdProbeRadius * crowdProbeRadius) continue;
                count++;
            }
            return 1f / (1f + count);
        }

        private bool IsAvoidableHuman(TileHuman other)
        {
            if (other == null) return false;
            if (other == human) return false;
            if (!other.gameObject.activeInHierarchy) return false;
            if (other.HasBoarded) return false;
            if (other.IsBoarding) return false;
            return true;
        }

        private float GetObstacleClearance(Vector3 position, Vector3 direction, Car ignoredCar)
        {
            Vector3 origin = position + Vector3.up * probeHeight;
            int count = Physics.SphereCastNonAlloc(origin, probeRadius, direction, hitBuffer, lookAhead, obstacleMask, QueryTriggerInteraction.Ignore);
            float closest = lookAhead;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hitBuffer[i].collider;
                if (ShouldIgnoreObstacle(collider, ignoredCar)) continue;
                if (hitBuffer[i].distance >= closest) continue;
                closest = hitBuffer[i].distance;
                found = true;
            }
            return found ? Mathf.Clamp01(closest / Mathf.Max(0.01f, lookAhead)) : 1f;
        }

        private bool ShouldIgnoreObstacle(Collider collider, Car ignoredCar)
        {
            if (collider == null) return true;
            if (collider.transform == transform) return true;
            if (collider.transform.IsChildOf(transform)) return true;
            if (collider.GetComponentInParent<TileHuman>() != null) return true;
            Car car = collider.GetComponentInParent<Car>();
            return car != null && car == ignoredCar;
        }

        private void UpdateSpeed(Vector3 desired, Vector3 best)
        {
            float turnAmount = Mathf.Clamp01(Vector3.Angle(desired, best) / Mathf.Max(1f, maxAngle));
            float obstacleAmount = 1f - currentClearance;
            float crowdAmount = Mathf.Clamp01(nearbyHumans / 5f);
            float slowAmount = turnAmount * turnSlowAmount;
            slowAmount = Mathf.Max(slowAmount, obstacleAmount * obstacleSlowAmount);
            slowAmount = Mathf.Max(slowAmount, crowdAmount * crowdSlowAmount);
            float targetSpeed = Mathf.Lerp(maxSpeed, minSpeed, Mathf.Clamp01(slowAmount));
            speed = Mathf.MoveTowards(speed, targetSpeed, acceleration * Time.deltaTime);
        }

        private void SmoothDirection(Vector3 best)
        {
            if (moveDirection.sqrMagnitude <= 0.001f)
            {
                moveDirection = best;
                return;
            }
            float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
            moveDirection = Vector3.Slerp(moveDirection, best, blend);
            moveDirection.y = 0f;
            if (moveDirection.sqrMagnitude > 0.001f) moveDirection.Normalize();
            if (GetObstacleClearance(transform.position, moveDirection, targetCar) <= 0.02f) moveDirection = best;
        }

        private void Move()
        {
            if (moveDirection.sqrMagnitude <= 0.001f) return;
            if (speed <= 0.001f) return;
            float wanted = speed * Time.deltaTime;
            float allowed = GetAllowedDistance(moveDirection, wanted);
            if (allowed <= 0f) return;
            transform.position += moveDirection * allowed;
        }

        private float GetAllowedDistance(Vector3 direction, float wanted)
        {
            Vector3 origin = transform.position + Vector3.up * probeHeight;
            float castDistance = wanted + collisionSkin;
            int count = Physics.SphereCastNonAlloc(origin, probeRadius, direction, hitBuffer, castDistance, obstacleMask, QueryTriggerInteraction.Ignore);
            float allowed = wanted;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hitBuffer[i].collider;
                if (ShouldIgnoreObstacle(collider, targetCar)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hitBuffer[i].distance - collisionSkin));
            }
            return allowed;
        }

        private void Rotate(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.001f) return;
            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotationSpeed * Time.deltaTime);
        }

        private static float ScoreDot(Vector3 a, Vector3 b)
        {
            if (a.sqrMagnitude <= 0.001f || b.sqrMagnitude <= 0.001f) return 0.5f;
            return Mathf.Clamp01((Vector3.Dot(a.normalized, b.normalized) + 1f) * 0.5f);
        }

        private static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.zero;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public void Stop()
        {
            state = MovementState.Idle;
            targetCar = null;
            speed = 0f;
            moveDirection = Vector3.zero;
            currentClearance = 1f;
            nearbyHumans = 0;
        }

        public void SuspendForBoarding()
        {
            Stop();
        }

        public void Shutdown()
        {
            Stop();
            human = null;
        }
    }
}