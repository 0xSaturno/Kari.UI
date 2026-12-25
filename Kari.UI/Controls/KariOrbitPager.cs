using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>
/// Slide selector of the Carousel, usable on its own. The slides are planets on one line and the selected one gets the ring and
/// moon of <see cref="KariSpinner"/>, or with <see cref="Moons"/> they are moons around one planet with the selected one in front.
/// Click a slide, or use the arrow keys, Home and End.
/// Standing up (<see cref="Orientation"/>) it spreads the slides over its height, which marks the selected row of an orbitList ListBox.
/// </summary>
public class KariOrbitPager : TemplatedControl
{
    private const double Spacing = 40, SystemSize = 24, DotRadius = 2.8, PlanetRadius = SystemSize * 0.195, HitRadius = 16;

    public static readonly StyledProperty<int> SlideCountProperty =
        AvaloniaProperty.Register<KariOrbitPager, int>(nameof(SlideCount));

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<KariOrbitPager, int>(nameof(SelectedIndex), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> MoonsProperty =
        AvaloniaProperty.Register<KariOrbitPager, bool>(nameof(Moons));

    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<KariOrbitPager, Orientation>(nameof(Orientation));

    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<KariOrbitPager, double>(nameof(Position));

    public static readonly StyledProperty<double> TurnProperty =
        AvaloniaProperty.Register<KariOrbitPager, double>(nameof(Turn));

    /// <summary>
    /// Whether the moon goes around once more after it lands. Inherited: set it on one control, or on a window for all that draw
    /// their selection with this pager (ListBox.orbitList, Carousel, TableView, PipsPager.orbit).
    /// </summary>
    public static readonly AttachedProperty<bool> LandingOrbitProperty =
        AvaloniaProperty.RegisterAttached<KariOrbitPager, Control, bool>("LandingOrbit", defaultValue: true, inherits: true);

    public static bool GetLandingOrbit(Control element) => element.GetValue(LandingOrbitProperty);
    public static void SetLandingOrbit(Control element, bool value) => element.SetValue(LandingOrbitProperty, value);

    public static readonly StyledProperty<IBrush?> TrackBrushProperty = KariSpinner.TrackBrushProperty.AddOwner<KariOrbitPager>();
    public static readonly StyledProperty<IBrush?> PlanetBrushProperty = KariSpinner.PlanetBrushProperty.AddOwner<KariOrbitPager>();
    public static readonly StyledProperty<IBrush?> DotBrushProperty = AvaloniaProperty.Register<KariOrbitPager, IBrush?>(nameof(DotBrush));

    public static readonly DirectProperty<KariOrbitPager, bool> HasPreviousProperty =
        AvaloniaProperty.RegisterDirect<KariOrbitPager, bool>(nameof(HasPrevious), o => o.HasPrevious);

    public static readonly DirectProperty<KariOrbitPager, bool> HasNextProperty =
        AvaloniaProperty.RegisterDirect<KariOrbitPager, bool>(nameof(HasNext), o => o.HasNext);

    public int SlideCount { get => GetValue(SlideCountProperty); set => SetValue(SlideCountProperty, value); }
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    public bool Moons { get => GetValue(MoonsProperty); set => SetValue(MoonsProperty, value); }

    /// <summary>The direction of the line. <see cref="Moons"/> has no line and is for the default direction only.</summary>
    public Orientation Orientation { get => GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    /// <summary>Where the selection is drawn. Follows <see cref="SelectedIndex"/>, animated by the theme.</summary>
    public double Position { get => GetValue(PositionProperty); private set => SetValue(PositionProperty, value); }
    /// <summary>Degrees the moon has gone around a planet it landed on. Its transition starts when the flight ends.</summary>
    public double Turn { get => GetValue(TurnProperty); private set => SetValue(TurnProperty, value); }

    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? PlanetBrush { get => GetValue(PlanetBrushProperty); set => SetValue(PlanetBrushProperty, value); }
    public IBrush? DotBrush { get => GetValue(DotBrushProperty); set => SetValue(DotBrushProperty, value); }

    public bool HasPrevious { get => _hasPrevious; private set => SetAndRaise(HasPreviousProperty, ref _hasPrevious, value); }
    public bool HasNext { get => _hasNext; private set => SetAndRaise(HasNextProperty, ref _hasNext, value); }

    private bool _hasPrevious, _hasNext;
    private double _from, _target, _weave, _turnEnd;
    private int _hovered = -1;
    private double _firstRow, _rowHeight;

    static KariOrbitPager()
    {
        FocusableProperty.OverrideDefaultValue<KariOrbitPager>(true);
        AffectsMeasure<KariOrbitPager>(SlideCountProperty, MoonsProperty, OrientationProperty);
        AffectsRender<KariOrbitPager>(SlideCountProperty, SelectedIndexProperty, MoonsProperty, OrientationProperty, PositionProperty, TurnProperty, IsFocusedProperty,
            ForegroundProperty, TrackBrushProperty, PlanetBrushProperty, DotBrushProperty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedIndexProperty)
        {
            if (SelectedIndex >= 0 && SelectedIndex != _target)
            {
                // The next flight goes on from the angle this one has reached
                double angle = _weave * Left;
                _weave = angle < 180 ? angle + 360 : angle;
                _from = Position;
                Position = _target = SelectedIndex;
                if (GetLandingOrbit(this))
                    Turn = _turnEnd = Math.Ceiling((Turn + 180) / 360) * 360; // quick changes in a row share a round
            }
            (ControlAutomationPeer.FromElement(this) as KariRangeAutomationPeer)?.RaiseValueChanged(change.GetOldValue<int>() + 1, SelectedIndex + 1);
        }
        if (change.Property == SelectedIndexProperty || change.Property == SlideCountProperty)
        {
            HasPrevious = SelectedIndex > 0;
            HasNext = SelectedIndex < SlideCount - 1;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariRangeAutomationPeer(
        this, AutomationControlType.Slider, () => $"Slide {SelectedIndex + 1} of {SlideCount}",
        () => (SelectedIndex + 1, 1, Math.Max(1, SlideCount), 1), value => Select((int)value - 1));

    private void Select(int index)
    {
        if (SlideCount > 0)
            SetCurrentValue(SelectedIndexProperty, Math.Clamp(index, 0, SlideCount - 1));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
        int? index = e.Key switch
        {
            Key.Left or Key.Up => SelectedIndex - 1,
            Key.Right or Key.Down => SelectedIndex + 1,
            Key.Home => 0,
            Key.End => SlideCount - 1,
            _ => null
        };
        if (index is not { } picked) return;
        Select(picked);
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || SlideAt(e.GetPosition(this)) is not (>= 0 and var index)) return;
        Select(index);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hover(SlideAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(-1);
    }

    private void Hover(int index)
    {
        if (_hovered == index) return;
        _hovered = index;
        InvalidateVisual();
    }

    private int SlideAt(Point point)
    {
        int nearest = -1;
        double best = HitRadius;
        for (int i = 0; i < SlideCount; i++)
        {
            var spot = SpotOf(i);
            double distance = Math.Sqrt(Math.Pow(spot.X - point.X, 2) + Math.Pow(spot.Y - point.Y, 2));
            if (distance > best) continue;
            best = distance;
            nearest = i;
        }
        return nearest;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        base.MeasureOverride(availableSize);
        // Over a list it takes the height of the rows
        if (Upright) return new Size(SystemSize, TemplatedParent is ItemsControl ? 0 : Math.Min(availableSize.Height, SlideCount * Spacing));
        if (SlideCount < 2) return default;
        return Moons
            ? new Size(Math.Min(availableSize.Width, 188), 50)
            : new Size(Math.Min(availableSize.Width, SlideCount * Spacing), 32);
    }

    /// <summary>The part of the flight that is still ahead, from 1 to 0.</summary>
    private double Left => Math.Abs(_from - _target) < 0.001 ? 0 : Math.Clamp((Position - _target) / (_from - _target), 0, 1);

    // Turning while it flies takes the moon from side to side around the planets. After the landing it goes around once more, unless LandingOrbit is off.
    private double MoonAngle => 45 + _weave * Left - Turn;

    private bool Upright => Orientation == Orientation.Vertical;

    private Size Orbit => new(Math.Min(86, Bounds.Width * 0.5 - 8), 17);

    private double AngleOf(double index) => Math.PI / 2 - (index - Position) * 2 * Math.PI / SlideCount;

    // On the line the slides move closer together when there is no room for the normal spacing
    private Point SpotOf(double index)
    {
        var center = new Rect(Bounds.Size).Center;
        if (Moons)
            return center + new Point(Orbit.Width * Math.Cos(AngleOf(index)), Orbit.Height * Math.Sin(AngleOf(index)));
        if (Upright)
            return new Point(center.X, _firstRow + (index + 0.5) * _rowHeight);
        return center + new Point((index - (SlideCount - 1) * 0.5) * Math.Min(Spacing, Bounds.Width / SlideCount), 0);
    }

    // A list only guesses the height of the rows it has not made yet, so its size does not tell where the rows are. A row does.
    private void FindRows()
    {
        (_firstRow, _rowHeight) = (0, Bounds.Height / SlideCount);
        if (TemplatedParent is not ItemsControl list || list.GetRealizedContainers().FirstOrDefault(r => r.Bounds.Height > 0) is not { } row) return;
        _rowHeight = row.Bounds.Height;
        _firstRow = row.Bounds.Y - list.IndexFromContainer(row) * _rowHeight;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (SlideCount < (Upright ? 1 : 2)) return;
        if (Upright) FindRows();

        var accent = Foreground ?? Brushes.SkyBlue;
        var track = Classes.Contains(":focus-visible") ? accent : TrackBrush ?? Brushes.Gray;
        var line = new Pen(track, 1);

        if (Moons)
        {
            var center = new Rect(Bounds.Size).Center;
            context.DrawEllipse(null, line, center, Orbit.Width, Orbit.Height);
            KariSpinner.DrawHalo(context, center, 6.5, accent);
            context.DrawEllipse(PlanetBrush ?? accent, null, center, 6.5, 6.5);
        }
        else if (SelectedIndex < 0)
        {
            context.DrawLine(line, SpotOf(0), SpotOf(SlideCount - 1));
        }
        else
        {
            var spot = SpotOf(Position);
            double ring = KariSpinner.DrawOrbit(context, spot, SystemSize, MoonAngle, 0, 1.25, accent, track, Left > 0 || Turn < _turnEnd ? 1 : 0.45);
            KariSpinner.DrawHalo(context, spot, PlanetRadius, accent);
            Point first = SpotOf(0), last = SpotOf(SlideCount - 1), edge = Upright ? new Point(0, ring) : new Point(ring, 0);
            if (spot.X + spot.Y - ring > first.X + first.Y) context.DrawLine(line, first, spot - edge);
            if (spot.X + spot.Y + ring < last.X + last.Y) context.DrawLine(line, spot + edge, last);
        }

        for (int i = 0; i < SlideCount; i++)
        {
            double near = SelectedIndex < 0 ? 0 : Math.Max(0, 1 - Math.Abs(i - Position));
            double depth = Moons ? (Math.Sin(AngleOf(i)) + 1) * 0.5 : 0;
            double radius = Moons ? 2 + 1.6 * depth + 1.4 * near : DotRadius + (PlanetRadius - DotRadius) * near;
            if (i == _hovered) radius += 0.8;
            using (context.PushOpacity(Moons ? 0.45 + 0.55 * depth : 1))
                context.DrawEllipse(DotBrush, null, SpotOf(i), radius, radius);
            using (context.PushOpacity(near))
                context.DrawEllipse(Moons ? accent : PlanetBrush ?? accent, null, SpotOf(i), radius, radius);
        }
    }
}
