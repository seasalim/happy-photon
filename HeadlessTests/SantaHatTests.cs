using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// Where the hat's drawing falls on the icon, measured on the hat drawn alone at one pixel per
// icon unit (the icon is a 256-unit box; its face is a circle of radius 70 about the middle).
public sealed class SantaHatTests
{
    private const int Box = 256;
    private const int Margin = 16;
    private static readonly Point FaceCenter = new(128, 128);

    [AvaloniaFact]
    public void Hat_StaysInsideTheLogoBox()
    {
        var drawn = DrawAlone();

        for (var y = 0; y < Box + 2 * Margin; y++)
        {
            for (var x = 0; x < Box + 2 * Margin; x++)
            {
                var inside = x >= Margin && x < Margin + Box && y >= Margin && y < Margin + Box;
                if (inside) continue;

                Assert.True(drawn[y, x].A == 0, $"The hat draws outside the box at {x - Margin},{y - Margin}.");
            }
        }
    }

    [AvaloniaFact]
    public void Hat_IsClearOfTheEyesTheSmileAndTheSparkle()
    {
        var drawn = DrawAlone();
        var features = new List<Point>();

        // Both eyes, two units outside their outlines.
        foreach (var eye in new[] { new Point(103, 116), new Point(153, 116) })
        {
            features.AddRange(Around(eye, 10, 13));
        }

        // The smile's ends and lowest point, and the sparkle two units beyond its four points.
        features.AddRange([new Point(94, 143), new Point(128, 163), new Point(162, 143)]);
        features.AddRange(Around(new Point(188, 64), 23, 23));
        features.Add(new Point(188, 64));

        Assert.All(features, point => Assert.True(At(drawn, point).A == 0, $"The hat covers {point}."));
    }

    // Each shape is there in its own brush: one point well inside each, where no other shape reaches.
    [AvaloniaFact]
    public void Hat_DrawsTheConeTheBrimAndThePompom()
    {
        var drawn = DrawAlone();
        var cone = ThemeResourceTests.Resource<Color>("SeasonalHatColor", ThemeVariant.Dark);
        var primary = ThemeResourceTests.Brush("TextPrimary", ThemeVariant.Dark).Color;

        Assert.NotEqual(cone, primary);
        Assert.Equal(cone, At(drawn, new Point(95, 33)));
        Assert.Equal(primary, At(drawn, new Point(106, 69)));
        Assert.Equal(primary, At(drawn, new Point(28, 59)));
    }

    // The head must not show beside the hat: the rim of the face is under it all the way
    // from above the left end of the brim to above its right end.
    [AvaloniaFact]
    public void Hat_CoversTheRimOfTheFaceFromOneEndOfTheBrimToTheOther()
    {
        var drawn = DrawAlone();

        for (var fromTop = -58; fromTop <= 20; fromTop += 2)
        {
            var turn = fromTop * Math.PI / 180;
            var rim = FaceCenter + new Vector(Math.Sin(turn), -Math.Cos(turn)) * 69;

            Assert.True(At(drawn, rim).A == 255, $"The face shows {fromTop} degrees from its top, at {rim}.");
        }
    }

    private static IEnumerable<Point> Around(Point center, double radiusX, double radiusY) =>
        Enumerable.Range(0, 24).Select(step => step * Math.PI / 12).Select(turn =>
            new Point(center.X + Math.Cos(turn) * radiusX, center.Y + Math.Sin(turn) * radiusY));

    private static Color At(Color[,] drawn, Point onTheIcon) =>
        drawn[(int)onTheIcon.Y + Margin, (int)onTheIcon.X + Margin];

    // Every pixel of the hat drawn alone, with a margin around the icon's box.
    private static Color[,] DrawAlone()
    {
        var hat = new SantaHat { Width = Box, Height = Box };
        var window = new Window { Width = 320, Height = 320, Content = hat };
        using var scope = new TestUiScope(window, ThemeVariant.Dark);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new Size(Box, Box), hat.Bounds.Size);

        var side = Box + 2 * Margin;
        using var bitmap = new RenderTargetBitmap(new PixelSize(side, side));
        using (var context = bitmap.CreateDrawingContext())
        using (context.PushTransform(Matrix.CreateTranslation(Margin, Margin)))
        {
            hat.Render(context);
        }

        var pixels = new byte[side * side * 4];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            var all = new PixelRect(0, 0, side, side);
            bitmap.CopyPixels(all, handle.AddrOfPinnedObject(), pixels.Length, side * 4);
        }
        finally
        {
            handle.Free();
        }

        var red = bitmap.Format == PixelFormat.Rgba8888 ? 0 : 2;
        var drawn = new Color[side, side];
        for (var index = 0; index < side * side; index++)
        {
            var at = index * 4;
            var color = new Color(pixels[at + 3], pixels[at + red], pixels[at + 1], pixels[at + 2 - red]);
            drawn[index / side, index % side] = color;
        }

        return drawn;
    }
}
