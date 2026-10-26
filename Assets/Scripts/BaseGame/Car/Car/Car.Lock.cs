using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Car
    {
        private CarLockVisual lockVisual;
        public bool IsLocked { get; private set; }
        public bool IsUnlocking { get; private set; }
        internal Vector3 LockPosition => lockVisual != null ? lockVisual.Position : LinkAnchorPosition;

        private void InitializeLock(CarSpecialType type)
        {
            IsLocked = type == CarSpecialType.Locked;
            IsUnlocking = false;
            lockVisual?.Hide();
        }

        private void ShowLock()
        {
            if (!IsLocked) return;
            if (lockVisual == null) lockVisual = new CarLockVisual();
            lockVisual.Show(this);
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
            lockVisual?.Hide();
            RevealHiddenColor(false);
        }

        private void ResetLock()
        {
            IsLocked = IsUnlocking = false;
            lockVisual?.Hide();
        }
    }
}
