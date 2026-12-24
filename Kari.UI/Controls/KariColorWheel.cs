using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Kari.UI.Controls;

/// <summary>Colors that go well with the picked one, by how far they sit from it on the hue ring.</summary>
public enum KariHarmony
{
    None,
    Complement,
    Analogous,
    Triad,
    Split
}

/// <summary>
/// The color planet of <see cref="KariColorPicker"/>, usable on its own. The planet holds saturation and brightness, a moon on the
/// hue ring sets the hue, one on the outer orbit sets the opacity, and small moons mark the <see cref="Harmony"/>.
/// The ring around the planet shows <see cref="PreviousColor"/> on the left, a click there goes back to it, and the new color on the right.
/// The arrow keys change saturation and brightness, Page Up and Page Down the hue.
/// </summary>
public class KariColorWheel : Control
{
    // Everything is drawn at this size and scaled to fit
    private const double BaseSize = 264, FieldRadius = 72, CompareRadius = 82, HueRadius = 101, OpacityRadius = 122;
    private const double OpacityStart = 110, OpacitySpan = 320;
    private static readonly Point Middle = new(BaseSize / 2, BaseSize / 2);
    private static readonly TimeSpan FlightTime = TimeSpan.FromMilliseconds(420);

    private static readonly Color Dark = Color.Parse("#0B0E15");
    private static readonly IBrush DarkBrush = new SolidColorBrush(Dark);
    private static readonly IBrush TrackBrush = new SolidColorBrush(Color.Parse("#30394F"));
    private static readonly IBrush HueBrush = Conic(0, 7, i => (i / 6.0, HsvColor.ToRgb(i % 6 * 60, 1, 1)));

    public static readonly StyledProperty<HsvColor> HsvProperty =
        AvaloniaProperty.Register<KariColorWheel, HsvColor>(nameof(Hsv), new HsvColor(1, 0, 0, 1), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<Color> PreviousColorProperty =
        AvaloniaProperty.Register<KariColorWheel, Color>(nameof(PreviousColor), Colors.White);

    public static readonly StyledProperty<KariHarmony> HarmonyProperty =
        AvaloniaProperty.Register<KariColorWheel, KariHarmony>(nameof(Harmony));

    /// <summary>The picked color. HSV and not RGB, so that gray and black keep their hue.</summary>
    public HsvColor Hsv { get => GetValue(HsvProperty); set => SetValue(HsvProperty, value); }
    public Color PreviousColor { get => GetValue(PreviousColorProperty); set => SetValue(PreviousColorProperty, value); }
    public KariHarmony Harmony { get => GetValue(HarmonyProperty); set => SetValue(HarmonyProperty, value); }

    private enum Part { None, Field, Hue, Opacity }

    private Part _dragging;
    private HsvColor _shown = new(1, 0, 0, 1), _from; // the moons fly from one color to the next, the value itself changes at once
    private bool _flying, _frameRequested;
    private TimeSpan? _takeOff, _lastFrame;
    private double _wake;
    private int _wakeSide = 1;
    private WriteableBitmap? _field;
    private double _fieldHue = -1;

    static KariColorWheel()
    {
        AffectsRender<KariColorWheel>(PreviousColorProperty, HarmonyProperty, IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<KariColorWheel>(true);
    }

    public KariColorWheel() => Cursor = new Cursor(StandardCursorType.Cross);

    private static double[] HarmonyOffsets(KariHarmony harmony) => harmony switch
    {
        KariHarmony.Complement => [180],
        KariHarmony.Analogous => [-30, 30],
        KariHarmony.Triad => [120, 240],
        KariHarmony.Split => [150, 210],
        _ => []
    };

    private static double Turn(double degrees) => (degrees % 360 + 360) % 360;

    private void Set(double? h = null, double? s = null, double? v = null, double? a = null) => SetCurrentValue(HsvProperty, new HsvColor(
        Math.Clamp(a ?? Hsv.A, 0, 1), Turn(h ?? Hsv.H), Math.Clamp(s ?? Hsv.S, 0, 1), Math.Clamp(v ?? Hsv.V, 0, 1)));

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Custom,
        () => $"Color wheel, {KariAccentPicker.FormatHex(Hsv.ToRgb())}, opacity {Hsv.A * 100:0} percent");

    protected override Size MeasureOverride(Size availableSize)
    {
        double size = Math.Min(BaseSize, Math.Min(availableSize.Width, availableSize.Height));
        return new Size(size, size);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != HsvProperty) return;
        _flying = _dragging == Part.None && IsLoaded;
        _from = _shown;
        _takeOff = null;
        if (_flying) RequestFrame();
        else Show(Hsv);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _flying = _frameRequested = false;
        _shown = Hsv;
        _wake = 0;
        _field?.Dispose();
        _field = null;
        _fieldHue = -1;
    }

