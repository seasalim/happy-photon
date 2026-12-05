using ImageMagick;

namespace HappyPhoton.Tests;

internal static class TestImages
{
    public static string WriteJpeg(
        string path,
        MagickColor? color = null,
        uint width = 16,
        uint height = 16) =>
        Write(path, MagickFormat.Jpeg, color, width, height);

    // A solid image in the given format; returns its path.
    public static string Write(
        string path,
        MagickFormat format,
        MagickColor? color = null,
        uint width = 16,
        uint height = 16)
    {
        using var image = new MagickImage(color ?? MagickColors.Gray, width, height);
        image.Write(path, format);

        return path;
    }
}
