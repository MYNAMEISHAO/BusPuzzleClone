namespace BusPuzzle3D.Editor
{
    public enum ImageSampling { Dominant, Average, Nearest }

    public struct ImageImportOptions
    {
        public ImageSampling sampling;
        public float saturation, contrast, exposure;
        public static ImageImportOptions Default => new ImageImportOptions
        {
            sampling = ImageSampling.Dominant, saturation = 1f, contrast = 1f, exposure = 0f
        };
    }
}