    private void Show(HsvColor color)
    {
        double turned = Turn(color.H - _shown.H + 180) - 180;
        if (Math.Abs(turned) > 0.3 && IsLoaded)
        {
            _wake = 1;
            _wakeSide = Math.Sign(turned);
            RequestFrame();
        }
        _shown = color;
        InvalidateVisual();
    }

    private void RequestFrame()
    {
        if (_frameRequested || TopLevel.GetTopLevel(this) is not { } top) return;
        _frameRequested = true;
        top.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan now)
    {
        if (!_frameRequested) return;
        _frameRequested = false;
        if (_flying)
        {
            double time = Math.Min(1, (now - (_takeOff ??= now)) / FlightTime), eased = 1 - Math.Pow(1 - time, 3);
            double Between(double from, double to) => from + (to - from) * eased;
            _flying = time < 1;
            Show(_flying
                ? new HsvColor(Between(_from.A, Hsv.A), Turn(_from.H + (Turn(Hsv.H - _from.H + 180) - 180) * eased), Between(_from.S, Hsv.S), Between(_from.V, Hsv.V))
                : Hsv);
        }
        if (_lastFrame is { } last) _wake *= Math.Exp(-(now - last).TotalMilliseconds / 230);
        if (_wake < 0.02) _wake = 0;
        InvalidateVisual();
        bool more = _flying || _wake > 0;
        _lastFrame = more ? now : null;
        if (more) RequestFrame();
    }

    private double Zoom => Math.Min(Bounds.Width, Bounds.Height) / BaseSize;

