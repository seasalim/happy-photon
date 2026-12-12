using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using HappyPhoton.Services;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// The seasonal hint, the gesture, and what the dialog holds before it.
public sealed class HelpAboutSnowTests
{
    // The scene's clock is thirteen hours ahead of UTC: each pair of rows is the last minute of
    // one local day and the first minute of the next.
    [AvaloniaTheory]
    [InlineData("2026-06-15T12:00:00Z", false)]
    [InlineData("2026-12-19T10:59:00Z", false)]
    [InlineData("2026-12-19T11:00:00Z", true)]
    [InlineData("2027-01-01T10:59:00Z", true)]
    [InlineData("2027-01-01T11:00:00Z", false)]
    public void Hint_ShowsOnHintDaysOnly(string date, bool expected)
    {
        using var scene = new HelpAboutSnowScene(date: DateTimeOffset.Parse(date));

        Assert.Equal(expected, Hint(scene).IsEffectivelyVisible);
        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
    }

    [AvaloniaFact]
    public async Task Hint_IsDecorationAndLeavesTheVersionAlone()
    {
        using var scene = new HelpAboutSnowScene(date: HelpAboutSnowScene.HintDay);
        var hint = Hint(scene);
        var version = scene.Dialog.FindControl<TextBlock>("VersionText")!;
        var peer = ControlAutomationPeer.CreatePeerForElement(hint);

        Assert.Equal(new Avalonia.Size(12, 12), hint.Bounds.Size);
        Assert.False(hint.Focusable);
        Assert.False(hint.IsHitTestVisible);
        Assert.Null(ToolTip.GetTip(hint));
        Assert.False(peer.IsControlElement());
        Assert.False(peer.IsContentElement());
        Assert.Equal("Application version", AutomationProperties.GetName(version));
        Assert.Equal($"Version · {AppBuildInfo.Identity.FriendlyVersion}", version.Text);

        var feedback = scene.Dialog.FindControl<TextBlock>("CopyFeedbackText")!;
        scene.Click(scene.Button("Copy version info"));
        await TestWaits.UntilAsync(() => !string.IsNullOrEmpty(feedback.Text));

        Assert.Equal("Version info copied.", feedback.Text);
        Assert.Equal(AppBuildInfo.Identity.SupportText, await scene.Dialog.Clipboard!.TryGetTextAsync());
        Assert.Null(scene.Layer);
    }

