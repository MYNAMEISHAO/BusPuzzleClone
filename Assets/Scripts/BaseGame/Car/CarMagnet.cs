using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class CarMagnet : MonoBehaviour
    {
        [Tooltip("Diem human bay vao. De trong se dung Car Point hoac tam xe.")]
        public Transform suckPoint;
        [Min(.01f)] public float suckDuration = 1.35f;
        [SerializeField, Min(.05f)] float captureRadius = .65f;
        [SerializeField, Min(0f)] float arcHeight = 2.4f;
        Car car;

        public Car Owner => car != null ? car : (car = GetComponentInParent<Car>());
        public float CaptureRadius => captureRadius;
        public Vector3 Destination => suckPoint != null ? suckPoint.position :
            Owner != null && Owner.transform != null ? Owner.transform.position : transform.position;

        // Distance fallback works even when the layer collision matrix suppresses trigger messages.
        public bool IsWithinRange(TileHuman human)
        {
            if (human == null || !isActiveAndEnabled) return false;
            Vector3 delta = human.transform.position - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= captureRadius * captureRadius;
        }

        public bool TryAttract(TileHuman human)
        {
            if (!isActiveAndEnabled || Owner == null || !Owner.isActiveAndEnabled || !Owner.IsParked) return false;
            if (human == null || human.TargetCar != Owner || !Owner.HasReservation(human)) return false;
            if (!human.BeginBoarding(this, Mathf.Max(.01f, suckDuration), Mathf.Max(0f, arcHeight))) return false;
            AudioManager.Instance.PlayHumanBoard();
            Owner.Visual?.Rumbling();
            return true;
        }

        void OnTriggerEnter(Collider other) => TryAttract(other.GetComponentInParent<TileHuman>());
        void OnTriggerStay(Collider other) => TryAttract(other.GetComponentInParent<TileHuman>());

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, captureRadius);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Destination, .1f);
            Gizmos.DrawLine(transform.position, Destination);
        }
    }
}
