using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;

namespace Kari.UI.Controls;

/// <summary>
/// Tool menu at the pointer: the actions burst out of a planet as its moons, and moving toward one is enough to choose it.
/// Put it last in the window's root panel. <see cref="Open(PointerPressedEventArgs)"/> from a PointerPressed handler lets the user
/// hold, move and release; without a move it stays open for a click. Left and Right choose, Enter runs, Escape closes.
/// Best with up to eight actions.
/// </summary>
[TemplatePart("PART_Space", typeof(Canvas))]
[TemplatePart("PART_System", typeof(Panel))]
[TemplatePart("PART_Icon", typeof(PathIcon))]
[TemplatePart("PART_Title", typeof(TextBlock))]
[PseudoClasses(":open", ":choosing")]
public class KariOrbitMenu : TemplatedControl
{
    private const double MoonSize = 38, Threshold = 24;
    private static readonly TimeSpan CloseTime = TimeSpan.FromMilliseconds(180);

    public static readonly StyledProperty<IEnumerable<KariCommand>?> CommandsProperty = KariCommandPalette.CommandsProperty.AddOwner<KariOrbitMenu>();

    public static readonly StyledProperty<KariCommand?> SelectedProperty =
        AvaloniaProperty.Register<KariOrbitMenu, KariCommand?>(nameof(Selected), defaultBindingMode: BindingMode.TwoWay);

    public static readonly DirectProperty<KariOrbitMenu, bool> IsOpenProperty =
        AvaloniaProperty.RegisterDirect<KariOrbitMenu, bool>(nameof(IsOpen), o => o.IsOpen);

    public IEnumerable<KariCommand>? Commands { get => GetValue(CommandsProperty); set => SetValue(CommandsProperty, value); }

    /// <summary>The last action that ran, marked in the menu: the current tool of a tool menu. Set it to null after a run to mark none.</summary>
    public KariCommand? Selected { get => GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }
    public bool IsOpen { get => _isOpen; private set => SetAndRaise(IsOpenProperty, ref _isOpen, value); }

    private bool _isOpen, _held;
    private Canvas? _space;
    private Panel? _system;
    private PathIcon? _icon;
    private TextBlock? _title;
    private (KariCommand Command, Button Moon)[] _moons = [];
    private int _aimed = -1;
    private Point _center;
    private IInputElement? _focusedBefore;
    private IDisposable? _hiding;

