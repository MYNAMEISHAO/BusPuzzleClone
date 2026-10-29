using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Car
    {
        [Header("Hidden Color")]
        [SerializeField, Min(0f)] private float colorRevealDuration = .65f;
        [SerializeField] private Color hiddenPaintColor = new Color(.42f, .42f, .42f, 1f);

        private CarHiddenColorVisual hiddenColorVisual;
        private bool colorHidden;
        private bool revealingColor;
        private float colorRevealElapsed;

        private void InitializeHiddenColor(bool hidden)
        {
            colorHidden = hidden;
            number?.SetVisible(!IsLocked);
            number?.SetHidden(hidden);
            if (!hidden) return;
            if (hiddenColorVisual == null) hiddenColorVisual = new CarHiddenColorVisual();
            hiddenColorVisual.Hide(transform, colorChanged, hiddenPaintColor);
        }

        public void SetFirstRow(bool first, bool instantReveal = false)
        {
            isFirstRow = first;
            number?.SetFirstRow(first);
            if (!first || IsLocked) return;
            RevealHiddenColor(instantReveal);
        }

        private void RevealHiddenColor(bool instantReveal)
        {
            if (!colorHidden) return;
            colorHidden = false;
            number?.SetHidden(false);
            number?.SetVisible(true);
            number?.UpdateNumber(Remaining);
            colorRevealElapsed = 0f;
            revealingColor = true;
            if (instantReveal || colorRevealDuration <= 0f) ResetHiddenColor();
        }

        internal void TickHiddenColor(float deltaTime)
        {
            if (!revealingColor) return;
            colorRevealElapsed += deltaTime;
            float progress = Mathf.Clamp01(colorRevealElapsed / Mathf.Max(.001f, colorRevealDuration));
            hiddenColorVisual?.SetProgress(progress);
            if (progress >= 1f) ResetHiddenColor();
        }

        private void ResetHiddenColor()
        {
            revealingColor = false;
            colorHidden = false;
            colorRevealElapsed = 0f;
            hiddenColorVisual?.Restore();
            number?.SetHidden(false);
            number?.SetVisible(true);
        }
    }
}
