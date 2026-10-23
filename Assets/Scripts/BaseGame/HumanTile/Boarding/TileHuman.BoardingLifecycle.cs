using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        private bool HasValidBoardingReservation => TargetCar != null
            && TargetCar.isActiveAndEnabled && TargetCar.IsParked && TargetCar.HasReservation(this);

        private bool CanContinueBoarding() => boardingMagnet != null
            && boardingMagnet.isActiveAndEnabled && HasValidBoardingReservation;

        private void CompleteBoarding()
        {
#if ENABLE_PROFILER
            using var profileScope = BoardCompleteMarker.Auto();
#endif
            Car car = TargetCar;
            if (!car.TryBoard(this))
            {
                CancelBoarding();
                return;
            }
            HasBoarded = true;
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            owner?.UpdateNavigation(this);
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

        private void CancelBoarding(bool resumeMovement = true)
        {
            bool wasBoarding = IsBoarding;
            if (wasBoarding)
            {
                transform.position = boardingMotion.StartPosition;
            }
            IsBoarding = false;
            boardingMagnet = null;
            RestoreBoardingBody();
            if (!wasBoarding) return;
            if (resumeMovement && CanResumeMovement()) ChangeState(RunState);
            else owner?.UpdateNavigation(this);
            HumanUpdateManager.Refresh(this);
            humanVisual?.WakeUpdates();
        }

        private bool CanResumeMovement() => movement != null && HasValidBoardingReservation;

        private void RestoreBoardingBody()
        {
            PlayBoardingJump = false;
            humanVisual?.ResetBoardingSquash();
            humanVisual?.ResetBoardingShadow();
            if (boardingColliders == null) return;
            transform.localScale = boardingMotion.StartScale;
            for (int i = 0; i < boardingColliders.Length; i++)
            {
                if (boardingColliders[i] == null) continue;
                boardingColliders[i].enabled = colliderWasEnabled[i];
            }
            boardingColliders = null;
            colliderWasEnabled = null;
        }

    }
}
