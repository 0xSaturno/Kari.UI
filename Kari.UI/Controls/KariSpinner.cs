using System;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>
/// Signature orbital busy spinner for Kari.UI: a centered planet dot (Saturn)
/// with a smaller orbiting moon (Kari) traveling retrograde along a subtle ring with a fading wake,
/// or the other way around with <see cref="Clockwise"/>.
/// Animation is driven declaratively via <see cref="AngleProperty"/> only while <see cref="IsActive"/> is true.
/// </summary>
[PseudoClasses(":active")]
public class KariSpinner : TemplatedControl
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<KariSpinner, bool>(nameof(IsActive), true);

    public static readonly StyledProperty<bool> ClockwiseProperty =
        AvaloniaProperty.Register<KariSpinner, bool>(nameof(Clockwise));

    public static readonly StyledProperty<double> AngleProperty =
        AvaloniaProperty.Register<KariSpinner, double>(nameof(Angle), 0.0);

    public static readonly StyledProperty<double> MergeProperty =
        AvaloniaProperty.Register<KariSpinner, double>(nameof(Merge));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<KariSpinner, double>(nameof(StrokeThickness), 1.25);

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<KariSpinner, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> PlanetBrushProperty =
        AvaloniaProperty.Register<KariSpinner, IBrush?>(nameof(PlanetBrush));

    public bool IsActive { get => GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    public bool Clockwise { get => GetValue(ClockwiseProperty); set => SetValue(ClockwiseProperty, value); }
    public double Angle { get => GetValue(AngleProperty); set => SetValue(AngleProperty, value); }

    /// <summary>How far the moon has fallen into the planet: 0 = in orbit, 1 = merged into one bigger planet.</summary>
    public double Merge { get => GetValue(MergeProperty); set => SetValue(MergeProperty, value); }

    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? PlanetBrush { get => GetValue(PlanetBrushProperty); set => SetValue(PlanetBrushProperty, value); }

    static KariSpinner()
    {
        AffectsRender<KariSpinner>(
            IsActiveProperty,
            ClockwiseProperty,
            AngleProperty,
            MergeProperty,
            StrokeThicknessProperty,
            ForegroundProperty,
            TrackBrushProperty,
            PlanetBrushProperty);
    }

    public KariSpinner()
    {
        PseudoClasses.Set(":active", IsActive);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty)
            PseudoClasses.Set(":active", IsActive);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.ProgressBar, () => "Loading", () => IsActive);

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 2) return;

        var center = new Point(Bounds.Width * 0.5, Bounds.Height * 0.5);
        var accentBrush = Foreground ?? Brushes.SkyBlue;
        double merged = Math.Clamp(Merge, 0, 1);
        double planetRadius = Math.Clamp(size * 0.195, 2.0, 7.0);
        planetRadius += (size * 0.307 - planetRadius) * merged;

        DrawOrbit(context, center, size, Angle, Merge, StrokeThickness, accentBrush, TrackBrush, clockwise: Clockwise);
        if (size >= 22)
            DrawHalo(context, center, planetRadius, accentBrush);
        context.DrawEllipse(PlanetBrush ?? new SolidColorBrush(ColorOf(accentBrush), 0.8), null, center, planetRadius, planetRadius);
    }

    private static Color ColorOf(IBrush brush) => brush is ISolidColorBrush solid ? solid.Color : Colors.SkyBlue;

    /// <summary>The subtle glow around the planet (Saturn).</summary>
    internal static void DrawHalo(DrawingContext context, Point center, double planetRadius, IBrush accentBrush)
        => context.DrawEllipse(new SolidColorBrush(ColorOf(accentBrush), 0.16), null, center, planetRadius * 1.55, planetRadius * 1.55);

    /// <summary>Draws the ring and the moon (Kari) with its wake, without the planet. Returns the ring's radius.</summary>
    internal static double DrawOrbit(DrawingContext context, Point center, double size, double angle, double merge,
        double strokeThickness, IBrush accentBrush, IBrush? trackBrush, double wakeOpacity = 1, bool clockwise = false)
    {
        // Scale geometry cleanly from compact 12px button spinners up to large 48px overlays
        double moonRadius = Math.Clamp(size * 0.135, 1.45, 4.5);
        double planetRadius = Math.Clamp(size * 0.195, 2.0, 7.0);
        double orbitRadius = Math.Max(planetRadius + moonRadius + 1.2, (size * 0.5) - moonRadius - 0.6) * (1 - merge);
        double apart = Math.Clamp(1 - merge, 0, 1);
        var accentColor = ColorOf(accentBrush);

        Point At(double radians) => new(center.X + Math.Cos(radians) * orbitRadius, center.Y + Math.Sin(radians) * orbitRadius);

        // 1. Subtle orbital path ring
        trackBrush ??= new SolidColorBrush(Color.FromArgb(72, accentColor.R, accentColor.G, accentColor.B));
        double ringThickness = Math.Clamp(strokeThickness * 0.72, 0.85, 1.8);
        using (context.PushOpacity(apart))
            context.DrawEllipse(null, new Pen(trackBrush, ringThickness), center, orbitRadius, orbitRadius);

        // 2. Fading orbital wake behind Kari (counter-clockwise motion: trail lags at +degrees)
        const int trailSteps = 10;
        double trailSpanDeg = clockwise ? -95.0 : 95.0;
        double baseRad = (angle - 90.0) * Math.PI / 180.0;
        double trailWidth = Math.Clamp(moonRadius * 1.15, 1.2, 3.0);

        for (int i = 0; i < trailSteps; i++)
        {
            double t0 = (double)i / trailSteps;
            double t1 = (double)(i + 1) / trailSteps;
            double falloff = Math.Pow(1.0 - t0, 1.8);
            byte alpha = (byte)Math.Clamp(Math.Round(accentColor.A * 0.62 * falloff * wakeOpacity * apart), 0, 255);
            if (alpha < 6) continue;

            var segBrush = new SolidColorBrush(Color.FromArgb(alpha, accentColor.R, accentColor.G, accentColor.B));
            var pen = new Pen(segBrush, Math.Max(0.7, trailWidth * (1.0 - t0 * 0.65)), lineCap: PenLineCap.Round);
            context.DrawLine(pen, At(baseRad + (t0 * trailSpanDeg) * Math.PI / 180.0), At(baseRad + (t1 * trailSpanDeg) * Math.PI / 180.0));
        }

        // 3. Orbiting moon dot (Kari)
        context.DrawEllipse(accentBrush, null, At(baseRad), moonRadius, moonRadius);
        return orbitRadius;
    }
}
