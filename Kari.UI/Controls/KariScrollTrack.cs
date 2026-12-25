using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering;

namespace Kari.UI.Controls;

/// <summary>
/// High-precision studio scrollbar track &amp; thumb control.
/// Provides a full-lane 14px hit-box via <see cref="ICustomHitTest"/>, instant click-to-jump + seamless drag,
/// subtle visual thumb emphasis on hover/drag, and zero auto-hide or transition jitter.
/// </summary>
public class KariScrollTrack : Control, ICustomHitTest
{
    private const double MinThumbLength = 28.0;
    private const double AxisPadding = 2.0;
    private const double GrabSlopPx = 5.0;

    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<KariScrollTrack, Orientation>(nameof(Orientation), Orientation.Vertical);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<KariScrollTrack, double>(nameof(Minimum), 0.0);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<KariScrollTrack, double>(nameof(Maximum), 100.0);

    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<KariScrollTrack, double>(nameof(Value), 0.0, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> ViewportSizeProperty =
        AvaloniaProperty.Register<KariScrollTrack, double>(nameof(ViewportSize), 0.0);

    public static readonly StyledProperty<IBrush?> TrackHoverBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(TrackHoverBrush), new SolidColorBrush(Color.Parse("#14FFFFFF")));

    public static readonly StyledProperty<IBrush?> TrackDragBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(TrackDragBrush), new SolidColorBrush(Color.Parse("#1EFFFFFF")));

    public static readonly StyledProperty<IBrush?> ThumbIdleBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(ThumbIdleBrush), new SolidColorBrush(Color.Parse("#885A6B88")));

    public static readonly StyledProperty<IBrush?> ThumbTrackHoverBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(ThumbTrackHoverBrush), new SolidColorBrush(Color.Parse("#C07E93B8")));

    public static readonly StyledProperty<IBrush?> ThumbHoverBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(ThumbHoverBrush), new SolidColorBrush(Color.Parse("#E69EB5DC")));

    public static readonly StyledProperty<IBrush?> ThumbDragBrushProperty =
        AvaloniaProperty.Register<KariScrollTrack, IBrush?>(nameof(ThumbDragBrush), new SolidColorBrush(Color.Parse("#FF38BDF8")));

    public Orientation Orientation { get => GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double ViewportSize { get => GetValue(ViewportSizeProperty); set => SetValue(ViewportSizeProperty, value); }

    public IBrush? TrackHoverBrush { get => GetValue(TrackHoverBrushProperty); set => SetValue(TrackHoverBrushProperty, value); }
    public IBrush? TrackDragBrush { get => GetValue(TrackDragBrushProperty); set => SetValue(TrackDragBrushProperty, value); }
    public IBrush? ThumbIdleBrush { get => GetValue(ThumbIdleBrushProperty); set => SetValue(ThumbIdleBrushProperty, value); }
    public IBrush? ThumbTrackHoverBrush { get => GetValue(ThumbTrackHoverBrushProperty); set => SetValue(ThumbTrackHoverBrushProperty, value); }
    public IBrush? ThumbHoverBrush { get => GetValue(ThumbHoverBrushProperty); set => SetValue(ThumbHoverBrushProperty, value); }
    public IBrush? ThumbDragBrush { get => GetValue(ThumbDragBrushProperty); set => SetValue(ThumbDragBrushProperty, value); }

    private bool _isPointerOverTrack;
    private bool _isPointerOverThumb;
    private bool _isDragging;
    private double _dragStartAxisPos;
    private double _dragStartValue;

    static KariScrollTrack()
    {
        AffectsRender<KariScrollTrack>(
            OrientationProperty,
            MinimumProperty,
            MaximumProperty,
            ValueProperty,
            ViewportSizeProperty,
            TrackHoverBrushProperty,
            TrackDragBrushProperty,
            ThumbIdleBrushProperty,
            ThumbTrackHoverBrushProperty,
            ThumbHoverBrushProperty,
            ThumbDragBrushProperty);
    }

    public KariScrollTrack()
    {
        ClipToBounds = true;
    }

    public bool HitTest(Point point)
        => point.X >= 0 && point.Y >= 0 && point.X <= Bounds.Width && point.Y <= Bounds.Height;

    private bool TryComputeThumbMetrics(out double trackLen, out double thumbStart, out double thumbLen, out double travel, out double range)
    {
        bool vertical = Orientation == Orientation.Vertical;
        double outerLen = vertical ? Bounds.Height : Bounds.Width;
        trackLen = outerLen - AxisPadding * 2.0;
        range = Maximum - Minimum;

        if (trackLen <= 2.0 || range <= 1e-6 || double.IsNaN(range) || double.IsInfinity(range))
        {
            thumbStart = AxisPadding;
            thumbLen = 0.0;
            travel = 0.0;
            return false;
        }

        double vp = double.IsNaN(ViewportSize) || ViewportSize <= 0.0 ? range * 0.25 : ViewportSize;
        double total = range + vp;
        double frac = total > 1e-6 ? Math.Clamp(vp / total, 0.0, 1.0) : 0.25;
        double minLen = Math.Min(MinThumbLength, trackLen * 0.5);
        thumbLen = Math.Clamp(trackLen * frac, minLen, trackLen);
        travel = Math.Max(0.0, trackLen - thumbLen);

        double norm = Math.Clamp((Value - Minimum) / range, 0.0, 1.0);
        thumbStart = AxisPadding + norm * travel;
        return true;
    }

    private void ApplyScrollValue(double newValue)
    {
        if (TemplatedParent is ScrollBar sb)
        {
            sb.SetCurrentValue(RangeBase.ValueProperty, newValue);
            // The ScrollBar turns this into its Scroll event, the only thing a DataGrid listens to
            RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragDeltaEvent });
        }
        else
            SetCurrentValue(ValueProperty, newValue);
    }

    private double GetAxisPos(Point p) => Orientation == Orientation.Vertical ? p.Y : p.X;

    private bool IsAxisOverThumb(double axisPos, double thumbStart, double thumbLen)
        => axisPos >= thumbStart - GrabSlopPx && axisPos <= thumbStart + thumbLen + GrabSlopPx;

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        _isPointerOverTrack = true;
        UpdateHoverThumbState(e.GetPosition(this));
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _isPointerOverTrack = false;
        _isPointerOverThumb = false;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;

        if (!TryComputeThumbMetrics(out _, out double thumbStart, out double thumbLen, out double travel, out double range))
            return;

        double axisPos = GetAxisPos(pt.Position);
        if (IsAxisOverThumb(axisPos, thumbStart, thumbLen))
        {
            _dragStartAxisPos = axisPos;
            _dragStartValue = Math.Clamp(Value, Minimum, Maximum);
        }
        else if (travel > 1e-6)
        {
            // Click anywhere on track: immediately center thumb under pointer & begin seamless drag
            double targetStart = Math.Clamp(axisPos - AxisPadding - thumbLen * 0.5, 0.0, travel);
            double jumpedVal = Math.Clamp(Minimum + (targetStart / travel) * range, Minimum, Maximum);
            ApplyScrollValue(jumpedVal);
            _dragStartAxisPos = axisPos;
            _dragStartValue = jumpedVal;
        }
        else
        {
            return;
        }

        _isDragging = true;
        _isPointerOverThumb = true;
        e.Pointer.Capture(this);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pos = e.GetPosition(this);

        if (_isDragging)
        {
            if (TryComputeThumbMetrics(out _, out _, out _, out double travel, out double range) && travel > 1e-6)
            {
                double deltaAxis = GetAxisPos(pos) - _dragStartAxisPos;
                double nextVal = Math.Clamp(_dragStartValue + (deltaAxis / travel) * range, Minimum, Maximum);
                if (Math.Abs(nextVal - Value) > 1e-6)
                    ApplyScrollValue(nextVal);
            }
            e.Handled = true;
            return;
        }

        if (UpdateHoverThumbState(pos))
            InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_isDragging) return;

        _isDragging = false;
        e.Pointer.Capture(null);
        UpdateHoverThumbState(e.GetPosition(this));
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (!_isDragging) return;
        _isDragging = false;
        InvalidateVisual();
    }

    private bool UpdateHoverThumbState(Point pos)
    {
        bool over = TryComputeThumbMetrics(out _, out double thumbStart, out double thumbLen, out _, out _)
                    && IsAxisOverThumb(GetAxisPos(pos), thumbStart, thumbLen);
        if (over == _isPointerOverThumb) return false;
        _isPointerOverThumb = over;
        return true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w <= 0 || h <= 0) return;

        // Always fill transparent hit surface so full 10px lane captures pointer reliably
        context.FillRectangle(Brushes.Transparent, new Rect(0, 0, w, h));

        if (!TryComputeThumbMetrics(out _, out double thumbStart, out double thumbLen, out _, out _))
            return;

        bool vertical = Orientation == Orientation.Vertical;

        // Subtle rail pill only when hovered or actively dragging
        if (_isDragging || _isPointerOverTrack)
        {
            var railBrush = _isDragging ? TrackDragBrush : TrackHoverBrush;
            if (railBrush != null)
            {
                double railInset = Math.Min(2.0, Math.Max(1.0, (vertical ? w : h) * 0.14));
                var railRect = vertical
                    ? new Rect(railInset, AxisPadding, Math.Max(2.0, w - railInset * 2.0), Math.Max(2.0, h - AxisPadding * 2.0))
                    : new Rect(AxisPadding, railInset, Math.Max(2.0, w - AxisPadding * 2.0), Math.Max(2.0, h - railInset * 2.0));
                double railRadius = (vertical ? railRect.Width : railRect.Height) * 0.5;
                context.DrawRectangle(railBrush, null, new RoundedRect(railRect, railRadius));
            }
        }

        // Crisp pill thumb (visually sleek inside a generous full-lane hit area; grows smoothly on hover/drag)
        double crossSpan = vertical ? w : h;
        double visualThickness = _isDragging ? Math.Min(9.0, crossSpan - 3.0)
                               : _isPointerOverThumb ? Math.Min(8.0, crossSpan - 4.0)
                               : _isPointerOverTrack ? Math.Min(7.0, crossSpan - 4.5)
                               : Math.Min(5.5, crossSpan - 5.0);
        visualThickness = Math.Max(4.0, visualThickness);
        double crossOffset = (crossSpan - visualThickness) * 0.5;

        var thumbRect = vertical
            ? new Rect(crossOffset, thumbStart, visualThickness, thumbLen)
            : new Rect(thumbStart, crossOffset, thumbLen, visualThickness);

        var thumbBrush = _isDragging ? ThumbDragBrush
                       : _isPointerOverThumb ? ThumbHoverBrush
                       : _isPointerOverTrack ? ThumbTrackHoverBrush
                       : ThumbIdleBrush;

        if (thumbBrush != null)
        {
            double thumbRadius = visualThickness * 0.5;
            context.DrawRectangle(thumbBrush, null, new RoundedRect(thumbRect, thumbRadius));
        }
    }
}
