using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

// Every way of leaving About removes the snow and the hat at once, and drops a read still in flight.
public sealed class HelpAboutSnowStopTests
{
    public enum Leave
    {
        KeyboardShortcuts,
        ShowTips,
        Close,
        Escape,
        Minimize,
        Hide,
        MinimizeOwner,
    }

    [AvaloniaTheory]
    [InlineData(Leave.KeyboardShortcuts, false)]
    [InlineData(Leave.ShowTips, false)]
    [InlineData(Leave.Close, false)]
    [InlineData(Leave.Escape, false)]
    [InlineData(Leave.Minimize, false)]
    [InlineData(Leave.Hide, false)]
    [InlineData(Leave.MinimizeOwner, false)]
    [InlineData(Leave.KeyboardShortcuts, true)]
    [InlineData(Leave.Close, true)]
    [InlineData(Leave.Minimize, true)]
    public void LeavingMidSnow_RemovesTheLayerAndTheHatAtOnce(Leave leave, bool still)
    {
        using var owner = new TestUiScope(new Window { Width = 800, Height = 700 });
        using var scene = new HelpAboutSnowScene(
            still ? MotionPreference.Reduce : MotionPreference.Allow, owner: owner.Window);
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(2));
        Assert.NotNull(scene.Layer);
        Assert.NotNull(scene.Hat);

        Do(leave, scene, owner.Window!);

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, scene.Clock.TimerCount);

        // The frame already asked for arrives, finds no layer, and asks for no other.
        if (!still) scene.Frame(TimeSpan.FromMilliseconds(16));

        Assert.Equal(0, scene.PendingFrames);
        scene.Clock.Advance(TimeSpan.FromSeconds(20));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(scene.Layer);

        if (leave != Leave.KeyboardShortcuts) return;

        scene.SelectTab(1);

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, scene.PendingFrames);
    }

    [AvaloniaTheory]
    [InlineData(Leave.KeyboardShortcuts)]
    [InlineData(Leave.Close)]
    [InlineData(Leave.Minimize)]
    [InlineData(Leave.Hide)]
    [InlineData(Leave.MinimizeOwner)]
    public void AReadAnsweredAfterLeaving_IsDropped(Leave leave)
    {
        using var owner = new TestUiScope(new Window { Width = 800, Height = 700 });
        using var scene = new HelpAboutSnowScene(delayRead: true, owner: owner.Window);
        scene.ClickLogo();
        Assert.NotNull(scene.PendingRead);

        Do(leave, scene, owner.Window!);
        scene.AnswerRead(MotionPreference.Allow);
        ComeBack(leave, scene, owner.Window!);

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
        Assert.Equal(0, scene.PendingFrames);
        Assert.Equal(0, scene.Clock.TimerCount);

        if (leave == Leave.Close) return;

        // A fresh gesture is a fresh read, and its answer starts a fall.
        scene.ClickLogo();
        scene.AnswerRead(MotionPreference.Allow);

        Assert.NotNull(scene.Layer);
        Assert.Equal(2, scene.MotionReads);
        Assert.Equal(1, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void AStaleAnswerAfterAFreshGesture_IsStillDropped()
    {
        using var scene = new HelpAboutSnowScene(delayRead: true);
        scene.ClickLogo();
        var stale = scene.PendingRead!;
        scene.SelectTab(0);
        scene.SelectTab(1);
        scene.ClickLogo();

        stale.SetResult(MotionPreference.Reduce);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(scene.Layer);
        Assert.Equal(0, scene.Clock.TimerCount);

        scene.ClickLogo();
        Assert.Equal(2, scene.MotionReads);

        scene.AnswerRead(MotionPreference.Allow);

        Assert.False(scene.Layer!.IsStill);
        Assert.Equal(1, scene.PendingFrames);
    }

    [AvaloniaFact]
    public void ShownAgainUnderAnotherOwner_OnlyThatOwnerStopsTheSnow()
    {
        using var first = new TestUiScope(new Window { Width = 800, Height = 700 });
        using var second = new TestUiScope(new Window { Width = 800, Height = 700 });
        using var scene = new HelpAboutSnowScene(owner: first.Window);
        scene.Dialog.Hide();
        // test-teardown-policy: allow - the scene's scope owns this dialog; this re-shows it after Hide.
        scene.Dialog.Show(second.Window!);
        Dispatcher.UIThread.RunJobs();
        scene.ClickLogo();
        scene.Run(TimeSpan.FromSeconds(1));

        first.Window!.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(scene.Layer);
        Assert.NotNull(scene.Hat);

        second.Window!.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();

        Assert.Null(scene.Layer);
        Assert.Null(scene.Hat);
    }

    private static void Do(Leave leave, HelpAboutSnowScene scene, Window owner)
    {
        switch (leave)
        {
            case Leave.KeyboardShortcuts:
                scene.SelectTab(0);
                break;

            case Leave.ShowTips:
                scene.Click(scene.Button("Show tips"));
                break;

            case Leave.Close:
                scene.Click(scene.Button("Close"));
                break;

            case Leave.Escape:
                scene.Dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                break;

            case Leave.Minimize:
                scene.Dialog.WindowState = WindowState.Minimized;
                break;

            case Leave.Hide:
                scene.Dialog.Hide();
                break;

            case Leave.MinimizeOwner:
                owner.WindowState = WindowState.Minimized;
                break;
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static void ComeBack(Leave leave, HelpAboutSnowScene scene, Window owner)
    {
        switch (leave)
        {
            case Leave.KeyboardShortcuts:
                scene.SelectTab(1);
                break;

            case Leave.Minimize:
                scene.Dialog.WindowState = WindowState.Normal;
                break;

            case Leave.Hide:
                // test-teardown-policy: allow - the scene's scope owns this dialog; this re-shows it after Hide.
                scene.Dialog.Show(owner);
                break;

            case Leave.MinimizeOwner:
                owner.WindowState = WindowState.Normal;
                break;
        }

        Dispatcher.UIThread.RunJobs();
    }
}
