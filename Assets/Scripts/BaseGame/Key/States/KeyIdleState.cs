using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class KeyIdleState : KeyState
    {
        private float phase;
        public override void Enter(Key key)
        {
            phase = 0f;
            key.Show(true);
            key.transform.SetPositionAndRotation(key.RestPosition, key.RestRotation);
            key.transform.localScale = key.RestScale;
        }
        public override void Tick(Key key, float dt)
        {
            key.transform.position = key.RestPosition + Vector3.up *
                AnimationManager.Floating(ref phase, dt, key.floatHeight, key.floatPeriod);
        }
    }
}
