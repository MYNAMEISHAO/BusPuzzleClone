using UnityEngine;

namespace BusPuzzle3D.Editor
{
    // Editor-only. Palette transforms are computed once per conversion.
    internal sealed class ImagePaletteMatcher
    {
        private readonly int[] ids;
        private readonly Vector3[] labs;
        private readonly ImageImportOptions options;
        internal int Count => ids.Length;
        internal int Id(int index) => ids[index];

        internal ImagePaletteMatcher(GlobalColorConfig palette, ImageImportOptions settings)
        {
            options = settings;
            ids = new int[palette.Colors.Count];
            labs = new Vector3[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = palette.Colors[i].colorIndex;
                labs[i] = ToOklab(palette.Colors[i].displayColor.linear);
            }
        }

        internal int Match(Color srgb) => MatchLinear(srgb.linear);

        internal int MatchLinear(Color linear)
        {
            float gain = Mathf.Pow(2f, options.exposure);
            Vector3 value = ToOklab(new Color(Mathf.Clamp01(linear.r * gain),
                Mathf.Clamp01(linear.g * gain), Mathf.Clamp01(linear.b * gain), 1f));
            value.x = Mathf.Clamp01((value.x - .5f) * options.contrast + .5f);
            value.y *= options.saturation;
            value.z *= options.saturation;
            float best = float.PositiveInfinity;
            int nearest = 0;
            for (int i = 0; i < labs.Length; i++)
            {
                float distance = (value - labs[i]).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        // Public-domain transform: https://bottosson.github.io/posts/oklab/
        internal static Vector3 ToOklab(Color c)
        {
            float l = Mathf.Pow(Mathf.Max(0f, .4122214708f*c.r + .5363325363f*c.g + .0514459929f*c.b), 1f/3f);
            float m = Mathf.Pow(Mathf.Max(0f, .2119034982f*c.r + .6806995451f*c.g + .1073969566f*c.b), 1f/3f);
            float s = Mathf.Pow(Mathf.Max(0f, .0883024619f*c.r + .2817188376f*c.g + .6299787005f*c.b), 1f/3f);
            return new Vector3(.2104542553f*l + .7936177850f*m - .0040720468f*s,
                1.9779984951f*l - 2.4285922050f*m + .4505937099f*s,
                .0259040371f*l + .7827717662f*m - .8086757660f*s);
        }
    }
}
