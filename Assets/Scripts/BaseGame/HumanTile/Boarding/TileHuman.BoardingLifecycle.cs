using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        private bool HasValidBoardingReservation => TargetCar != null
            && TargetCar.isActiveAndEnabled && TargetCar.IsParked && TargetCar.HasReservation(this);

        internal bool CanContinueBoarding(CarMagnet magnet) => magnet != null
            && magnet.isActiveAndEnabled && magnet.Owner == TargetCar && HasValidBoardingReservation;

        internal void CompleteBoarding()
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

        internal void CancelBoarding(bool resumeMovement = true)
        {
            if (!IsBoarding) return;
            // Exit owns cleanup. A failed reservation cannot leave a half-active jump.
            ChangeState(resumeMovement && CanResumeMovement() ? (IHumanState)RunState : IdleState);
        }

        private bool CanResumeMovement() => movement != null && HasValidBoardingReservation;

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
