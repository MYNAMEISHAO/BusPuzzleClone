using System;
using UnityEngine;

namespace BusPuzzle3D
{
    public enum HumanAnimationBehavior { Idle, Run, Boarding, FinalBoarding }
    public enum HumanAnimationPlayback { HoldPose, Loop, Once, BoardingProgress }

    [CreateAssetMenu(menuName = "Bus Puzzle/Human Animation Profile")]
    public sealed class HumanAnimationProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Binding
        {
            public AnimationClip Clip;
            public HumanAnimationPlayback Playback;
            [Min(.01f)] public float Speed = 1f;
            public bool FollowMovementSpeed;
            [Range(0f, 1f)] public float Pose;
        }

        [Serializable]
        public sealed class Transition
        {
            public HumanAnimationBehavior From;
            public HumanAnimationBehavior To;
            public AnimationClip Clip;
            [Min(.01f)] public float Speed = 1f;
        }

        public Binding Idle = new Binding { Playback = HumanAnimationPlayback.HoldPose };
        public Binding Run = new Binding { Playback = HumanAnimationPlayback.Loop, FollowMovementSpeed = true };
        public Binding Boarding = new Binding { Playback = HumanAnimationPlayback.Loop };
        public Binding FinalBoarding = new Binding { Playback = HumanAnimationPlayback.BoardingProgress };
        public Transition[] Transitions = Array.Empty<Transition>();

        public Binding GetBinding(HumanAnimationBehavior behavior)
        {
            switch (behavior)
            {
                case HumanAnimationBehavior.Idle: return Idle;
                case HumanAnimationBehavior.Run: return Run;
                case HumanAnimationBehavior.Boarding: return Boarding;
                default: return FinalBoarding;
            }
        }

        public Transition GetTransition(HumanAnimationBehavior from, HumanAnimationBehavior to)
        {
            if (Transitions != null)
                foreach (var transition in Transitions)
                    if (transition != null && transition.From == from && transition.To == to) return transition;
            return null;
        }

        public bool ValidateFor(HumanBakedAnimation data, out string error)
        {
            if (data == null || !data.IsValid) { error = "Missing or invalid baked data. Bake again."; return false; }
            for (int i = 0; i < 4; i++)
            {
                var behavior = (HumanAnimationBehavior)i;
                var binding = GetBinding(behavior);
                if (binding == null || data.GetClip(binding.Clip) == null) { error = "Missing baked clip for " + behavior; return false; }
            }
            if (Transitions != null)
            {
                for (int i = 0; i < Transitions.Length; i++)
                {
                    var transition = Transitions[i];
                    if (transition == null || transition.From == transition.To || data.GetClip(transition.Clip) == null) { error = "Invalid transition at index " + i; return false; }
                    for (int j = 0; j < i; j++)
                        if (Transitions[j].From == transition.From && Transitions[j].To == transition.To) { error = "Duplicate transition at index " + i; return false; }
                }
            }
            error = null;
            return true;
        }
    }
}
