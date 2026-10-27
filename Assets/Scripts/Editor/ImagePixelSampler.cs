using System;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    internal static class ImagePixelSampler
    {
        internal static int[] EmptyMap(int size)
        {
            var map = new int[size * size];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            return map;
        }

        internal static int[] Convert(Color32[] pixels, int sw, int sh, int width, int height,
            int size, float threshold, ImagePaletteMatcher palette, ImageSampling sampling)
        {
            var output = EmptyMap(size);
            var votes = new float[palette.Count];
            int ox = (size - width) / 2, oy = (size - height) / 2;
            // Stratified samples bound conversion time even for large source images.
            int nx = sampling == ImageSampling.Nearest ? 1 : Mathf.Clamp(Mathf.CeilToInt((float)sw / width), 1, 8);
            int ny = sampling == ImageSampling.Nearest ? 1 : Mathf.Clamp(Mathf.CeilToInt((float)sh / height), 1, 8);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Array.Clear(votes, 0, votes.Length);
                float alpha = 0f;
                Color sum = new Color(0, 0, 0, 0);
                for (int sy = 0; sy < ny; sy++)
                for (int sx = 0; sx < nx; sx++)
                {
                    int px = Mathf.Min(sw - 1, Mathf.FloorToInt((x + (sx + .5f) / nx) * sw / width));
                    int py = Mathf.Min(sh - 1, Mathf.FloorToInt((y + (sy + .5f) / ny) * sh / height));
                    Color c = pixels[py * sw + px];
                    if (c.a <= 0f) continue;
                    alpha += c.a;
                    Color linear = c.linear;
                    sum += linear * c.a;
                    if (sampling != ImageSampling.Average) votes[palette.MatchLinear(linear)] += c.a;
                }
                // Transparent RGB must not darken or tint the visible pixels.
                if (alpha <= 0f || alpha / (nx * ny) <= threshold) continue;
                int chosen;
                if (sampling == ImageSampling.Average) chosen = palette.MatchLinear(sum / alpha);
                else
                {
                    chosen = palette.MatchLinear(sum / alpha);
                    for (int i = 0; i < votes.Length; i++) if (votes[i] > votes[chosen]) chosen = i;
                }
                output[(y + oy) * size + x + ox] = palette.Id(chosen);
            }
            return output;
        }
    }
}
