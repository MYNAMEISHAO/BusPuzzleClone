using System;
using UnityEngine;
namespace BusPuzzle3D.Editor
{
    public static class ImagePaletteConverter
    {
        public static int[] Convert(Texture source, int size, bool keepAspect, float alphaThreshold,
            GlobalColorConfig palette) => Convert(source, size, keepAspect, alphaThreshold, palette, ImageImportOptions.Default);

        public static int[] Convert(Texture source, int size, bool keepAspect, float alphaThreshold,
            GlobalColorConfig palette, ImageImportOptions options)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (size < 1 || size > 64) throw new ArgumentOutOfRangeException(nameof(size));
            palette.ValidateConfig();
            int w = size, h = size;
            if (keepAspect)
            {
                float scale = (float)size / Mathf.Max(source.width, source.height);
                w = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
                h = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            }
            // Keep source detail for sampling; cap temporary memory for very large photos.
            float readScale = Mathf.Min(1f, 2048f / Mathf.Max(source.width, source.height));
            int rw = Mathf.Max(1, Mathf.RoundToInt(source.width * readScale));
            int rh = Mathf.Max(1, Mathf.RoundToInt(source.height * readScale));
            var rt = RenderTexture.GetTemporary(rw, rh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            Texture2D readback = null;
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                readback = new Texture2D(rw, rh, TextureFormat.RGBA32, false, false);
                readback.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
                var matcher = new ImagePaletteMatcher(palette, options);
                return ImagePixelSampler.Convert(readback.GetPixels32(), rw, rh, w, h, size,
                    Mathf.Clamp01(alphaThreshold), matcher, options.sampling);
            }
            finally
            {
                GL.sRGBWrite = previousSrgb;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            }
        }

        public static int[] Quantize(Color[] pixels, int width, int height, int size,
            float alphaThreshold, GlobalColorConfig palette)
        {
            if (size < 1 || size > 64 || width < 1 || height < 1 || width > size || height > size
                || pixels == null || pixels.Length != width * height) throw new ArgumentException("Invalid image buffer");
            palette.ValidateConfig();
            var matcher = new ImagePaletteMatcher(palette, ImageImportOptions.Default);
            var output = ImagePixelSampler.EmptyMap(size);
            int ox = (size - width) / 2, oy = (size - height) / 2;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color c = pixels[y * width + x];
                if (c.a > Mathf.Clamp01(alphaThreshold)) output[(y + oy) * size + x + ox] = matcher.Id(matcher.Match(c));
            }
            return output;
        }
    }
}
