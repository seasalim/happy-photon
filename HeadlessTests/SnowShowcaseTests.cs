using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using HappyPhoton.Services;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// The About tab's seasonal states in both themes: the hint, a frame four seconds into the
// fall, and the reduced-motion still, the last two with the hat on the logo.
public sealed class SnowShowcaseTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hint(bool middleGray)
    {
        using var scene = Scene(middleGray, MotionPreference.Allow, HelpAboutSnowScene.HintDay);

        Assert.Null(scene.Layer);
        Capture(scene, "snow-hint", middleGray);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fall(bool middleGray)
    {
        using var scene = Scene(middleGray, MotionPreference.Allow, HelpAboutSnowScene.OffSeason);
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(4));

        Assert.True(scene.Layer!.FlakeCount >= 15);
        Assert.NotNull(scene.Hat);
        Capture(scene, "snow-fall", middleGray);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Still(bool middleGray)
    {
        using var scene = Scene(middleGray, MotionPreference.Reduce, HelpAboutSnowScene.OffSeason);
        scene.ClickLogo();

        Assert.True(scene.Layer!.IsStill);
        Assert.NotNull(scene.Hat);
        Capture(scene, "snow-still", middleGray);
    }

    private static HelpAboutSnowScene Scene(bool middleGray, MotionPreference motion, DateTimeOffset date) =>
        new(motion, date: date, theme: middleGray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark);

    private static void Capture(HelpAboutSnowScene scene, string name, bool middleGray) =>
        ShowcaseTestHelper.CaptureShot(
            scene.Dialog, $"{name}-{(middleGray ? "midgray" : "dark")}.png", new PixelSize(680, 680));
}
