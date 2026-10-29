using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class KeyUnlockState : KeyState
    {
        private enum Phase { Align, Insert, Wait, Turn, Burst }
        private Phase phase;
        private float elapsed, progress;
        private Quaternion entryRotation, insertionRotation;
        private ParticleSystem smoke, chains;
        private EffectManager effects;
        private bool chainsStarted;
        public override void Enter(Key key)
        {
            effects = EffectManager.Instance;
            phase = Phase.Insert; elapsed = progress = 0f; chainsStarted = false;
            entryRotation = key.transform.rotation;
            insertionRotation = Quaternion.Inverse(key.Hole.rotation) * key.GetInsertionRotation();
        }
        public override void Tick(Key key, float dt)
        {
            if (key.Hole == null) { key.Cancel(); return; }
            elapsed += dt;
            switch (phase)
            {
                case Phase.Align:
                    progress = Mathf.SmoothStep(0, 1, elapsed / key.insertAlignDuration);
                    RefreshPose(key);
                    if (elapsed >= key.insertAlignDuration) Next(Phase.Insert);
                    break;
                case Phase.Insert:
                    progress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, key.insertDuration));
                    RefreshPose(key);
                    if (elapsed >= key.insertDuration)
                    {
                        key.Target.Visual?.PlayLockBounce();
                        Next(Phase.Wait);
                    }
                    break;
                case Phase.Wait:
                    RefreshPose(key);
                    if (elapsed >= key.waitBeforeTurn) Next(Phase.Turn);
                    break;
                case Phase.Turn:
                    progress = Mathf.SmoothStep(0, 1, elapsed / key.turnDuration);
                    RefreshPose(key);
                    if (elapsed >= key.turnDuration) BeginBurst(key);
                    break;
                case Phase.Burst:
                    if (!chainsStarted && elapsed >= key.chainBurstDelay)
                    {
                        chainsStarted = true;
                        chains = effects.SpawnEffect(GlobalPrefabConfig.Instance.LockChainBurstPrefab, key.Hole, false, holdUntilReleased: true);
                        key.Target.Visual?.PlayLockBounce();
                    }
                    if (chainsStarted && (smoke == null || !smoke.IsAlive(true))) key.Finish();
                    break;
            }
        }
        public void RefreshPose(Key key)
        {
            if (phase == Phase.Burst) return;
            Transform hole = key.Hole;
            Quaternion rotation = hole.rotation * insertionRotation;
            float height = -key.insertDepth;
            if (phase == Phase.Align)
            {
                height = key.approachHeight;
                rotation = Quaternion.Slerp(entryRotation, rotation, progress);
            }
            else if (phase == Phase.Insert) height = Mathf.Lerp(key.approachHeight, -key.insertDepth, progress);
            else if (phase == Phase.Turn) rotation = Quaternion.AngleAxis(key.turnDegrees * progress, hole.up) * rotation;
            key.PlaceTip(hole.position + hole.up * height, rotation);
        }
        private void BeginBurst(Key key)
        {
            Next(Phase.Burst);
            key.Show(false);
            smoke = effects.SpawnEffect(GlobalPrefabConfig.Instance.LockSmokeBurstPrefab, key.Hole, false, holdUntilReleased: true);
            key.Target.HideLockForExplosion();
        }
        private void Next(Phase next) { phase = next; elapsed = progress = 0f; }
        public override void Exit(Key key)
        {
            if (effects != null)
            {
                effects.StopEffect(smoke, true);
                // Successful unlock leaves the longer-lived fragments to finish naturally.
                if (key.Complete) effects.ReleaseEffect(chains);
                else effects.StopEffect(chains, true);
            }
            effects = null;
            smoke = chains = null;
        }
    }
}
