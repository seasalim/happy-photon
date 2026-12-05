using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.ViewModels;
using Xunit;

namespace HappyPhoton.Tests;

// The headless settle sequences, one per distinct order of dispatcher drains,
// layout passes, render ticks and frame captures. Each keeps its copies' exact steps.
internal static class HeadlessSettle
{
    // Drain, lay out, drain.
    public static void Layout(TopLevel root)
    {
        Dispatcher.UIThread.RunJobs();
        root.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    // Drain, lay out, drain, then render one frame that must exist.
    public static void LayoutThenFrame(Window window)
    {
        Layout(window);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
    }

    // Drain and lay out around one rendered frame, so layout reacts to what rendering changed.
    public static void FrameBetweenLayouts(Window window, bool assertFrame)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        if (assertFrame) Assert.NotNull(frame);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    // Drain, tick the render timer, drain: no layout pass.
    public static void RenderTick()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    // Pumps until the control's centre hit-tests to the control or a descendant.
    public static void Hit(Window window, Control control, string what) => ShowcaseTestHelper.Settle(() =>
    {
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        var target = window.InputHitTest(center) as Visual;
        return ReferenceEquals(target, control) || target?.GetVisualAncestors().Contains(control) == true;
    }, $"{control.Name} {what}");

    // Advances the injected clock past the debounce, then awaits the preview and history commit it started.
    public static async Task DebounceAsync(MainWindowViewModel vm, TestTimeProvider clock)
    {
        clock.Advance(TimeSpan.FromMilliseconds(200));
        if (vm.PendingPreviewDebounceTask is { } debounce) await debounce;
        if (vm.PendingHistoryCommitTask is { } pending) await pending;
    }
}
