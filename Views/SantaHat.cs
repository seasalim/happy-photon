using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace HappyPhoton.Views;

/// <summary>
/// The hat the About logo wears while the snow shows: cone, brim and pompom drawn over the
/// logo in the icon's 256-unit box. The icon files are never a second, hatted raster.
/// The shapes are written upright on the icon's face (a circle of radius 70 about the box's
/// middle) and tilted left about that middle: the brim spans the face where it sits, so no
/// part of the head shows beside it, and the tilt carries its right end clear of the sparkle.
/// </summary>
public sealed class SantaHat : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<SantaHat, IBrush?>(nameof(Foreground));

    public static readonly StyledProperty<Color> ConeColorProperty =
        AvaloniaProperty.Register<SantaHat, Color>(nameof(ConeColor));

    private const double IconSize = 256;
    private const double TiltDegrees = -19;
    private const double PompomRadius = 14;
    private static readonly Geometry Cone = Geometry.Parse(
        "M174 62C172 26 150 -2 116 -2C92 -2 70 8 58 26C72 22 88 28 96 42C92 48 90 56 88 62Z");
    private static readonly RoundedRect Brim = new(new Rect(70, 52, 113, 26), 13);
    private static readonly Point Pompom = new(56, 30);
    private static readonly Point FaceCenter = new(IconSize / 2, IconSize / 2);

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
        var tilt = Matrix.CreateTranslation(-FaceCenter.X, -FaceCenter.Y)
            * Matrix.CreateRotation(Matrix.ToRadians(TiltDegrees))
            * Matrix.CreateTranslation(FaceCenter.X, FaceCenter.Y);

        using (context.PushTransform(tilt * Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(new ImmutableSolidColorBrush(ConeColor), null, Cone);
            context.DrawRectangle(Foreground, null, Brim);
            context.DrawEllipse(Foreground, null, Pompom, PompomRadius, PompomRadius);
        }
    }
}
