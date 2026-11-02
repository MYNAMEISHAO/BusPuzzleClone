using System;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class JumpState
    {
        private Vector3 revealStart;
        private Quaternion revealRotation;
        private float revealElapsed, revealDuration, revealHeight;
        private int revealTurns;
        private bool revealPeakReached;
        private Action<TileHuman> revealPeak, revealLanded;
        public bool IsRevealJump { get; private set; }
        internal float RevealProgress => Mathf.Clamp01(revealElapsed / Mathf.Max(.01f, revealDuration));

        internal bool TryPrepareReveal(TileHuman human, float height, float duration, int turns,
            Action<TileHuman> onPeak, Action<TileHuman> onLanded)
        {
            if (!human.isActiveAndEnabled || human.HasBoarded || human.CurrentState != human.IdleState) return false;
            revealStart = human.transform.position;
            revealRotation = human.transform.rotation;
            revealElapsed = 0f;
            revealDuration = Mathf.Max(.1f, duration);
            revealHeight = Mathf.Max(0f, height);
            revealTurns = Mathf.Max(1, turns);
            revealPeakReached = false;
            revealPeak = onPeak;
            revealLanded = onLanded;
            prepared = IsRevealJump = true;
            return true;
        }

        private void TickReveal(TileHuman human)
        {
            revealElapsed += GameSpeed.FixedDeltaTime;
            float progress = RevealProgress;
            human.transform.position = AnimationManager.Fly(revealStart, revealStart, progress, revealHeight);
            human.transform.rotation = AnimationManager.RotateWorldY(revealRotation,
                360f * revealTurns * Mathf.SmoothStep(0f, 1f, progress));
            human.UpdateJumpShadow();
            if (!revealPeakReached && progress >= .5f)
            {
                revealPeakReached = true;
                revealPeak?.Invoke(human);
            }
            if (progress < 1f) return;
            human.ChangeState(human.IdleState);
            Level.Instance?.TriggerDispatchCheck();
        }

        private void ExitReveal(TileHuman human)
        {
            human.transform.SetPositionAndRotation(revealStart, revealRotation);
            human.ExitRevealJumpBody();
            Action<TileHuman> peak = revealPeakReached ? null : revealPeak;
            Action<TileHuman> landed = revealLanded;
            prepared = IsRevealJump = false;
            revealPeak = revealLanded = null;
            peak?.Invoke(human);
            landed?.Invoke(human);
        }
    }
}
