using UnityEngine;
using TW.Utility.DesignPattern;

namespace BusPuzzle3D
{
    public partial class Car
    {
        private Lock lockVisual;
        public bool IsLocked { get; private set; }
        public bool IsUnlocking { get; private set; }
        internal Vector3 LockPosition => lockVisual != null ? lockVisual.Position : LinkAnchorPosition;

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
            if (!IsLocked || IsUnlocking || !isActiveAndEnabled || !IsParked) return false;
            IsUnlocking = true;
            return true;
        }

        internal void AnimateUnlock(float progress) => lockVisual?.SetProgress(progress);

        internal void CancelUnlock()
        {
            IsUnlocking = false;
            lockVisual?.SetProgress(0f);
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
