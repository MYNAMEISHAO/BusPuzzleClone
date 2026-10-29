using UnityEngine;
using TW.Utility.DesignPattern;

namespace BusPuzzle3D
{
    public partial class Car
    {
        private Lock lockVisual;
        public bool IsLocked { get; private set; }
        public bool IsUnlocking { get; private set; }
        internal Transform KeyHole => lockVisual != null ? lockVisual.KeyHole : null;
        internal void HideLockForExplosion() => lockVisual?.Show(false);
        internal void PlayLockBrake()
        {
            if (IsLocked && !IsUnlocking) lockVisual?.PlayBrake();
        }

        private void InitializeLock(CarSpecialType type)
        {
            IsLocked = type == CarSpecialType.Locked;
            IsUnlocking = false;
            ReleaseLock();
        }

        private void ShowLock()
        {
            if (!IsLocked) return;
            Lock prefab = GlobalPrefabConfig.Instance.LockPrefab;
            if (prefab == null) throw new System.InvalidOperationException("Assign Lock Prefab in GlobalPrefabConfig.");
            lockVisual = Application.isPlaying
                ? SimplePool.Spawn(prefab, LinkAnchorPosition, transform)
                : Instantiate(prefab, LinkAnchorPosition, prefab.transform.rotation, transform);
            lockVisual.transform.localRotation = prefab.transform.localRotation;
            lockVisual.Initialize(this);
        }

        internal bool BeginUnlock()
        {
            if (KeyHole == null) return false;
            if (!IsLocked || IsUnlocking || !isActiveAndEnabled || !IsParked) return false;
            IsUnlocking = true;
            return true;
        }

        internal void CancelUnlock()
        {
            IsUnlocking = false;
            lockVisual?.SetProgress(0f);
            lockVisual?.Show(true);
        }

        internal void CompleteUnlock()
        {
            if (!IsLocked || !IsUnlocking) return;
            IsLocked = IsUnlocking = false;
            ReleaseLock();
            RevealHiddenColor(false);
        }

        private void ReleaseLock()
        {
            if (lockVisual == null) return;
            var instance = lockVisual;
            lockVisual = null;
            if (Application.isPlaying) SimplePool.DeSpawn(instance.gameObject);
            else DestroyImmediate(instance.gameObject);
        }

        private void ResetLock()
        {
            IsLocked = IsUnlocking = false;
            ReleaseLock();
        }
    }
}
