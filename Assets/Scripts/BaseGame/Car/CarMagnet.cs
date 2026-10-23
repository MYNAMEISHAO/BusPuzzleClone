using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class CarMagnet : MonoBehaviour
    {
        [Tooltip("Điểm Human bay vào. Để trống sẽ dùng tâm xe.")]
        public Transform suckPoint;

        private Car car;

        public Car Owner =>
            car != null ? car : (car = GetComponentInParent<Car>());

        public Vector3 Destination =>
            suckPoint != null
                ? suckPoint.position
                : Owner != null
                    ? Owner.transform.position
                    : transform.position;

        public bool IsWithinRange(TileHuman human)
        {
            return isActiveAndEnabled
                && human != null
                && human.IsWithinBoardingRange(this);
        }

        public bool TryAttract(TileHuman human)
        {
            if (!isActiveAndEnabled ||
                Owner == null ||
                !Owner.isActiveAndEnabled ||
                !Owner.IsParked)
                return false;

            if (human == null ||
                human.TargetCar != Owner ||
                !Owner.HasReservation(human))
                return false;

            if (!human.BeginBoarding(this))
                return false;

            AudioManager.Instance.PlayHumanBoard();
            Owner.Visual?.Rumbling();

            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Destination, .1f);
            Gizmos.DrawLine(transform.position, Destination);
        }
    }
}