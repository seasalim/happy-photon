using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using HappyPhoton.Services;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// The fall itself, on the test clock: where it draws, how long it lasts, and the still version.
public sealed class HelpAboutSnowFallTests
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(50);

    [AvaloniaFact]
    public async Task Fall_CoversTheAboutViewportAndTakesNoInput()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(3));
        var layer = scene.Layer!;
        var tabs = scene.Dialog.FindControl<TabControl>("HelpAboutTabs")!;
        var peer = ControlAutomationPeer.CreatePeerForElement(layer);

        Assert.Equal(scene.SnowHost.Bounds.Size, layer.Bounds.Size);
        Assert.True(layer.TranslatePoint(default, tabs)!.Value.Y > 0, "The layer starts below the tab strip.");
        Assert.True(layer.ClipToBounds);
        Assert.False(layer.IsHitTestVisible);
        Assert.False(peer.IsControlElement());
        Assert.False(peer.IsContentElement());
        Assert.True(layer.FlakeCount > 5);

        var feedback = scene.Dialog.FindControl<TextBlock>("CopyFeedbackText")!;
        scene.Click(scene.Button("Copy version info"));
        await TestWaits.UntilAsync(() => !string.IsNullOrEmpty(feedback.Text));

        Assert.Equal("Version info copied.", feedback.Text);
        Assert.Same(layer, scene.Layer);
        Assert.Equal(scene.SnowHost.Bounds.Size, layer.Bounds.Size);
        Assert.Equal(new Point(), layer.TranslatePoint(default, scene.SnowHost)!.Value);
    }

    [AvaloniaFact]
    public void Fall_AddsFlakesForSevenAndAHalfSecondsAndIsGoneByFifteen()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        var layer = scene.Layer!;
        var elapsed = TimeSpan.Zero;
        var seen = new HashSet<double>();
        var lastEntry = TimeSpan.Zero;

        while (scene.Layer != null && elapsed < SnowLayer.MaximumLifetime)
        {
            scene.Frame(Step);
            elapsed += Step;
            Assert.InRange(layer.FlakeCount, 0, SnowLayer.MaximumFlakes);
            Assert.All(layer.Placements(), flake =>
            {
                Assert.InRange(flake.Size, 5, 12);
                Assert.InRange(flake.Center.Y, -flake.Size, layer.Bounds.Height + flake.Size);
            });

            if (layer.Placements().Count(flake => seen.Add(flake.Size)) > 0) lastEntry = elapsed;
        }

        Assert.True(seen.Count > 25, $"Only {seen.Count} flakes fell.");
        Assert.True(lastEntry < SnowLayer.EntryDuration, $"A flake entered at {lastEntry}.");
        Assert.True(lastEntry > TimeSpan.FromSeconds(7), $"The last flake entered at {lastEntry}.");
        Assert.Null(scene.Layer);
        Assert.Equal(0, layer.FlakeCount);
        Assert.Equal(0, scene.PendingFrames);
        Assert.Equal(0, scene.Clock.TimerCount);
        Assert.Null(scene.Hat);
    }

    [AvaloniaFact]
    public void ATwoSecondFrameGap_LeavesEveryFlakeOnSchedule()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(3));
        var layer = scene.Layer!;
        var before = layer.Placements().ToDictionary(flake => flake.Size, flake => flake.Center.Y);

        scene.Frame(TimeSpan.FromSeconds(2));

        var after = layer.Placements();
        Assert.InRange(after.Count, 1, before.Count + 1);
        Assert.All(after, flake => Assert.InRange(flake.Center.Y, -flake.Size, layer.Bounds.Height + flake.Size));
        var kept = after.Where(flake => before.ContainsKey(flake.Size)).ToArray();
        Assert.NotEmpty(kept);
        Assert.All(kept, flake =>
        {
            // Two seconds of a crossing that takes seven seconds at 5 px down to four at 12 px.
            var crossing = 7 - (flake.Size - 5) / 7 * 3;
            var expected = 2 / crossing * (layer.Bounds.Height + 2 * flake.Size);

            Assert.Equal(expected, flake.Center.Y - before[flake.Size], 6);
        });

        scene.Run(TimeSpan.FromSeconds(10));

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void AFrameGapAcrossFifteenSeconds_EndsOnTheNextFrame()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(7));
        var layer = scene.Layer!;
        Assert.True(layer.FlakeCount > 0);
        Assert.NotNull(scene.Hat);

        scene.Frame(TimeSpan.FromSeconds(9));

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, layer.FlakeCount);
        Assert.Equal(0, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void ResizingMidFall_KeepsTheFlakesInsideTheNewViewportAtTheirSize()
    {
        using var scene = new HelpAboutSnowScene();
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(4));
        var layer = scene.Layer!;
        var sizes = layer.Placements().Select(flake => flake.Size).ToArray();
        var wide = layer.Bounds.Size;

        scene.Dialog.Width = 520;
        scene.Dialog.Height = 460;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(scene.SnowHost.Bounds.Size, layer.Bounds.Size);
        Assert.True(layer.Bounds.Width < wide.Width && layer.Bounds.Height < wide.Height);
        Assert.Equal(sizes, layer.Placements().Select(flake => flake.Size));
        AssertInside(layer);

        scene.Frame(Step);

        AssertInside(layer);
    }

    [AvaloniaFact]
    public void ReducedMotion_ShowsStillFlakesAndTheHatForTenSeconds()
    {
        using var scene = new HelpAboutSnowScene(MotionPreference.Reduce);

        scene.ClickLogo();

        var layer = scene.Layer!;
        var placed = layer.Placements();
        Assert.True(layer.IsStill);
        Assert.Equal(SnowLayer.StillFlakes, layer.FlakeCount);
        Assert.NotNull(scene.Hat);
        Assert.Equal(0, scene.PendingFrames);
        Assert.Equal(1, scene.Clock.TimerCount);
        AssertInside(layer);

        scene.Clock.Advance(TimeSpan.FromMilliseconds(9999));
        Dispatcher.UIThread.RunJobs();

        Assert.Same(layer, scene.Layer);
        Assert.Equal(placed, layer.Placements());
        Assert.Equal(0, scene.PendingFrames);

        scene.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Dispatcher.UIThread.RunJobs();

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, scene.Clock.TimerCount);
        Assert.Equal(0, scene.PendingFrames);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUnreadableSetting_GetsTheNormalFall(bool readThrows)
    {
        using var scene = new HelpAboutSnowScene(MotionPreference.Unknown);
        scene.ReadThrows = readThrows;

        scene.ClickLogo();

        Assert.False(scene.Layer!.IsStill);
        Assert.Equal(1, scene.PendingFrames);
        Assert.Equal(0, scene.Clock.TimerCount);
    }

    [AvaloniaFact]
    public void Hat_ArrivesWithTheFirstFlakeAndSitsInsideTheLogo()
    {
        using var scene = new HelpAboutSnowScene(delayRead: true);
        var logo = scene.Dialog.FindControl<Image>("AboutLogo")!;
        var logoBounds = logo.Bounds;
        var logoPlace = logo.TranslatePoint(default, scene.Dialog);
        scene.ClickLogo();

        Assert.Null(scene.Hat);

        scene.AnswerRead(MotionPreference.Allow);

        Assert.NotNull(scene.Layer);
        Assert.Null(scene.Hat);

        scene.Frame(TimeSpan.FromMilliseconds(16));

        var hat = scene.Hat!;
        var first = Assert.Single(scene.Layer.Placements());
        Assert.InRange(first.Center.Y, first.Size / 2, scene.Layer.Bounds.Height);
        Assert.InRange(first.Center.X, first.Size / 2, scene.Layer.Bounds.Width - first.Size / 2);
        Assert.Equal(new Rect(0, 0, 64, 64), hat.Bounds);
        Assert.False(hat.IsHitTestVisible);
        Assert.False(ControlAutomationPeer.CreatePeerForElement(hat).IsControlElement());
        Assert.False(ControlAutomationPeer.CreatePeerForElement(hat).IsContentElement());
        Assert.Equal(logoBounds, logo.Bounds);
        Assert.Equal(logoPlace, logo.TranslatePoint(default, scene.Dialog));
        Assert.Equal("Happy Photon icon", AutomationProperties.GetName(logo));
    }

    [AvaloniaFact]
    public void TheWindowsOwnFrames_DriveTheFallToItsEnd()
    {
        using var scene = new HelpAboutSnowScene(windowFrames: true);
        scene.ClickLogo();

        ShowcaseTestHelper.Settle(() => scene.Hat != null, "The first flake and the hat");
        scene.Clock.Advance(SnowLayer.MaximumLifetime);
        ShowcaseTestHelper.Settle(() => scene.Layer == null, "The end of the fall");

        Assert.Null(scene.Hat);
    }

    private static void AssertInside(SnowLayer layer) =>
        Assert.All(layer.Placements(), flake =>
        {
            // A flake sways at most 16 px either side of its column.
            Assert.InRange(flake.Center.X, -16, layer.Bounds.Width + 16);
            Assert.InRange(flake.Center.Y, -flake.Size, layer.Bounds.Height + flake.Size);
        });
}
