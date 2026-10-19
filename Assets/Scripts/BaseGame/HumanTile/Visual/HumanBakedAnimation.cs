using System;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanBakedAnimation : ScriptableObject
    {
        [Serializable]
        public sealed class Clip
        {
            public float Duration = 1f;
            // All clips include both endpoints, so the profile can choose Loop or Once.
            public Mesh[] Frames;
            public bool IsValid => Duration > 0f && Frames != null && Frames.Length > 0;

            public int FrameAt(float normalizedTime, bool loop = false)
            {
                if (!IsValid) return -1;
                if (Frames.Length == 1) return 0;
                if (loop) return Mathf.Min(Frames.Length - 2, Mathf.FloorToInt(Mathf.Repeat(normalizedTime, 1f) * (Frames.Length - 1)));
                return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(normalizedTime) * (Frames.Length - 1) + .00001f), 0, Frames.Length - 1);
            }
        }

        [Serializable]
        public sealed class Entry
        {
            public string Name;
            public AnimationClip SourceClip;
            public Clip Animation;
        }

        public Entry[] Animations = Array.Empty<Entry>();
        public int SampleRate = 30;
        [TextArea] public string Source;
        public bool IsValid
        {
            get
            {
                if (Animations == null || Animations.Length == 0) return false;
                foreach (var entry in Animations)
                    if (entry == null || entry.SourceClip == null || entry.Animation == null || !entry.Animation.IsValid) return false;
                return true;
            }
        }

        // Called on behavior changes, never for every animation frame.
        public Clip GetClip(AnimationClip source)
        {
            if (source == null || Animations == null) return null;
            foreach (var entry in Animations)
                if (entry != null && entry.SourceClip == source && entry.Animation != null && entry.Animation.IsValid) return entry.Animation;
            return null;
        }
    }
}
