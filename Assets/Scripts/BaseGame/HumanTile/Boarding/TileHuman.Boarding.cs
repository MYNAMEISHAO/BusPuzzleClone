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
            // Lưu tốc độ thực tế trước khi dừng movement.
            float entrySpeed = BoardingEntrySpeed;
            float flightEntrySpeed = entrySpeed;

            float height = Mathf.Lerp(
                Mathf.Max(0f, slowJumpHeight),
                Mathf.Max(0f, Mathf.Max(slowJumpHeight, fastJumpHeight)),
                BoardingSpeedBlend);

            PlayBoardingJump = TargetCar.IsLastToStartBoarding(this);

            // Human cuối vẫn dừng nhún rồi nhảy.
            if (PlayBoardingJump)
            {
                entrySpeed = 0f;
                height = Mathf.Max(0f, slowJumpHeight);
            }

            movement.Stop();

            IsBoarding = true;
            ChangeState(IdleState);

            boardingMagnet = magnet;
            float anticipation = humanVisual != null
                ? humanVisual.GetAnticipationDuration(PlayBoardingJump) : 0f;
            boardingMotion.Begin(transform.position, transform.localScale, magnet.Destination,
                entrySpeed, flightEntrySpeed, anticipation, height,
                minimumFlightDuration, maximumFlightDuration);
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

            return true;
        }

        private void TickBoarding(float deltaTime)
        {
#if ENABLE_PROFILER
            using var profileScope = BoardTickMarker.Auto();
#endif
            if (!CanContinueBoarding())
            {
                CancelBoarding();
                return;
            }
            boardingMotion.Advance(deltaTime);
            boardingMotion.Evaluate(boardingMagnet.Destination, minBoardingScale,
                out Vector3 position, out Vector3 scale);
            transform.position = position;
            transform.localScale = scale;
            humanVisual?.UpdateBoardingShadow();
            if (!boardingMotion.Complete) return;
            CompleteBoarding();
        }

    }
}