    static KariOrbitMenu() => FocusableProperty.OverrideDefaultValue<KariOrbitMenu>(true);

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Menu, () => "Tools", () => IsOpen);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _space = e.NameScope.Find<Canvas>("PART_Space");
        _system = e.NameScope.Find<Panel>("PART_System");
        _icon = e.NameScope.Find<PathIcon>("PART_Icon");
        _title = e.NameScope.Find<TextBlock>("PART_Title");
    }

    /// <summary>Opens at the pointer. Releasing the button over an action runs it.</summary>
    public void Open(PointerPressedEventArgs e)
    {
        Open(e.GetPosition(this));
        if (!IsOpen) return;
        _held = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    /// <summary>Opens around a point of this control, or as near to it as the menu fits.</summary>
    public void Open(Point center)
    {
        ApplyTemplate();
        if (_space == null || _system == null || Commands?.ToArray() is not { Length: > 0 } commands) return;

        _hiding?.Dispose();
        if (!IsOpen) _focusedBefore = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        foreach (var (_, moon) in _moons) _system.Children.Remove(moon);

        double radius = Math.Max(74, commands.Length * (MoonSize + 8) / (2 * Math.PI));
        double side = radius + MoonSize * 0.75, below = side + 26; // the title is below
        _center = new Point(
            Math.Clamp(center.X, side, Math.Max(side, Bounds.Width - side)),
            Math.Clamp(center.Y, side, Math.Max(side, Bounds.Height - below)));
        _system.Width = _system.Height = radius * 2;
        Canvas.SetLeft(_system, _center.X - radius);
        Canvas.SetTop(_system, _center.Y - radius);

        _moons = commands.Select(c => (c, NewMoon(c))).ToArray();
        _system.Children.AddRange(_moons.Select(m => m.Moon));
        _space.IsVisible = _space.IsHitTestVisible = true;
        for (int i = 0; i < _moons.Length; i++)
        {
            double angle = 2 * Math.PI * i / _moons.Length - Math.PI / 2;
            _moons[i].Moon.Transitions = Flight(TimeSpan.FromMilliseconds(380), TimeSpan.FromMilliseconds(i * 18), new SplineEasing { X1 = 0.34, Y1 = 1.56, X2 = 0.64, Y2 = 1 });
            Place(_moons[i].Moon, radius * Math.Cos(angle), radius * Math.Sin(angle), 1, 1);
        }

        _held = false;
        IsOpen = true;
        PseudoClasses.Set(":open", true);
        Aim(-1);
        Focus();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = _held = false;
        PseudoClasses.Set(":open", false);
        foreach (var (_, moon) in _moons)
        {
            moon.Transitions = Flight(CloseTime, TimeSpan.Zero, new CubicEaseIn());
            Place(moon, 0, 0, 0.2, 0);
        }
        _space!.IsHitTestVisible = false;
        _hiding = DispatcherTimer.RunOnce(() => _space.IsVisible = false, CloseTime);
        _focusedBefore?.Focus();
        _focusedBefore = null;
    }

    private Button NewMoon(KariCommand command)
    {
        var moon = new Button
        {
            Content = command.Icon is { } icon ? new PathIcon { Data = icon } : command.Title[..Math.Min(1, command.Title.Length)],
            IsEnabled = command.CanRun?.Invoke() != false,
            Width = MoonSize,
            Height = MoonSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(moon, command.Title);
        moon.Classes.Set("current", command == Selected);
        moon.Click += (_, _) => Run(command); // for screen readers: the menu itself takes the pointer
        Place(moon, 0, 0, 0.2, 0);
        return moon;
    }

    private static void Place(Button moon, double x, double y, double scale, double opacity)
    {
        moon.RenderTransform = TransformOperations.Parse(string.Create(CultureInfo.InvariantCulture, $"translate({x:0.##}px,{y:0.##}px) scale({scale})"));
        moon.Opacity = opacity;
    }

    private static Transitions Flight(TimeSpan duration, TimeSpan delay, Easing easing) =>
    [
        new TransformOperationsTransition { Property = RenderTransformProperty, Duration = duration, Delay = delay, Easing = easing },
        new DoubleTransition { Property = OpacityProperty, Duration = duration / 2, Delay = delay }
    ];

    private void Aim(int index)
    {
        _aimed = index >= 0 && _moons[index].Moon.IsEnabled ? index : -1;
        for (int i = 0; i < _moons.Length; i++) _moons[i].Moon.Classes.Set("aimed", i == _aimed);
        var shown = _aimed >= 0 ? _moons[_aimed].Command : null;
        PseudoClasses.Set(":choosing", shown != null);
        if (_title != null && shown != null) _title.Text = shown.Title;
        if (_icon != null) _icon.Data = (shown ?? Selected)?.Icon;
    }

    private int MoonToward(Point point)
    {
        var away = point - _center;
        if (Math.Sqrt(away.X * away.X + away.Y * away.Y) < Threshold) return -1;
        double turn = Math.Atan2(away.Y, away.X) / (2 * Math.PI) + 0.25;
        return ((int)Math.Round(turn * _moons.Length) + _moons.Length) % _moons.Length;
    }

    private void Run(KariCommand command)
    {
        Close(); // first, so that an action which moves the focus keeps it
        SetCurrentValue(SelectedProperty, command);
        command.Run();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (IsOpen) Aim(MoonToward(e.GetPosition(this)));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsOpen) return;
        e.Handled = true;
        Aim(MoonToward(e.GetPosition(this)));
        if (_aimed >= 0) Run(_moons[_aimed].Command);
        else Close();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_held) return;
        _held = false;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (_aimed >= 0) Run(_moons[_aimed].Command);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _held = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!IsOpen) return;
        e.Handled = true;
        int step = e.Key switch { Key.Right or Key.Down => 1, Key.Left or Key.Up => -1, _ => 0 };
        if (e.Key == Key.Escape) Close();
        else if (e.Key is Key.Enter or Key.Space && _aimed >= 0) Run(_moons[_aimed].Command);
        else if (step != 0)
        {
            int next = _aimed < 0 ? (step > 0 ? -1 : 0) : _aimed;
            for (int tries = 0; tries < _moons.Length; tries++)
            {
                next = (next + step + _moons.Length) % _moons.Length;
                if (!_moons[next].Moon.IsEnabled) continue;
                Aim(next);
                break;
            }
        }
    }
}