    private Point ToWheel(Point point) => (point - new Rect(Bounds.Size).Center) / Zoom;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Zoom <= 0) return;

        var at = ToWheel(e.GetPosition(this));
        double distance = Math.Sqrt(at.X * at.X + at.Y * at.Y);
        if (distance > BaseSize / 2 + 4) return;
        e.Handled = true;

        if (distance is > FieldRadius + 4 and < 90)
        {
            if (at.X < 0) SetCurrentValue(HsvProperty, PreviousColor.ToHsv());
            return;
        }
        if (distance is >= 90 and < 112)
        {
            foreach (double offset in HarmonyOffsets(Harmony))
            {
                var moon = On(HueRadius, Hsv.H + offset - 90) - Middle - at;
                if (moon.X * moon.X + moon.Y * moon.Y > 81) continue;
                Set(h: Hsv.H + offset);
                return;
            }
        }

        _dragging = distance < 90 ? Part.Field : distance < 112 ? Part.Hue : Part.Opacity;
        e.Pointer.Capture(this);
        DragTo(at);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging != Part.None) DragTo(ToWheel(e.GetPosition(this)));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragging == Part.None) return;
        _dragging = Part.None;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = Part.None;
    }

    private void DragTo(Point at)
    {
        double degrees = Turn(Math.Atan2(at.Y, at.X) * 180 / Math.PI);
        if (_dragging == Part.Field)
        {
            double reach = FieldRadius * Math.Max(1, Math.Sqrt(at.X * at.X + at.Y * at.Y) / FieldRadius);
            var square = ToSquare(at.X / reach, at.Y / reach);
            Set(s: (square.X + 1) / 2, v: (1 - square.Y) / 2);
        }
        else if (_dragging == Part.Hue)
        {
            Set(h: degrees + 90);
        }
        else
        {
            double along = Turn(degrees - OpacityStart);
            Set(a: along > OpacitySpan + (360 - OpacitySpan) / 2 ? 0 : along / OpacitySpan); // the gap belongs to its nearest end
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
        switch (e.Key)
        {
            case Key.Left: Set(s: Hsv.S - 0.02); break;
            case Key.Right: Set(s: Hsv.S + 0.02); break;
            case Key.Up: Set(v: Hsv.V + 0.02); break;
            case Key.Down: Set(v: Hsv.V - 0.02); break;
            case Key.PageUp: Set(h: Hsv.H + 5); break;
            case Key.PageDown: Set(h: Hsv.H - 5); break;
            default: return;
        }
        e.Handled = true;
    }

    // Saturation and brightness make a square. It is bent into a disc so that its corners stay reachable.
    private static Point ToDisc(double x, double y) => new(x * Math.Sqrt(1 - y * y / 2), y * Math.Sqrt(1 - x * x / 2));

    private static Point ToSquare(double u, double v)
    {
        double q = 2 * Math.Sqrt(2), a = 2 + u * u - v * v, b = 2 - u * u + v * v;
        double Root(double n) => Math.Sqrt(Math.Max(0, n));
        return new Point(
            Math.Clamp((Root(a + q * u) - Root(a - q * u)) / 2, -1, 1),
            Math.Clamp((Root(b + q * v) - Root(b - q * v)) / 2, -1, 1));
    }

    private static Point On(double radius, double degrees)
    {
        double radians = degrees * Math.PI / 180;
        return Middle + new Point(radius * Math.Cos(radians), radius * Math.Sin(radians));
    }

    private static ConicGradientBrush Conic(double angle, int count, Func<int, (double Offset, Color Color)> stop)
    {
        var brush = new ConicGradientBrush { Angle = angle };
        for (int i = 0; i < count; i++)
        {
            var (offset, color) = stop(i);
            brush.GradientStops.Add(new GradientStop(color, offset));
        }
        return brush;
    }

    private static void DrawArc(DrawingContext context, IPen pen, double radius, double from, double to)
    {
        var arc = new StreamGeometry();
        using (var open = arc.Open())
        {
            open.BeginFigure(On(radius, from), false);
            open.ArcTo(On(radius, to), new Size(radius, radius), 0, to - from > 180, SweepDirection.Clockwise);
            open.EndFigure(false);
        }
        context.DrawGeometry(null, pen, arc);
    }

    private static void DrawMoon(DrawingContext context, Point at, double radius, Color color, bool focused = false)
    {
        context.DrawEllipse(null, new Pen(DarkBrush, 5), at, radius, radius);
        context.DrawEllipse(new SolidColorBrush(color), new Pen(Brushes.White, 2.2), at, radius, radius);
        if (focused) context.DrawEllipse(null, new Pen(Brushes.White, 1), at, radius + 4, radius + 4);
    }

    private static Color Opaque(Color color) => Color.FromRgb(color.R, color.G, color.B);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Zoom <= 0) return;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        using var zoomed = context.PushTransform(Matrix.CreateTranslation(-Middle.X, -Middle.Y) * Matrix.CreateScale(Zoom, Zoom)
            * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2));
        var color = HsvColor.ToRgb(_shown.H, _shown.S, _shown.V);
        Color Faded(double alpha) => Color.FromArgb((byte)(alpha * 255), color.R, color.G, color.B);

        // Opacity: the orbit is filled up to its moon and a thin line for the rest
        const double end = OpacitySpan / 360;
        double filled = _shown.A * end;
        var track = ((ISolidColorBrush)TrackBrush).Color;
        context.DrawEllipse(null, new Pen(Conic(OpacityStart + 90, 5, i => i switch
        {
            0 => (0, Colors.Transparent), 1 => (filled, Colors.Transparent), 2 => (filled, track), 3 => (end, track), _ => (end, Colors.Transparent)
        }), 1.5), Middle, OpacityRadius, OpacityRadius);
        context.DrawEllipse(null, new Pen(Conic(OpacityStart + 90, 4, i => i switch
        {
            0 => (0, Faded(0.12)), 1 => (filled, Faded(0.12 + 0.88 * _shown.A)), 2 => (filled, Faded(0)), _ => (1, Faded(0))
        }), 4), Middle, OpacityRadius, OpacityRadius);

        // Hue, with a wake behind the moon while it moves
        context.DrawEllipse(null, new Pen(HueBrush, 14), Middle, HueRadius, HueRadius);
        if (_wake > 0)
        {
            const double length = 56;
            var wake = Conic(_wakeSide > 0 ? _shown.H - length : _shown.H, 6, i =>
            {
                double at = Math.Min(i, 4) / 4.0, fade = i == 5 ? 0 : Math.Pow(_wakeSide > 0 ? at : 1 - at, 1.6);
                return (at * length / 360, Color.FromArgb((byte)(190 * _wake * fade), 255, 255, 255));
            });
            context.DrawEllipse(null, new Pen(wake, 12), Middle, HueRadius, HueRadius);
        }
        foreach (double offset in HarmonyOffsets(Harmony))
            context.DrawEllipse(new SolidColorBrush(HsvColor.ToRgb(Turn(_shown.H + offset), _shown.S, _shown.V)), new Pen(DarkBrush, 2),
                On(HueRadius, _shown.H + offset - 90), 5.5, 5.5);

        // Previous and new color
        DrawArc(context, new Pen(new SolidColorBrush(Opaque(PreviousColor)), 5, lineCap: PenLineCap.Round), CompareRadius, 94, 266);
        DrawArc(context, new Pen(new SolidColorBrush(color), 5, lineCap: PenLineCap.Round), CompareRadius, -86, 86);

        // Planet
        var planet = new Rect(Middle.X - FieldRadius, Middle.Y - FieldRadius, FieldRadius * 2, FieldRadius * 2);
        using (context.PushGeometryClip(new EllipseGeometry(planet)))
            context.DrawImage(FieldFor(_shown.H), planet);

        bool focused = Classes.Contains(":focus-visible");
        DrawMoon(context, Middle + ToDisc(_shown.S * 2 - 1, 1 - _shown.V * 2) * FieldRadius, 7, color, focused);
        DrawMoon(context, On(HueRadius, _shown.H - 90), 9.5, HsvColor.ToRgb(_shown.H, 1, 1), focused);
        context.DrawEllipse(Brushes.White, new Pen(DarkBrush, 2.5), On(OpacityRadius, OpacityStart + OpacitySpan * _shown.A), 5.5, 5.5);
    }

    private const int FieldPixels = 288;
    private static (float Saturation, float Value)[]? _fieldMap;

    private WriteableBitmap FieldFor(double hue)
    {
        _field ??= new WriteableBitmap(new PixelSize(FieldPixels, FieldPixels), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        if (Math.Abs(hue - _fieldHue) < 0.05) return _field;
        _fieldHue = hue;

        if (_fieldMap == null)
        {
            _fieldMap = new (float, float)[FieldPixels * FieldPixels];
            for (int i = 0; i < _fieldMap.Length; i++)
            {
                double u = (i % FieldPixels + 0.5) / FieldPixels * 2 - 1, v = (i / FieldPixels + 0.5) / FieldPixels * 2 - 1;
                double reach = Math.Max(1, Math.Sqrt(u * u + v * v)); // past the edge the color of the edge goes on, for smooth clipping
                var square = ToSquare(u / reach, v / reach);
                _fieldMap[i] = ((float)(square.X + 1) / 2, (float)(1 - square.Y) / 2);
            }
        }

        var full = HsvColor.ToRgb(hue, 1, 1);
        var pixels = new int[_fieldMap.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            var (saturation, value) = _fieldMap[i];
            int Channel(byte pure) => (int)(value * (255 - saturation * (255 - pure)) + 0.5f);
            pixels[i] = 255 << 24 | Channel(full.R) << 16 | Channel(full.G) << 8 | Channel(full.B);
        }
        using var buffer = _field.Lock();
        for (int row = 0; row < FieldPixels; row++)
            Marshal.Copy(pixels, row * FieldPixels, buffer.Address + row * buffer.RowBytes, FieldPixels);
        return _field;
    }
}
