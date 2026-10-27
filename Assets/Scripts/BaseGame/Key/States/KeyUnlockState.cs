using UnityEngine;
namespace BusPuzzle3D
{
    // Retains the existing lock opening. Key insertion animation can be added here later.
    public sealed class KeyUnlockState : KeyState
    {
        private float elapsed;
        public override void Enter(Key key) { elapsed = 0f; key.Show(false); }
        public override void Tick(Key key, float dt)
        {
            elapsed += dt;
            float progress = Mathf.Clamp01(elapsed / key.UnlockDuration);
            key.Target.AnimateUnlock(progress);
            if (progress >= 1f) key.Finish();
        }
    }
}
