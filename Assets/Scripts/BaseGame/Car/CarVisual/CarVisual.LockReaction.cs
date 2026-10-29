using UnityEngine;
using BusPuzzle3D;
public partial class CarVisual
{
    private Transform lockMount;
    public Transform LockMount
    {
        get
        {
            if (lockMount != null) return lockMount;
            lockMount = carAnimator != null ? carAnimator.transform.Find("Bus_V001/MicroBus4") : null;
            return lockMount != null ? lockMount : (carAnimator != null ? carAnimator.transform : transform);
        }
    }
    public void PlayLockBounce()
    {
        if (!CanAnimate()) return;

        // Phát lại từ đầu, kể cả nhịp nhún trước chưa kết thúc.
        carAnimator.Play(GlobalStringConfig.ANIM_BOUNCE_HASH, 0, 0f);
    }
}