    [AvaloniaFact]
    public void BeforeTheGesture_TheDialogHoldsNothingForTheSnow()
    {
        using var scene = new HelpAboutSnowScene(date: HelpAboutSnowScene.HintDay);

        scene.ClickLogo(times: 2);

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, scene.PendingFrames);
        Assert.Equal(0, scene.Clock.TimerCount);
        Assert.Equal(0, scene.MotionReads);
    }

    [AvaloniaFact]
    public void ThreeQuickPresses_StartOneFall()
    {
        using var scene = new HelpAboutSnowScene();

        scene.ClickLogo();

        Assert.NotNull(scene.Layer);
        Assert.False(scene.Layer.IsStill);
        Assert.Equal(1, scene.MotionReads);
        Assert.Equal(1, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void ASlowThirdPress_StartsTheCountAgain()
    {
        using var scene = new HelpAboutSnowScene();

        scene.ClickLogo(times: 2);
        scene.Clock.Advance(TimeSpan.FromMilliseconds(1001));
        scene.ClickLogo(times: 2);

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.MotionReads);

        scene.Clock.Advance(TimeSpan.FromMilliseconds(1000));
        scene.ClickLogo(times: 1);

        Assert.NotNull(scene.Layer);
    }

    [AvaloniaFact]
    public void ThreeSpacePressesOnTheFocusedAboutHeader_StartOneFall()
    {
        using var scene = new HelpAboutSnowScene();
        var about = scene.Dialog.FindControl<TabItem>("AboutTab")!;
        Assert.True(about.Focus());

        for (var press = 0; press < 3; press++)
        {
            scene.SpaceDown();
            scene.SpaceUp();
            scene.Clock.Advance(TimeSpan.FromMilliseconds(300));
        }

        Assert.NotNull(scene.Layer);
        Assert.Equal(1, scene.MotionReads);
        Assert.True(about.IsSelected);
    }

    [AvaloniaFact]
    public void AHeldSpace_IsOnePress()
    {
        using var scene = new HelpAboutSnowScene();
        Assert.True(scene.Dialog.FindControl<TabItem>("AboutTab")!.Focus());

        // A held key arrives as repeated key-downs with no key-up between them.
        for (var repeat = 0; repeat < 6; repeat++)
        {
            scene.SpaceDown();
        }

        scene.SpaceUp();

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.MotionReads);
    }

    [AvaloniaFact]
    public void AHeldSpaceThatFindsTheHeaderAgain_IsStillOnePress()
    {
        using var scene = new HelpAboutSnowScene();
        var header = scene.Dialog.FindControl<TabItem>("AboutTab")!;
        var elsewhere = scene.Button("Copy version info");
        Assert.True(header.Focus());

        // Focus leaves and comes back while the key stays down: every return brings a repeat.
        for (var visit = 0; visit < 4; visit++)
        {
            scene.SpaceDown();
            Assert.True(elsewhere.Focus());
            Assert.True(header.Focus());
        }

        scene.SpaceDown();
        scene.SpaceUp();

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.MotionReads);
    }

    [AvaloniaFact]
    public void FocusLeavingTheHeaderBetweenLogoPresses_LosesNone()
    {
        using var scene = new HelpAboutSnowScene();
        var header = scene.Dialog.FindControl<TabItem>("AboutTab")!;
        Assert.True(header.Focus());
        scene.ClickLogo(times: 2);
        Assert.True(header.IsFocused);

        Assert.True(scene.Button("Copy version info").Focus());
        scene.Clock.Advance(TimeSpan.FromMilliseconds(300));
        scene.ClickLogo(times: 1);

        Assert.NotNull(scene.Layer);
        Assert.Equal(1, scene.MotionReads);
    }

    [AvaloniaFact]
    public void AHeldSpace_DoesNotCompleteTwoLogoPresses()
    {
        using var scene = new HelpAboutSnowScene();
        var header = scene.Dialog.FindControl<TabItem>("AboutTab")!;
        Assert.True(header.Focus());
        scene.SpaceDown();
        scene.Clock.Advance(TimeSpan.FromMilliseconds(1001));
        scene.ClickLogo(times: 2);

        Assert.True(scene.Button("Copy version info").Focus());
        Assert.True(header.Focus());
        scene.Clock.Advance(TimeSpan.FromMilliseconds(300));
        scene.SpaceDown();

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.MotionReads);
    }

    [AvaloniaFact]
    public void SpaceElsewhere_IsNotAPress()
    {
        using var scene = new HelpAboutSnowScene();
        Assert.True(scene.Button("Copy version info").Focus());

        for (var press = 0; press < 3; press++)
        {
            scene.SpaceDown();
            scene.SpaceUp();
        }

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.MotionReads);
    }

    [AvaloniaFact]
    public void GesturesDuringAFallOrAPendingRead_DoNothing()
    {
        using var scene = new HelpAboutSnowScene(delayRead: true);

        scene.ClickLogo();
        scene.ClickLogo();

        Assert.Equal(1, scene.MotionReads);
        Assert.Null(scene.Layer);

        scene.AnswerRead(MotionPreference.Allow);
        var layer = scene.Layer;
        scene.Frame(TimeSpan.FromMilliseconds(16));
        scene.ClickLogo();

        Assert.Same(layer, scene.Layer);
        Assert.Equal(1, scene.MotionReads);
        Assert.Equal(1, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void AfterTheEnd_AGestureStartsANewFall()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        var first = scene.Layer;
        scene.Run(TimeSpan.FromSeconds(16));
        Assert.Null(scene.Layer);

        scene.ClickLogo();

        Assert.NotNull(scene.Layer);
        Assert.NotSame(first, scene.Layer);
        Assert.Equal(2, scene.MotionReads);
    }

    [AvaloniaFact]
    public void Logo_KeepsItsNameAndIsNoTabStop()
    {
        using var scene = new HelpAboutSnowScene();
        var logo = scene.Dialog.FindControl<Image>("AboutLogo")!;

        Assert.Equal("Happy Photon icon", AutomationProperties.GetName(logo));
        Assert.False(logo.Focusable);
        Assert.False(scene.LogoHost.Focusable);
        Assert.Null(scene.LogoHost.Cursor);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HintFlakesAndHat_UseThemeBrushes(bool middleGray)
    {
        var theme = middleGray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark;
        using var scene = new HelpAboutSnowScene(date: HelpAboutSnowScene.HintDay, theme: theme);
        scene.ClickLogo();
        scene.Frame(TimeSpan.FromMilliseconds(16));
        Dispatcher.UIThread.RunJobs();
        var primary = ThemeResourceTests.Brush("TextPrimary", theme);

        Assert.Equal(ThemeResourceTests.Brush("TextMuted", theme).Color, ColorOf(Hint(scene).Stroke));
        Assert.Equal(primary.Color, ColorOf(scene.Layer!.Foreground));
        Assert.Equal(primary.Color, ColorOf(scene.Hat!.Foreground));
        Assert.Equal(ThemeResourceTests.Resource<Color>("SeasonalHatColor", theme), scene.Hat.ConeColor);
        Assert.Equal(Color.Parse("#d32f2f"), scene.Hat.ConeColor);
    }

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Path Hint(HelpAboutSnowScene scene) => scene.Dialog.FindControl<Path>("SeasonalHintIcon")!;
}
