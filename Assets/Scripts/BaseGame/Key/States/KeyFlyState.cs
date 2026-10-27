using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class KeyFlyState : KeyState
    {
        private float elapsed;
        private Vector3 start;
        public override void Enter(Key key) { elapsed = 0f; start = key.transform.position; }
        public override void Tick(Key key, float dt)
        {
            elapsed += dt;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / key.FlightDuration);
            Vector3 target = key.Target.LockPosition;
            key.transform.position = AnimationManager.Fly(start, target, t, Mathf.Max(.5f, Vector3.Distance(start, target) * .18f));
            key.transform.localScale = Vector3.Lerp(key.RestScale, key.RestScale * .35f, t);
            key.transform.rotation = key.RestRotation * Quaternion.Euler(0f, t * 180f, 0f);
            if (elapsed < key.FlightDuration) return;
            float remainder = elapsed - key.FlightDuration;
            key.ChangeState(key.Unlock);
            key.Unlock.Tick(key, remainder);
        }
    }
}
