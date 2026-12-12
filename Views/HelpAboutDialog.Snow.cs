using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using HappyPhoton.Services;

namespace HappyPhoton.Views;

// The snowfall: three quick presses on the About logo, or three separate Space presses on the
// focused About tab header, bring a short fall over this tab and a hat on the logo. Nothing
// here exists before that gesture, and every way of leaving About removes it at once.
public partial class HelpAboutDialog
{
    private static readonly TimeSpan LongestPressGap = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StillDuration = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _clock;
    private readonly PressRun _logoPresses = new();
    private readonly PressRun _spacePresses = new();
    private bool _spaceDown;
    private int _snowRequest;
    private bool _motionReadPending;
    private SnowLayer? _snow;
    private SantaHat? _hat;
    private ITimer? _stillTimer;
    private long _fallStarted;
    private Window? _watchedOwner;

    /// <summary>The operating system's reduced-motion answer, asked once per gesture.</summary>
    internal Func<Task<MotionPreference>> ReadMotionPreference { get; set; } = ReducedMotionSetting.ReadAsync;

    /// <summary>Asks for one animation frame; the window's own request when null.</summary>
    internal Action<Action<TimeSpan>>? RequestSnowFrame { get; set; }

    internal Random SnowRandom { get; set; } = Random.Shared;

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // An owned dialog goes out of sight with its owner, without a state change of its own.
        WatchOwner(Owner as Window);
    }

    protected override void OnClosed(EventArgs e)
    {
        StopSnow();
        WatchOwner(null);

        base.OnClosed(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        var minimized = change.Property == WindowStateProperty && WindowState == WindowState.Minimized;
        var hidden = change.Property == IsVisibleProperty && !IsVisible;
        if (minimized || hidden) StopSnow();

        // Showing it again may give it another owner; opening watches whichever it has then.
        if (hidden) WatchOwner(null);
    }

    private void WatchSnowGesture()
    {
        AboutTab.AddHandler(KeyDownEvent, OnAboutTabKeyDown, handledEventsToo: true);
        AboutTab.AddHandler(KeyUpEvent, OnAboutTabKeyUp, handledEventsToo: true);
        AboutTab.LostFocus += (_, _) => ForgetSpacePresses();
        HelpAboutTabs.SelectionChanged += (_, _) =>
        {
            if (!AboutTab.IsSelected) StopSnow();
        };
    }

    private void WatchOwner(Window? owner)
    {
        if (_watchedOwner != null) _watchedOwner.PropertyChanged -= OnOwnerPropertyChanged;

        _watchedOwner = owner;
        if (owner != null) owner.PropertyChanged += OnOwnerPropertyChanged;
    }

    // The key-up of a Space held while focus moves away goes elsewhere, so the Space presses so
    // far are forgotten: a held key that finds the header again counts once at most. Presses on
    // the logo are counted apart and kept.
    private void ForgetSpacePresses()
    {
        _spaceDown = false;
        _spacePresses.Reset();
    }

    private void OnOwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == WindowStateProperty && change.NewValue is WindowState.Minimized) StopSnow();
    }

    private void OnLogoPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(AboutLogoHost).Properties.IsLeftButtonPressed) CountSnowPress(_logoPresses);
    }

    private void OnAboutTabKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || !ReferenceEquals(e.Source, AboutTab) || !AboutTab.IsSelected) return;

        // A held key repeats its key-down; only the first of each press counts.
        if (_spaceDown) return;

        _spaceDown = true;
        CountSnowPress(_spacePresses);
    }

    private void OnAboutTabKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space) _spaceDown = false;
    }

    private void CountSnowPress(PressRun presses)
    {
        if (_snow != null || _motionReadPending) return;

        if (!presses.Add(_clock)) return;

        _logoPresses.Reset();
        _spacePresses.Reset();
        _ = BeginSnowAsync();
    }

    private async Task BeginSnowAsync()
    {
        var request = ++_snowRequest;
        _motionReadPending = true;
        MotionPreference preference;

        try
        {
            preference = await ReadMotionPreference();
        }
        catch (Exception)
        {
            preference = MotionPreference.Unknown;
        }

        // Leaving About, closing, minimizing or hiding moved the request on: the answer is dropped.
        if (request != _snowRequest) return;

        _motionReadPending = false;
        StartSnow(still: preference == MotionPreference.Reduce);
    }

    private void StartSnow(bool still)
    {
        var layer = new SnowLayer(SnowRandom, still);
        _snow = layer;
        AboutSnowHost.Children.Add(layer);

        if (still)
        {
            ShowHat();
            _stillTimer = _clock.CreateTimer(
                _ => Dispatcher.UIThread.Post(() => EndStill(layer)),
                null,
                StillDuration,
                Timeout.InfiniteTimeSpan);

            return;
        }

        // The first frame places its flake against the viewport's height, so lay the layer out now.
        AboutSnowHost.UpdateLayout();
        _fallStarted = _clock.GetTimestamp();
        RequestFrame(layer);
    }

    private void RequestFrame(SnowLayer layer) =>
        (RequestSnowFrame ?? RequestAnimationFrame)(_ => OnSnowFrame(layer));

    // The fall advances only here, on the dialog's animation frames; a frame that finds the
    // layer gone or ended asks for no other.
    private void OnSnowFrame(SnowLayer layer)
    {
        if (_snow != layer) return;

        if (!layer.Advance(_clock.GetElapsedTime(_fallStarted)))
        {
            StopSnow();
            return;
        }

        if (_hat == null && layer.ShowsFlake) ShowHat();

        RequestFrame(layer);
    }

    private void EndStill(SnowLayer layer)
    {
        if (_snow == layer) StopSnow();
    }

    private void ShowHat()
    {
        _hat = new SantaHat();
        AboutLogoHost.Children.Add(_hat);
    }

    /// <summary>Removes the snow and the hat at once and drops a pending read. Safe when there is neither.</summary>
    private void StopSnow()
    {
        _snowRequest++;
        _motionReadPending = false;
        _logoPresses.Reset();
        _spacePresses.Reset();
        _stillTimer?.Dispose();
        _stillTimer = null;

        if (_snow is { } layer) AboutSnowHost.Children.Remove(layer);
        if (_hat is { } hat) AboutLogoHost.Children.Remove(hat);

        _snow = null;
        _hat = null;
    }

    // Presses of one kind, each within the longest gap of the last. Logo presses and Space
    // presses are counted apart, so neither can finish the other's gesture.
    private sealed class PressRun
    {
        private int _count;
        private long _last;

        /// <summary>Counts a press now; true when it is the third of its run, which then starts over.</summary>
        public bool Add(TimeProvider clock)
        {
            var now = clock.GetTimestamp();
            if (_count > 0 && clock.GetElapsedTime(_last, now) > LongestPressGap) _count = 0;

            _last = now;
            if (++_count < 3) return false;

            _count = 0;

            return true;
        }

        public void Reset() => _count = 0;
    }
}
