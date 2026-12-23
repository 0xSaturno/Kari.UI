using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;

namespace Kari.UI.Controls;

/// <summary>
/// Interactive 360-degree hue spectrum bar rendered with <see cref="DrawingContext"/>.
/// Click or drag smoothly across the bar to pick any vivid accent hue.
/// </summary>
public class KariHueStrip : Control, ICustomHitTest
{
    public bool HitTest(Point point)
        => point.X >= 0 && point.Y >= 0 && point.X <= Bounds.Width && point.Y <= Bounds.Height;
    private const double ThumbRadius = 7.0;
    private const double BarHeight = 10.0;

    public static readonly StyledProperty<double> HueProperty =
        AvaloniaProperty.Register<KariHueStrip, double>(
            nameof(Hue),
            200.0,
            defaultBindingMode: BindingMode.TwoWay,
            coerce: (_, v) => double.IsNaN(v) ? 200.0 : Math.Clamp(v, 0.0, 360.0));

    public static readonly StyledProperty<double> SaturationProperty =
        AvaloniaProperty.Register<KariHueStrip, double>(nameof(Saturation), 0.88);

    public static readonly StyledProperty<double> LightnessProperty =
        AvaloniaProperty.Register<KariHueStrip, double>(nameof(Lightness), 0.60);

    public double Hue { get => GetValue(HueProperty); set => SetValue(HueProperty, value); }
    public double Saturation { get => GetValue(SaturationProperty); set => SetValue(SaturationProperty, value); }
    public double Lightness { get => GetValue(LightnessProperty); set => SetValue(LightnessProperty, value); }

    /// <summary>
    /// Raised while the user actively interacts with the strip (click or drag).
    /// </summary>
    public event EventHandler<double>? HuePicked;

    private static readonly LinearGradientBrush SpectrumBrush = new()
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#F87171"), 0.00),
            new GradientStop(Color.Parse("#FBBF24"), 0.17),
            new GradientStop(Color.Parse("#34D399"), 0.33),
            new GradientStop(Color.Parse("#38BDF8"), 0.54),
            new GradientStop(Color.Parse("#818CF8"), 0.70),
            new GradientStop(Color.Parse("#E879F9"), 0.84),
            new GradientStop(Color.Parse("#FB7185"), 1.00)
        }
    };

    private static readonly IPen BarBorderPen = new Pen(new SolidColorBrush(Color.Parse("#44FFFFFF")), 1.0);
    private static readonly IPen ThumbOuterPen = new Pen(new SolidColorBrush(Color.Parse("#CC0B0E15")), 2.0);
    private static readonly IPen ThumbInnerPen = new Pen(Brushes.White, 1.8);

    private bool _dragging;

    static KariHueStrip()
    {
        AffectsRender<KariHueStrip>(HueProperty, SaturationProperty, LightnessProperty);
    }

    public KariHueStrip()
    {
        Height = 24;
        MinWidth = 100;
        Cursor = new Cursor(StandardCursorType.Hand);
        ClipToBounds = false;
    }

    private void UpdateFromPointer(Point pt)
    {
        double usable = Math.Max(1.0, Bounds.Width - ThumbRadius * 2.0);
        double norm = Math.Clamp((pt.X - ThumbRadius) / usable, 0.0, 1.0);
        double hue = Math.Round(norm * 360.0, 1);
        SetCurrentValue(HueProperty, hue);
        HuePicked?.Invoke(this, hue);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsEnabled) return;
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;

        _dragging = true;
        e.Pointer.Capture(this);
        UpdateFromPointer(pt.Position);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragging) return;
        UpdateFromPointer(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w <= ThumbRadius * 2.0 || h <= 0) return;

        context.FillRectangle(Brushes.Transparent, new Rect(0, 0, w, h));

        double barY = (h - BarHeight) * 0.5;
        var barRect = new Rect(ThumbRadius, barY, w - ThumbRadius * 2.0, BarHeight);
        context.DrawRectangle(SpectrumBrush, BarBorderPen, new RoundedRect(barRect, BarHeight * 0.5));

        double norm = Math.Clamp(Hue / 360.0, 0.0, 1.0);
        double cx = ThumbRadius + norm * barRect.Width;
        double cy = h * 0.5;

        var thumbColor = KariTheme.HslToRgb(Hue, Saturation, Lightness);
        var thumbFill = new SolidColorBrush(thumbColor);

        context.DrawEllipse(null, ThumbOuterPen, new Point(cx, cy), ThumbRadius + 0.8, ThumbRadius + 0.8);
        context.DrawEllipse(thumbFill, ThumbInnerPen, new Point(cx, cy), ThumbRadius - 0.5, ThumbRadius - 0.5);
    }
}
