using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        public bool BeginBoarding(CarMagnet magnet)
        {
#if ENABLE_PROFILER
            using var profileScope = BoardBeginMarker.Auto();
#endif
            if (!isActiveAndEnabled || HasBoarded || IsBoarding)
                return false;

            if (CurrentState != RunState)
                return false;

            if (magnet == null || !magnet.isActiveAndEnabled)
                return false;

            if (TargetCar == null ||
                magnet.Owner != TargetCar ||
                !TargetCar.IsParked ||
                !TargetCar.HasReservation(this))
                return false;

            if (!IsWithinBoardingRange(magnet))
                return false;

            if (movement == null) return false;
            JumpState.Prepare(this, magnet);
            ChangeState(JumpState);
            return true;
        }

        internal HumanBoardingMotion BuildJumpMotion(CarMagnet magnet, out bool finalJump)
        {
            float entrySpeed = BoardingEntrySpeed;
            float flightEntrySpeed = entrySpeed;
            float height = Mathf.Lerp(Mathf.Max(0f, slowJumpHeight),
                Mathf.Max(0f, Mathf.Max(slowJumpHeight, fastJumpHeight)), BoardingSpeedBlend);
            finalJump = TargetCar.IsLastToStartBoarding(this);
            if (finalJump)
            {
                entrySpeed = 0f;
                height = Mathf.Max(0f, slowJumpHeight);
            }
            float anticipation = humanVisual != null ? humanVisual.GetAnticipationDuration(finalJump) : 0f;
            var motion = new HumanBoardingMotion();
            motion.Begin(transform.position, transform.localScale, magnet.Destination,
                entrySpeed, flightEntrySpeed, anticipation, height, minimumFlightDuration, maximumFlightDuration);
            return motion;
        }

        internal void EnterJumpBody(bool finalJump)
        {
            PlayBoardingJump = finalJump;
            // Preserve the existing boarding layer; colliders are disabled below.
            SetIdleLayer();
            StopMovement();
            humanVisual?.BeginBoardingShadow();

            CacheReferences();
            boardingColliders = cachedColliders;

            // Tái sử dụng bộ nhớ khi Human được lấy lại từ pool.
            if (colliderWasEnabled == null ||
                colliderWasEnabled.Length != boardingColliders.Length)
            {
                colliderWasEnabled = new bool[boardingColliders.Length];
            }

            for (int i = 0; i < boardingColliders.Length; i++)
            {
                if (boardingColliders[i] == null)
                    continue;

                colliderWasEnabled[i] = boardingColliders[i].enabled;
                boardingColliders[i].enabled = false;
            }

        }

        internal void UpdateJumpShadow() => humanVisual?.UpdateBoardingShadow();
    }
}
