using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        internal void FinishBoarding()
        {
#if ENABLE_PROFILER
            using var profileScope = BoardCompleteMarker.Auto();
#endif
            HasBoarded = true;
            ChangeState(null); // JumpState.Exit restores the body without rewinding a successful jump.
            if (owner != null)
            {
                owner.OnBoarded(this);
            }
            TargetCar = null;
            if (movement != null)
            {
                movement.Shutdown();
            }
            SimplePool.DeSpawn(gameObject);
            if (Level.Instance != null)
            {
                Level.Instance.TriggerDispatchCheck();
            }
        }

        internal void RestoreBoardingBody(Vector3 startScale)
        {
            PlayBoardingJump = false;
            humanVisual?.ResetBoardingSquash();
            humanVisual?.ResetBoardingShadow();
            if (boardingColliders == null) return;
            transform.localScale = startScale;
            for (int i = 0; i < boardingColliders.Length; i++)
            {
                if (boardingColliders[i] == null) continue;
                boardingColliders[i].enabled = colliderWasEnabled[i];
            }
            boardingColliders = null;
        }

    }
}
