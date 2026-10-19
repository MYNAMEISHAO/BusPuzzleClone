using UnityEngine;

namespace BusPuzzle3D
{
    // Driven by HumanVisual through the existing update manager; no extra Update component.
    internal sealed class HumanBakedAnimationPlayer
    {
        private HumanBakedAnimation library;
        private HumanAnimationProfile profile;
        private MeshFilter filter;
        private Mesh displayed;
        private HumanAnimationBehavior behavior;
        private bool hasBehavior;
        private HumanAnimationProfile.Binding binding;
        private HumanBakedAnimation.Clip clip, transitionClip;
        private float time, transitionTime, transitionSpeed;

        public bool Bind(HumanBakedAnimation data, HumanAnimationProfile settings, MeshFilter target)
        {
            Reset();
            if (target == null || settings == null || !settings.ValidateFor(data, out _)) return false;
            library = data;
            profile = settings;
            filter = target;
            return true;
        }

        public void Reset()
        {
            hasBehavior = false;
            clip = transitionClip = null;
            binding = null;
            displayed = null;
            time = transitionTime = 0f;
            library = null;
            profile = null;
            filter = null;
        }

        public void SetBehavior(HumanAnimationBehavior next)
        {
            if (profile == null || (hasBehavior && behavior == next)) return;
            var nextBinding = profile.GetBinding(next);
            var nextClip = library.GetClip(nextBinding.Clip);
            var transition = hasBehavior ? profile.GetTransition(behavior, next) : null;
            // Reusing the same loop (Run -> normal Boarding) preserves the phase.
            bool preserveTime = transition == null && transitionClip == null && clip == nextClip && binding != null && binding.Playback == nextBinding.Playback;
            transitionClip = transition == null ? null : library.GetClip(transition.Clip);
            transitionSpeed = transition == null ? 1f : Mathf.Max(.01f, transition.Speed);
            transitionTime = 0f;
            if (!preserveTime) time = 0f;
            binding = nextBinding;
            clip = nextClip;
            behavior = next;
            hasBehavior = true;
            Tick(0f, 1f, 0f);
        }

        public void Tick(float dt, float movementRate, float boardingProgress)
        {
            if (!hasBehavior || filter == null || clip == null) return;
            dt = Mathf.Max(0f, dt);
            if (transitionClip != null)
            {
                float needed = Mathf.Max(0f, transitionClip.Duration - transitionTime) / transitionSpeed;
                float consumed = Mathf.Min(dt, needed);
                transitionTime += consumed * transitionSpeed;
                dt -= consumed;
                if (consumed < needed)
                {
                    Show(transitionClip.Frames[transitionClip.FrameAt(transitionTime / transitionClip.Duration)]);
                    return;
                }
                transitionClip = null;
                time = 0f;
            }

            float normalized;
            bool loop = binding.Playback == HumanAnimationPlayback.Loop;
            switch (binding.Playback)
            {
                case HumanAnimationPlayback.HoldPose: normalized = binding.Pose; break;
                case HumanAnimationPlayback.BoardingProgress: normalized = boardingProgress; break;
                default:
                    float rate = Mathf.Max(.01f, binding.Speed) * (binding.FollowMovementSpeed ? Mathf.Max(0f, movementRate) : 1f);
                    time += dt * rate;
                    time = loop ? Mathf.Repeat(time, clip.Duration) : Mathf.Min(time, clip.Duration);
                    normalized = time / clip.Duration;
                    break;
            }
            Show(clip.Frames[clip.FrameAt(normalized, loop)]);
        }

        private void Show(Mesh mesh)
        {
            if (displayed == mesh) return;
            filter.sharedMesh = mesh;
            displayed = mesh;
        }
    }
}
