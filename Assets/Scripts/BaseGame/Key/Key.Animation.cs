using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class Key
    {
        [Header("Fly: rise, spin, aim, accelerate")]
        [SerializeField] internal Transform keyTip;
        [SerializeField] internal float flightSpinSpeed = 360f;
        [SerializeField] internal Vector3 tipAxis = Vector3.right;
        [SerializeField, Min(.01f)] internal float riseDuration = .45f;
        [SerializeField, Min(0f)] internal float riseHeight = 1.5f;
        [SerializeField, Min(.01f)] internal float spinDuration = .35f;
        [SerializeField] internal float spinDegrees = 240f;
        [SerializeField, Min(.01f)] internal float aimDuration = .3f;
        [SerializeField, Min(.01f)] internal float flightAcceleration = 7f;
        [SerializeField, Min(.01f)] internal float approachHeight = .65f;
        [SerializeField, Range(.05f, 1f)] internal float unlockScale = .35f;
        [Header("Unlock")]
        [SerializeField, Min(.01f)] internal float insertAlignDuration = .2f;
        [SerializeField, Min(.01f)] internal float insertDuration = .25f;
        [SerializeField, Min(0f)] internal float insertDepth = .12f;
        [SerializeField, Min(0f)] internal float waitBeforeTurn = .25f;
        [SerializeField, Min(.01f)] internal float turnDuration = .55f;
        [SerializeField] internal float turnDegrees = 90f;
        [SerializeField, Min(0f)] internal float chainBurstDelay = .1f;
        [SerializeField] private Vector3 toothAxis = Vector3.forward;
        [SerializeField] private Vector3 toothWorldDirection = Vector3.back;
        internal Transform Hole => Target != null ? Target.KeyHole : null;
        internal Vector3 TipPosition => keyTip != null ? keyTip.position : transform.position;
        internal Vector3 ApproachPoint => Hole.position + Hole.up * approachHeight;
        internal Quaternion Aim(Vector3 direction)
        {
            if (direction.sqrMagnitude < .000001f) return transform.rotation;
            Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > .98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(direction, up) * Quaternion.FromToRotation(tipAxis.normalized, Vector3.forward);
        }
        internal void PlaceTip(Vector3 position, Quaternion rotation)
        {
            transform.rotation = rotation;
            transform.position += position - TipPosition;
        }
        private void LateUpdate()
        {
            // Animator moves the car after Level.Update; keep the inserted tip attached to KeyHole.
            if (CurrentState == Unlock && Hole != null) Unlock.RefreshPose(this);
        }
        internal Quaternion GetInsertionRotation()
        {
            Vector3 axis = -Hole.up;
            Quaternion rotation = Aim(axis);

            Vector3 desired = Vector3.ProjectOnPlane(
                toothWorldDirection, axis);

            Vector3 current = Vector3.ProjectOnPlane(
                rotation * toothAxis, axis);

            if (desired.sqrMagnitude < .000001f ||
                current.sqrMagnitude < .000001f)
                return rotation;

            float angle = Vector3.SignedAngle(current, desired, axis);
            return Quaternion.AngleAxis(angle, axis) * rotation;
        }
    }
}
