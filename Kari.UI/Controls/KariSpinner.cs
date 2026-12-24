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
/// with a smaller orbiting moon (Kari) traveling retrograde along a subtle ring with a fading wake.
/// Animation is driven declaratively via <see cref="AngleProperty"/> only while <see cref="IsActive"/> is true.
/// </summary>
[PseudoClasses(":active")]
public class KariSpinner : TemplatedControl
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<KariSpinner, bool>(nameof(IsActive), true);

    public static readonly StyledProperty<double> AngleProperty =
        AvaloniaProperty.Register<KariSpinner, double>(nameof(Angle), 0.0);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<KariSpinner, double>(nameof(StrokeThickness), 1.25);

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<KariSpinner, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> PlanetBrushProperty =
        AvaloniaProperty.Register<KariSpinner, IBrush?>(nameof(PlanetBrush));

    public bool IsActive { get => GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    public double Angle { get => GetValue(AngleProperty); set => SetValue(AngleProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? PlanetBrush { get => GetValue(PlanetBrushProperty); set => SetValue(PlanetBrushProperty, value); }

    static KariSpinner()
    {
        AffectsRender<KariSpinner>(
            IsActiveProperty,
            AngleProperty,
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

        double cx = Bounds.Width * 0.5;
        double cy = Bounds.Height * 0.5;

        // Scale geometry cleanly from compact 12px button spinners up to large 48px overlays
        double moonRadius = Math.Clamp(size * 0.135, 1.45, 4.5);
        double planetRadius = Math.Clamp(size * 0.195, 2.0, 7.0);
        double orbitRadius = Math.Max(planetRadius + moonRadius + 1.2, (size * 0.5) - moonRadius - 0.6);

        var accentBrush = Foreground ?? Brushes.SkyBlue;
        Color accentColor = accentBrush is ISolidColorBrush sb ? sb.Color : Colors.SkyBlue;

        // 1. Subtle orbital path ring
        var trackBrush = TrackBrush ?? new SolidColorBrush(Color.FromArgb(72, accentColor.R, accentColor.G, accentColor.B));
        double ringThickness = Math.Clamp(StrokeThickness * 0.72, 0.85, 1.8);
        context.DrawEllipse(null, new Pen(trackBrush, ringThickness), new Point(cx, cy), orbitRadius, orbitRadius);

        // 2. Retrograde fading orbital wake behind Kari (counter-clockwise motion: trail lags at +degrees)
        const int trailSteps = 10;
        const double trailSpanDeg = 95.0;
        double baseRad = (Angle - 90.0) * Math.PI / 180.0;
        double trailWidth = Math.Clamp(moonRadius * 1.15, 1.2, 3.0);

        for (int i = 0; i < trailSteps; i++)
        {
            double t0 = (double)i / trailSteps;
            double t1 = (double)(i + 1) / trailSteps;
            double a0 = baseRad + (t0 * trailSpanDeg) * Math.PI / 180.0;
            double a1 = baseRad + (t1 * trailSpanDeg) * Math.PI / 180.0;

            var p0 = new Point(cx + Math.Cos(a0) * orbitRadius, cy + Math.Sin(a0) * orbitRadius);
            var p1 = new Point(cx + Math.Cos(a1) * orbitRadius, cy + Math.Sin(a1) * orbitRadius);

            double falloff = Math.Pow(1.0 - t0, 1.8);
            byte alpha = (byte)Math.Clamp(Math.Round(accentColor.A * 0.62 * falloff), 0, 255);
            if (alpha < 6) continue;

            var segBrush = new SolidColorBrush(Color.FromArgb(alpha, accentColor.R, accentColor.G, accentColor.B));
            var pen = new Pen(segBrush, Math.Max(0.7, trailWidth * (1.0 - t0 * 0.65)), lineCap: PenLineCap.Round);
            context.DrawLine(pen, p0, p1);
        }

        // 3. Centered planet core (Saturn) + subtle inner glow at larger sizes
        var planetBrush = PlanetBrush ?? new SolidColorBrush(Color.FromArgb(205, accentColor.R, accentColor.G, accentColor.B));
        if (size >= 22)
        {
            var haloBrush = new SolidColorBrush(Color.FromArgb(40, accentColor.R, accentColor.G, accentColor.B));
            context.DrawEllipse(haloBrush, null, new Point(cx, cy), planetRadius * 1.55, planetRadius * 1.55);
        }
        context.DrawEllipse(planetBrush, null, new Point(cx, cy), planetRadius, planetRadius);

        // 4. Orbiting moon dot (Kari)
        double mx = cx + Math.Cos(baseRad) * orbitRadius;
        double my = cy + Math.Sin(baseRad) * orbitRadius;
        context.DrawEllipse(accentBrush, null, new Point(mx, my), moonRadius, moonRadius);
    }
}
