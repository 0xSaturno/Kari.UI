using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace Kari.UI.Controls;

public sealed record KariEasingPreset(string Name, Point FirstHandle, Point SecondHandle);

/// <summary>
/// Editor for the easing between two keys: a curve with two moons to drag, presets, and a moon that flies with the result.
/// The handles are those of CSS cubic-bezier: time from 0 to 1 across, progress up.
/// </summary>
public class KariEasingEditor : TemplatedControl
{
    /// <summary>How far a handle can go below the start and above the end.</summary>
    internal const double Lowest = -0.6, Highest = 1.6;

    public static readonly StyledProperty<Point> FirstHandleProperty =
        AvaloniaProperty.Register<KariEasingEditor, Point>(nameof(FirstHandle), new Point(0.65, 0), defaultBindingMode: BindingMode.TwoWay, coerce: Limit);

    public static readonly StyledProperty<Point> SecondHandleProperty =
        AvaloniaProperty.Register<KariEasingEditor, Point>(nameof(SecondHandle), new Point(0.35, 1), defaultBindingMode: BindingMode.TwoWay, coerce: Limit);

    public static readonly StyledProperty<bool> IsPlayingProperty =
        AvaloniaProperty.Register<KariEasingEditor, bool>(nameof(IsPlaying), true);

    public static readonly DirectProperty<KariEasingEditor, KariEasingPreset?> PresetProperty =
        AvaloniaProperty.RegisterDirect<KariEasingEditor, KariEasingPreset?>(nameof(Preset), o => o.Preset, (o, v) => o.Preset = v);

    public static readonly DirectProperty<KariEasingEditor, string> ValueTextProperty =
        AvaloniaProperty.RegisterDirect<KariEasingEditor, string>(nameof(ValueText), o => o.ValueText);

    public static IReadOnlyList<KariEasingPreset> Presets { get; } =
    [
        new("Linear", new Point(0, 0), new Point(1, 1)),
        new("Ease in", new Point(0.42, 0), new Point(1, 1)),
        new("Ease out", new Point(0, 0), new Point(0.58, 1)),
        new("In and out", new Point(0.65, 0), new Point(0.35, 1)),
        new("Overshoot", new Point(0.34, 1.56), new Point(0.64, 1)),
        new("Anticipate", new Point(0.36, -0.4), new Point(0.66, 0.9))
    ];

    public Point FirstHandle { get => GetValue(FirstHandleProperty); set => SetValue(FirstHandleProperty, value); }
    public Point SecondHandle { get => GetValue(SecondHandleProperty); set => SetValue(SecondHandleProperty, value); }

    /// <summary>The preview repeats while this is on.</summary>
    public bool IsPlaying { get => GetValue(IsPlayingProperty); set => SetValue(IsPlayingProperty, value); }

    /// <summary>The preset that the handles match, or null for a curve of its own.</summary>
    public KariEasingPreset? Preset
    {
        get => _preset;
        set
        {
            if (value == null) return;
            SetCurrentValue(FirstHandleProperty, value.FirstHandle);
            SetCurrentValue(SecondHandleProperty, value.SecondHandle);
        }
    }

    /// <summary>The curve as text: "0.65, 0.00, 0.35, 1.00".</summary>
    public string ValueText { get => _valueText; private set => SetAndRaise(ValueTextProperty, ref _valueText, value); }

    private KariEasingPreset? _preset;
    private string _valueText = "";

    public KariEasingEditor() => Refresh();

    private static Point Limit(AvaloniaObject _, Point handle) => new(Math.Clamp(handle.X, 0, 1), Math.Clamp(handle.Y, Lowest, Highest));

    internal static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) < 0.005 && Math.Abs(a.Y - b.Y) < 0.005;

    internal static string Text(Point handle) => string.Create(CultureInfo.InvariantCulture, $"{handle.X:0.00}, {handle.Y:0.00}");

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Group, () => "Easing");

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FirstHandleProperty || change.Property == SecondHandleProperty) Refresh();
    }

    private void Refresh()
    {
        ValueText = $"{Text(FirstHandle)}, {Text(SecondHandle)}";
        SetAndRaise(PresetProperty, ref _preset, Presets.FirstOrDefault(p => Near(p.FirstHandle, FirstHandle) && Near(p.SecondHandle, SecondHandle)));
    }
}

