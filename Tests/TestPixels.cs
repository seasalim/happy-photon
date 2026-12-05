using Avalonia;
using Avalonia.Media.Imaging;

namespace HappyPhoton.Tests;

// Reads rendered pixels in headless tests.
internal static class TestPixels
{
    // The whole bitmap as tightly packed BGRA rows.
    public static unsafe byte[] CopyBgra(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        var pixels = new byte[size.Width * size.Height * 4];
        fixed (byte* p = pixels)
            bitmap.CopyPixels(new PixelRect(size), (nint)p, pixels.Length, size.Width * 4);

        return pixels;
    }

    // Draws only the visual's own Render output (no children, no layout) into a fresh
    // 96-dpi target of the given size and returns its BGRA pixels.
    public static byte[] DrawBgra(Visual visual, PixelSize size)
    {
        using var target = new RenderTargetBitmap(size, new Vector(96, 96));
        using (var context = target.CreateDrawingContext()) visual.Render(context);

        return CopyBgra(target);
    }
}
