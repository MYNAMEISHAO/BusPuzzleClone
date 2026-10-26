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
            return CurrentState != null && CurrentState.TryBeginBoarding(this, magnet);
        }

        internal float GetJumpAnticipation(bool finalJump)
            => humanVisual != null ? humanVisual.GetAnticipationDuration(finalJump) : 0f;

        internal void EnterJumpBody(bool finalJump)
        {
            PlayBoardingJump = finalJump;
            // Preserve the existing boarding layer; colliders are disabled below.
            SetIdleLayer();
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