/// <summary>The curve of <see cref="KariEasingEditor"/>. Dragging starts anywhere and moves the nearest handle.</summary>
public class KariEasingGraph : TemplatedControl
{
    private const double PadX = 26, PadY = 14;

    public static readonly StyledProperty<Point> FirstHandleProperty = KariEasingEditor.FirstHandleProperty.AddOwner<KariEasingGraph>();
    public static readonly StyledProperty<Point> SecondHandleProperty = KariEasingEditor.SecondHandleProperty.AddOwner<KariEasingGraph>();
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = KariSpinner.TrackBrushProperty.AddOwner<KariEasingGraph>();
    public static readonly StyledProperty<IBrush?> PlanetBrushProperty = KariSpinner.PlanetBrushProperty.AddOwner<KariEasingGraph>();

    public Point FirstHandle { get => GetValue(FirstHandleProperty); set => SetValue(FirstHandleProperty, value); }
    public Point SecondHandle { get => GetValue(SecondHandleProperty); set => SetValue(SecondHandleProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? PlanetBrush { get => GetValue(PlanetBrushProperty); set => SetValue(PlanetBrushProperty, value); }

    private readonly Handle _first, _second;
    private Handle? _dragged;

    static KariEasingGraph() => AffectsRender<KariEasingGraph>(FirstHandleProperty, SecondHandleProperty, ForegroundProperty, TrackBrushProperty, PlanetBrushProperty);

    public KariEasingGraph()
    {
        _first = new Handle(this, FirstHandleProperty, "First handle");
        _second = new Handle(this, SecondHandleProperty, "Second handle");
        VisualChildren.AddRange([_first, _second]);
        LogicalChildren.AddRange([_first, _second]);
    }

    private Point ToScreen(Point value) => new(
        PadX + value.X * (Bounds.Width - 2 * PadX),
        PadY + (KariEasingEditor.Highest - value.Y) / (KariEasingEditor.Highest - KariEasingEditor.Lowest) * (Bounds.Height - 2 * PadY));

    private Point ToValue(Point screen) => new(
        (screen.X - PadX) / Math.Max(1, Bounds.Width - 2 * PadX),
        KariEasingEditor.Highest - (screen.Y - PadY) / Math.Max(1, Bounds.Height - 2 * PadY) * (KariEasingEditor.Highest - KariEasingEditor.Lowest));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var at = e.GetPosition(this);
        double Distance(Handle handle) { var away = ToScreen(handle.Value) - at; return away.X * away.X + away.Y * away.Y; }
        _dragged = Distance(_first) <= Distance(_second) ? _first : _second;
        _dragged.Focus(NavigationMethod.Pointer);
        _dragged.Value = ToValue(at);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragged != null) _dragged.Value = ToValue(e.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragged == null) return;
        _dragged = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragged = null;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Background ?? Brushes.Transparent, new Rect(Bounds.Size));

        var accent = Foreground ?? Brushes.SkyBlue;
        Point start = ToScreen(new Point(0, 0)), end = ToScreen(new Point(1, 1)), first = ToScreen(FirstHandle), second = ToScreen(SecondHandle);
        var line = new Pen(TrackBrush, 1);
        context.DrawRectangle(line, new Rect(start, end));
        context.DrawLine(line, start, first);
        context.DrawLine(line, end, second);

