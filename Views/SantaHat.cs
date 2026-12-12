using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace HappyPhoton.Views;

/// <summary>
/// The hat the About logo wears while the snow shows: cone, brim and pompom drawn over the
/// logo in the icon's 256-unit box. The icon files are never a second, hatted raster.
/// </summary>
public sealed class SantaHat : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<SantaHat, IBrush?>(nameof(Foreground));

    public static readonly StyledProperty<Color> ConeColorProperty =
        AvaloniaProperty.Register<SantaHat, Color>(nameof(ConeColor));

    private const double IconSize = 256;
    private static readonly Geometry Cone = Geometry.Parse(
        "M150 70C148 36 120 14 88 18C64 21 46 34 38 52C50 44 62 46 70 54C68 60 64 66 62 70Z");
    private static readonly RoundedRect Brim = new(new Rect(56, 68, 100, 24), 12);
    private static readonly Point Pompom = new(36, 54);
    private static readonly Point TiltOrigin = new(106, 80);

    static SantaHat()
    {
        AffectsRender<SantaHat>(ForegroundProperty, ConeColorProperty);
    }

    internal SantaHat()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        Bind(ForegroundProperty, this.GetResourceObservable("TextPrimary"));
        Bind(ConeColorProperty, this.GetResourceObservable("SeasonalHatColor"));
    }

    /// <summary>Brim and pompom.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public Color ConeColor
    {
        get => GetValue(ConeColorProperty);
        set => SetValue(ConeColorProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width, Bounds.Height) / IconSize;
        var tilt = Matrix.CreateTranslation(-TiltOrigin.X, -TiltOrigin.Y)
            * Matrix.CreateRotation(Matrix.ToRadians(-8))
            * Matrix.CreateTranslation(TiltOrigin.X, TiltOrigin.Y);

        using (context.PushTransform(tilt * Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(new ImmutableSolidColorBrush(ConeColor), null, Cone);
            context.DrawRectangle(Foreground, null, Brim);
            context.DrawEllipse(Foreground, null, Pompom, 13, 13);
        }
    }
}
