using System;

namespace BusPuzzle3D
{
    public partial class TileHuman
    {
        public bool IsRevealJump => CurrentState == JumpState && JumpState.IsRevealJump;
        internal float JumpAnimationProgress => CurrentState == JumpState
            ? (JumpState.IsRevealJump ? JumpState.RevealProgress : JumpState.FlightProgress) : 0f;

        internal bool BeginRevealJump(float height, float duration, int turns,
            Action<TileHuman> onPeak, Action<TileHuman> onLanded)
        {
            if (!JumpState.TryPrepareReveal(this, height, duration, turns, onPeak, onLanded)) return false;
            ChangeState(JumpState);
            return IsRevealJump;
        }

        internal void EnterRevealJumpBody()
        {
            SetIdleLayer();
            movement?.Stop();
            humanVisual?.BeginBoardingShadow();
        }

        internal void ExitRevealJumpBody() => humanVisual?.ResetBoardingShadow();
    }
}
