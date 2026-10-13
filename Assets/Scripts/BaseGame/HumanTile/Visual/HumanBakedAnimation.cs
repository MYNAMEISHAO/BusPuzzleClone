using System;
using UnityEngine;

namespace BusPuzzle3D
{
    // One asset shared by every Human using the same geometry. Never cloned at runtime.
    public sealed class HumanBakedAnimation : ScriptableObject
    {
        [Serializable]
        public sealed class Clip
        {
            public float Duration = 1f;
            public bool Loop;
            public Mesh[] Frames;

            public bool IsValid => Duration > 0f && Frames != null && Frames.Length > 0;

            public int FrameAt(float normalizedTime)
            {
                if (!IsValid) return -1;
                if (Loop)
                    return Mathf.Min(Frames.Length - 1,
                        Mathf.FloorToInt(Mathf.Repeat(normalizedTime, 1f) * Frames.Length));
                // Non-looping clips include both endpoints in the bake.
                return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(normalizedTime) *
                    (Frames.Length - 1) + .00001f), 0, Frames.Length - 1);
            }
        }

        public Mesh Idle;
        public Clip Run = new Clip { Loop = true };
        public Clip Jump = new Clip();
        public int SampleRate = 30;
        [TextArea] public string Source;

        public bool IsValid => Idle != null && Run != null && Run.IsValid && Jump != null && Jump.IsValid;
    }
}
