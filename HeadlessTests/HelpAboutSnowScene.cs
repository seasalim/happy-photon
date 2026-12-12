using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Services;
using HappyPhoton.Views;

namespace HappyPhoton.Tests;

/// <summary>
/// Help &amp; About shown on its About tab with everything the snowfall reads replaced: the
/// clock, the operating system's answer, the animation frames and the random source. Nothing
/// moves until the test moves it.
/// </summary>
internal sealed class HelpAboutSnowScene : IDisposable
{
    public static readonly DateTimeOffset OffSeason = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset HintDay = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    // A fixed zone thirteen hours from UTC, so the local date never depends on where the tests run.
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone(
        "about-test", TimeSpan.FromHours(13), "about-test", "about-test");

    private readonly Queue<Action<TimeSpan>> _frames = new();
    private readonly TestUiScope _scope;
    private readonly bool _delayRead;
    private readonly MotionPreference _motion;

    public HelpAboutSnowScene(
        MotionPreference motion = MotionPreference.Allow,
        bool delayRead = false,
        DateTimeOffset? date = null,
        ThemeVariant? theme = null,
        Window? owner = null,
        bool windowFrames = false)
    {
        _motion = motion;
        _delayRead = delayRead;
        Clock = new TestTimeProvider(date ?? OffSeason, Zone);
        Dialog = new HelpAboutDialog(null, timeProvider: Clock)
        {
            Width = 680,
            Height = 680,
            SnowRandom = new Random(20261225),
            ReadMotionPreference = ReadMotion,
        };
        if (!windowFrames) Dialog.RequestSnowFrame = _frames.Enqueue;

        Dialog.FindControl<TabControl>("HelpAboutTabs")!.SelectedIndex = 1;
        _scope = new TestUiScope(Dialog, theme ?? ThemeVariant.Dark, owner);
        Dispatcher.UIThread.RunJobs();
    }

    public TestTimeProvider Clock { get; }

    public HelpAboutDialog Dialog { get; }

    public int MotionReads { get; private set; }

    public bool ReadThrows { get; set; }

    public int PendingFrames => _frames.Count;

    public TaskCompletionSource<MotionPreference>? PendingRead { get; private set; }

    public Panel SnowHost => Dialog.FindControl<Panel>("AboutSnowHost")!;

    public Panel LogoHost => Dialog.FindControl<Panel>("AboutLogoHost")!;

    public SnowLayer? Layer => SnowHost.Children.OfType<SnowLayer>().SingleOrDefault();

    public SantaHat? Hat => LogoHost.Children.OfType<SantaHat>().SingleOrDefault();

    /// <summary>Real pointer presses on the middle of the logo, <paramref name="gap"/> apart.</summary>
    public void ClickLogo(int times = 3, TimeSpan? gap = null)
    {
        for (var press = 0; press < times; press++)
        {
            if (press > 0) Clock.Advance(gap ?? TimeSpan.FromMilliseconds(300));

            Click(LogoHost);
        }
    }

    /// <summary>A real pointer click on the middle of a control, scrolled into view first.</summary>
    public void Click(Control control)
    {
        control.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        var point = control.TranslatePoint(
            new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Dialog)!.Value;
        Dialog.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        Dialog.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    public void SpaceDown() => Dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

    public void SpaceUp() => Dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

    /// <summary>Lets a delayed read answer, as the operating system would later.</summary>
    public void AnswerRead(MotionPreference preference)
    {
        var read = PendingRead!;
        PendingRead = null;
        read.SetResult(preference);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Moves the clock on, then delivers the one animation frame the dialog asked for.</summary>
    public void Frame(TimeSpan sinceLast)
    {
        Clock.Advance(sinceLast);
        _frames.Dequeue()(TimeSpan.Zero);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Delivers frames <paramref name="step"/> apart until <paramref name="total"/> has passed or
    /// the fall ends.
    /// </summary>
    public void Run(TimeSpan total, TimeSpan? step = null)
    {
        var each = step ?? TimeSpan.FromMilliseconds(50);

        for (var passed = TimeSpan.Zero; passed < total && PendingFrames > 0; passed += each)
        {
            Frame(each);
        }
    }

    public void SelectTab(int index)
    {
        Dialog.FindControl<TabControl>("HelpAboutTabs")!.SelectedIndex = index;
        Dispatcher.UIThread.RunJobs();
    }

    public Button Button(string content) =>
        Dialog.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content));

    public void Dispose() => _scope.Dispose();

    private Task<MotionPreference> ReadMotion()
    {
        MotionReads++;
        if (ReadThrows) throw new InvalidOperationException("The setting could not be read.");

        if (!_delayRead) return Task.FromResult(_motion);

        PendingRead = new TaskCompletionSource<MotionPreference>();

        return PendingRead.Task;
    }
}
