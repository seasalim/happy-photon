using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace HappyPhoton.Views;

/// <summary>
/// The Help &amp; About snowfall: one control that draws every flake from one shared geometry.
/// A flake's place is a function of the time since it entered, so a late frame never leaves
/// one behind schedule. The owner advances it on animation frames; nothing here keeps time.
/// </summary>
public sealed class SnowLayer : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<SnowLayer, IBrush?>(nameof(Foreground));

    internal static readonly TimeSpan EntryDuration = TimeSpan.FromSeconds(7.5);
    internal static readonly TimeSpan MaximumLifetime = TimeSpan.FromSeconds(15);
    internal const int MaximumFlakes = 40;
    internal const int StillFlakes = 25;

    private const double GeometrySize = 24;
    private const double EntryInterval = 0.18;
    private const double LongestFrameStep = 0.05;
    private const double StrokePixels = 1.2;

    private readonly Random _random;
    private readonly List<Flake> _flakes = [];
    private double _elapsed;
    private double _entryCredit = EntryInterval;
    private bool _entered;

    static SnowLayer()
    {
        AffectsRender<SnowLayer>(ForegroundProperty);
    }

    internal SnowLayer(Random random, bool still)
    {
        _random = random;
        IsStill = still;
        IsHitTestVisible = false;
        ClipToBounds = true;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        Bind(ForegroundProperty, this.GetResourceObservable("TextPrimary"));

        for (var index = 0; still && index < StillFlakes; index++)
        {
            _flakes.Add(NewFlake(_random.NextDouble(), 0) with { Fall = _random.NextDouble() });
        }
    }

    /// <summary>The six-armed flake in a 24-unit box, shared by every flake and the seasonal hint.</summary>
    public static Geometry FlakeGeometry { get; } = CreateFlakeGeometry();

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    internal bool IsStill { get; }

    internal int FlakeCount => _flakes.Count;

    /// <summary>True when part of a flake lies inside this control's bounds on both axes.</summary>
    internal bool ShowsFlake => Placements().Any(flake =>
        flake.Center.X + flake.Size / 2 > 0 && flake.Center.X - flake.Size / 2 < Bounds.Width &&
        flake.Center.Y + flake.Size / 2 > 0 && flake.Center.Y - flake.Size / 2 < Bounds.Height);

    /// <summary>
    /// Moves the fall to <paramref name="elapsed"/> since it started. Returns false once it has
    /// ended, with no flake left; the first call at or after the maximum lifetime always ends it.
    /// </summary>
    internal bool Advance(TimeSpan elapsed)
    {
        var now = elapsed.TotalSeconds;
        var step = Math.Min(LongestFrameStep, now - _elapsed);
        _elapsed = now;

        if (elapsed < EntryDuration) AddEnteringFlakes(now, step);

        _flakes.RemoveAll(flake => now - flake.Entered >= flake.Crossing);
        InvalidateVisual();

        return elapsed < MaximumLifetime && (elapsed < EntryDuration || _flakes.Count > 0);
    }

    /// <summary>Where each flake is drawn now: its centre in this control's coordinates, and its size.</summary>
    internal IReadOnlyList<(Point Center, double Size)> Placements() =>
        [.. _flakes.Select(flake => (Center(flake), flake.Size))];

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush) return;

        foreach (var flake in _flakes)
        {
            var scale = flake.Size / GeometrySize;
            var center = Center(flake);
            var transform = Matrix.CreateTranslation(-GeometrySize / 2, -GeometrySize / 2)
                * Matrix.CreateRotation(flake.Turn + flake.Spin * (_elapsed - flake.Entered))
                * Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation(center.X, center.Y);

            // The pen is in the flake's own units, so every size gets the same stroke on screen.
            var pen = new Pen(brush, StrokePixels / scale, lineCap: PenLineCap.Square);

            using (context.PushTransform(transform))
            using (context.PushOpacity(flake.Opacity))
            {
                context.DrawGeometry(null, pen, FlakeGeometry);
            }
        }
    }

    // One flake at most per frame, and a long gap between frames earns no more than a short one.
    private void AddEnteringFlakes(double now, double step)
    {
        _entryCredit = Math.Min(_entryCredit + step, EntryInterval);
        if (_entryCredit < EntryInterval || _flakes.Count >= MaximumFlakes) return;

        _entryCredit = 0;
        _flakes.Add(_entered ? NewFlake(_random.NextDouble(), now) : FirstFlake(now));
        _entered = true;
    }

    // The first flake starts one flake-size inside the top edge and clear of both sides, so
    // the frame that starts the fall already shows a whole flake.
    private Flake FirstFlake(double now)
    {
        var flake = NewFlake(0.15 + _random.NextDouble() * 0.7, now);
        var lead = 2 * flake.Size / (Bounds.Height + 2 * flake.Size);

        return flake with { Entered = now - flake.Crossing * lead };
    }

    private Flake NewFlake(double column, double now)
    {
        var size = 5 + _random.NextDouble() * 7;
        var weight = (size - 5) / 7;

        // Larger flakes fall faster; every crossing takes four to seven seconds at any height.
        return new Flake(
            Column: column,
            Entered: now,
            Size: size,
            Crossing: 7 - weight * 3,
            Sway: 6 + _random.NextDouble() * 10,
            SwayRate: 0.4 + _random.NextDouble() * 0.5,
            SwayPhase: _random.NextDouble() * Math.Tau,
            Turn: _random.NextDouble() * Math.Tau,
            Spin: (_random.NextDouble() - 0.5) * 0.6,
            Opacity: 0.35 + weight * 0.5,
            Fall: 0);
    }

    private Point Center(Flake flake)
    {
        if (IsStill) return new Point(flake.Column * Bounds.Width, flake.Fall * Bounds.Height);

        var progress = (_elapsed - flake.Entered) / flake.Crossing;
        var sway = Math.Sin(_elapsed * flake.SwayRate * Math.Tau + flake.SwayPhase) * flake.Sway;

        return new Point(
            flake.Column * Bounds.Width + sway,
            -flake.Size + progress * (Bounds.Height + 2 * flake.Size));
    }

    private static Geometry CreateFlakeGeometry()
    {
        var geometry = new StreamGeometry();
        var middle = new Point(GeometrySize / 2, GeometrySize / 2);

        using (var context = geometry.Open())
        {
            for (var arm = 0; arm < 6; arm++)
            {
                var turn = Matrix.CreateTranslation(-middle.X, -middle.Y)
                    * Matrix.CreateRotation(arm * Math.PI / 3)
                    * Matrix.CreateTranslation(middle.X, middle.Y);

                context.BeginFigure(middle.Transform(turn), false);
                context.LineTo(new Point(12, 2.5).Transform(turn));
                context.EndFigure(false);
                context.BeginFigure(new Point(9.6, 3.9).Transform(turn), false);
                context.LineTo(new Point(12, 6.2).Transform(turn));
                context.LineTo(new Point(14.4, 3.9).Transform(turn));
                context.EndFigure(false);
            }
        }

        return geometry;
    }

    private readonly record struct Flake(
        double Column,
        double Entered,
        double Size,
        double Crossing,
        double Sway,
        double SwayRate,
        double SwayPhase,
        double Turn,
        double Spin,
        double Opacity,
        double Fall);
}
