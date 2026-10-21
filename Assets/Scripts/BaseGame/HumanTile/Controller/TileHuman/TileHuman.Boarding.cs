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
            boardingStart = transform.position;
            boardingScale = transform.localScale;

            boardingAnticipationDuration = humanVisual != null
                ? humanVisual.GetAnticipationDuration(PlayBoardingJump)
                : 0f;

            Vector3 flatDelta = magnet.Destination - boardingStart;
            flatDelta.y = 0f;
            float flightDistance = flatDelta.magnitude;

            float minDuration = Mathf.Max(.05f, minimumFlightDuration);
            float maxDuration = Mathf.Max(minDuration, maximumFlightDuration);

            // Tốc độ lúc bắt đầu boarding càng cao thì thời gian bay càng ngắn.
            boardingFlightDuration = Mathf.Clamp(
                flightDistance / Mathf.Max(.1f, flightEntrySpeed),
                minDuration,
                maxDuration);

            boardingDuration = boardingAnticipationDuration + boardingFlightDuration;

            boardingHeight = height;
            boardingStartSlope = flightDistance > .0001f
                ? entrySpeed * boardingFlightDuration / flightDistance
                : 0f;

            boardingElapsed = 0f;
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
            boardingElapsed += deltaTime;
            float duration = Mathf.Max(.01f, boardingDuration);
            float t = Mathf.Clamp01(boardingElapsed / duration);
            float flight = BoardingJumpProgress;
            float blend = Mathf.SmoothStep(0f, 1f, flight);
            // Mọi Human nhún tại chỗ trước khi bắt đầu bay.
            Vector3 position = Vector3.Lerp(boardingStart, boardingMagnet.Destination, BoardingTravelBlend(flight, boardingStartSlope));
            position.y = Mathf.Lerp(boardingStart.y, boardingMagnet.Destination.y, blend);
            float height = Mathf.Sin(flight * Mathf.PI) * boardingHeight;
            transform.position = t >= 1f ? boardingMagnet.Destination : position + Vector3.up * height;
            transform.localScale = boardingScale * Mathf.Lerp(1f, Mathf.Clamp(minBoardingScale, .01f, 1f), blend);
            humanVisual?.UpdateBoardingShadow();
            if (t < 1f) return;
            CompleteBoarding();
        }

        private static float BoardingTravelBlend(float t, float startSlope)
        {
            // Match initial horizontal speed, finish at t=1, and never overshoot the target.
            if (startSlope > 3f) return 1f - Mathf.Pow(1f - t, startSlope);
            return Mathf.Clamp01(t * t * (3f - 2f * t) + Mathf.Max(0f, startSlope) * t * (1f - t) * (1f - t));
        }

    }
}