        var curve = new StreamGeometry();
        using (var open = curve.Open())
        {
            open.BeginFigure(start, false);
            open.CubicBezierTo(first, second, end);
            open.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(accent, 2, lineCap: PenLineCap.Round), curve);
        context.DrawEllipse(PlanetBrush ?? accent, null, start, 6, 6);
        context.DrawEllipse(PlanetBrush ?? accent, null, end, 6, 6);
        KariSpinner.DrawHalo(context, first, 6.5, accent);
        KariSpinner.DrawHalo(context, second, 6.5, accent);
        context.DrawEllipse(accent, null, first, 6.5, 6.5);
        context.DrawEllipse(accent, null, second, 6.5, 6.5);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var handle in new[] { _first, _second })
            handle.Arrange(new Rect(ToScreen(handle.Value) - new Point(11, 11), new Size(22, 22)));
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FirstHandleProperty || change.Property == SecondHandleProperty || change.Property == BoundsProperty) InvalidateArrange();
    }

    // The moons themselves are drawn by the graph. This gives each one the keyboard, a focus ring and a name.
    private sealed class Handle : Control
    {
        private readonly KariEasingGraph _graph;
        private readonly StyledProperty<Point> _property;
        private readonly string _name;

        static Handle()
        {
            FocusableProperty.OverrideDefaultValue<Handle>(true);
            AffectsRender<Handle>(IsFocusedProperty);
        }

        public Handle(KariEasingGraph graph, StyledProperty<Point> property, string name)
        {
            (_graph, _property, _name) = (graph, property, name);
            Cursor = new Cursor(StandardCursorType.Hand);
        }

        public Point Value { get => _graph.GetValue(_property); set => _graph.SetCurrentValue(_property, value); }

        protected override AutomationPeer OnCreateAutomationPeer() =>
            new KariAutomationPeer(this, AutomationControlType.Thumb, () => $"{_name}, {KariEasingEditor.Text(Value)}");

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var step = e.Key switch
            {
                Key.Left => new Point(-0.02, 0),
                Key.Right => new Point(0.02, 0),
                Key.Up => new Point(0, 0.02),
                Key.Down => new Point(0, -0.02),
                _ => default
            };
            if (step == default || e.KeyModifiers != KeyModifiers.None) return;
            Value += step;
            e.Handled = true;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            if (Classes.Contains(":focus-visible"))
                context.DrawEllipse(null, new Pen(Brushes.White, 1.2), new Rect(Bounds.Size).Center, 9.5, 9.5);
        }
    }
}

/// <summary>A moon that flies to its orbit with the easing of <see cref="KariEasingEditor"/>, followed by its trail.</summary>
[PseudoClasses(":playing")]
public class KariEasingPreview : TemplatedControl
{
    public static readonly StyledProperty<Point> FirstHandleProperty = KariEasingEditor.FirstHandleProperty.AddOwner<KariEasingPreview>();
    public static readonly StyledProperty<Point> SecondHandleProperty = KariEasingEditor.SecondHandleProperty.AddOwner<KariEasingPreview>();
    public static readonly StyledProperty<bool> IsPlayingProperty = KariEasingEditor.IsPlayingProperty.AddOwner<KariEasingPreview>();
    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<KariEasingPreview, double>(nameof(Progress), 0.4);
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = KariSpinner.TrackBrushProperty.AddOwner<KariEasingPreview>();
    public static readonly StyledProperty<IBrush?> PlanetBrushProperty = KariSpinner.PlanetBrushProperty.AddOwner<KariEasingPreview>();

    public Point FirstHandle { get => GetValue(FirstHandleProperty); set => SetValue(FirstHandleProperty, value); }
    public Point SecondHandle { get => GetValue(SecondHandleProperty); set => SetValue(SecondHandleProperty, value); }
    public bool IsPlaying { get => GetValue(IsPlayingProperty); set => SetValue(IsPlayingProperty, value); }

    /// <summary>Time of the flight from 0 to 1, animated by the theme. It goes past 1 to rest before the next one.</summary>
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? PlanetBrush { get => GetValue(PlanetBrushProperty); set => SetValue(PlanetBrushProperty, value); }

    static KariEasingPreview() =>
        AffectsRender<KariEasingPreview>(FirstHandleProperty, SecondHandleProperty, ProgressProperty, ForegroundProperty, TrackBrushProperty, PlanetBrushProperty);

    public KariEasingPreview() => PseudoClasses.Set(":playing", IsPlaying);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPlayingProperty) PseudoClasses.Set(":playing", IsPlaying);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var accent = Foreground ?? Brushes.SkyBlue;
        double middle = Bounds.Height / 2, left = 20, right = Bounds.Width - 28; // room on both sides for curves that overshoot
        var line = new Pen(TrackBrush, 1);
        context.DrawLine(line, new Point(left, middle), new Point(right - 9, middle));
        context.DrawEllipse(null, line, new Point(right, middle), 9, 9);

        var spline = new KeySpline(FirstHandle.X, FirstHandle.Y, SecondHandle.X, SecondHandle.Y);
        Point At(double time) => new(left + (right - left) * (time <= 0 ? 0 : time >= 1 ? 1 : spline.GetSplineProgress(time)), middle);
        for (int i = 4; i > 0; i--)
        {
            using (context.PushOpacity(0.36 - i * 0.07))
                context.DrawEllipse(accent, null, At(Progress - i * 0.035), 5.5 - i * 0.6, 5.5 - i * 0.6);
        }
        context.DrawEllipse(PlanetBrush ?? accent, null, At(Progress), 5.5, 5.5);
    }
}
