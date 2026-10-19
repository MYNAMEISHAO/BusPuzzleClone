using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class CarMagnet : MonoBehaviour
    {
        [Tooltip("Diem human bay vao. De trong se dung Car Point hoac tam xe.")]
        public Transform suckPoint;
        Car car;

        public Car Owner => car != null ? car : (car = GetComponentInParent<Car>());
        public Vector3 Destination => suckPoint != null ? suckPoint.position :
            Owner != null && Owner.transform != null ? Owner.transform.position : transform.position;

        // Distance fallback works even when the layer collision matrix suppresses trigger messages.
        public bool IsWithinRange(TileHuman human) => isActiveAndEnabled && human != null && human.IsWithinBoardingRange(this);

        public bool TryAttract(TileHuman human)
        {
            if (!isActiveAndEnabled || Owner == null || !Owner.isActiveAndEnabled || !Owner.IsParked) return false;
            if (human == null || human.TargetCar != Owner || !Owner.HasReservation(human)) return false;
            if (!human.BeginBoarding(this)) return false;
            AudioManager.Instance.PlayHumanBoard();
            Owner.Visual?.Rumbling();
            return true;
        }

        void OnTriggerEnter(Collider other) => TryAttract(ComponentCache.HumanOwner(other));
        void OnTriggerStay(Collider other) => TryAttract(ComponentCache.HumanOwner(other));

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Destination, .1f);
            Gizmos.DrawLine(transform.position, Destination);
        }
    }
}
