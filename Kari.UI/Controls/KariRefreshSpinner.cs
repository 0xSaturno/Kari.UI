using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// The <see cref="KariSpinner"/> of a RefreshContainer. The moon orbits with the pull and falls into the planet once it is far enough
/// to let go; then it shoots back out and keeps orbiting until the refresh is done. RequestRefresh() plays all of it too, while the
/// refresh is already running.
/// </summary>
[PseudoClasses(":pending")]
public class KariRefreshSpinner : KariSpinner
{
    /// <summary>Avalonia refreshes once the pull reaches this part of the indicator's size.</summary>
    private const double PullRatio = 0.8;

    /// <summary>There is no room for a text next to the spinner when it sits beside the list.</summary>
    public static readonly FuncValueConverter<PullDirection, bool> HasRoomForText = new(IsVertical);

    /// <summary>The pull that is played when the refresh starts from code.</summary>
    private static readonly StyledProperty<double> PlayedPullProperty = AvaloniaProperty.Register<KariRefreshSpinner, double>("PlayedPull");

    private RefreshVisualizerState? State => _visualizer?.GetValue(RefreshVisualizer.RefreshVisualizerStateProperty);

    private RefreshContainer? _container;
    private RefreshVisualizer? _visualizer;

    public KariRefreshSpinner() => IsActive = false;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _container = this.FindAncestorOfType<RefreshContainer>();
        _visualizer = this.FindAncestorOfType<RefreshVisualizer>();
        _container?.AddHandler(Gestures.PullGestureEvent, OnPull, RoutingStrategies.Bubble, handledEventsToo: true);
        if (_visualizer != null)
            _visualizer.PropertyChanged += OnVisualizerChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _container?.RemoveHandler(Gestures.PullGestureEvent, OnPull);
        if (_visualizer != null)
            _visualizer.PropertyChanged -= OnVisualizerChanged;
        _container = null;
        _visualizer = null;
    }

    private static bool IsVertical(PullDirection direction) => direction is PullDirection.TopToBottom or PullDirection.BottomToTop;

    private void OnPull(object? sender, PullGestureEventArgs e)
    {
        if (_visualizer == null || State == RefreshVisualizerState.Refreshing) return;
        bool vertical = IsVertical(e.PullDirection);
        double size = vertical ? _visualizer.Bounds.Height : _visualizer.Bounds.Width;
        double pull = Math.Clamp((vertical ? e.Delta.Y : e.Delta.X) / Math.Max(1, size * PullRatio), 0, 1);
        Transitions = null;
        ShowPull(pull);
    }

    private void ShowPull(double pull)
    {
        double fall = Math.Clamp((pull - 0.55) / 0.45, 0, 1);
        fall = fall * fall * (3 - 2 * fall);
        Merge = fall;
        Angle = (Clockwise ? 1 : -1) * (360 * pull + 150 * fall);
    }

    private void OnVisualizerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != RefreshVisualizer.RefreshVisualizerStateProperty) return;
        PseudoClasses.Set(":pending", State == RefreshVisualizerState.Pending);

        if (State != RefreshVisualizerState.Refreshing)
            IsActive = false;
        else if (e.GetOldValue<RefreshVisualizerState>() == RefreshVisualizerState.Pending)
            Release(TimeSpan.Zero);
        else
        {
            // RequestRefresh() from code: nobody pulled, so the spinner plays that part itself
            Transitions = null;
            SetValue(PlayedPullProperty, 0);
            Transitions = [new DoubleTransition { Property = PlayedPullProperty, Duration = TimeSpan.FromSeconds(0.7), Easing = new SineEaseInOut() }];
            SetValue(PlayedPullProperty, 1);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PlayedPullProperty) return;
        double pull = change.GetNewValue<double>();
        ShowPull(pull);
        if (pull < 1 || State != RefreshVisualizerState.Refreshing) return;
        PseudoClasses.Set(":pending", true);
        Release(TimeSpan.FromSeconds(0.2));
    }

    /// <summary>The moon shoots out of the planet and keeps orbiting.</summary>
    private void Release(TimeSpan delay)
    {
        Transitions = null;
        Merge = 1;
        // Not the SplineEasing constructor: in Avalonia 11.2.3 it writes y2 over y1, which removes the overshoot
        Transitions = [new DoubleTransition { Property = MergeProperty, Delay = delay, Duration = TimeSpan.FromSeconds(0.42), Easing = new SplineEasing { X1 = 0.34, Y1 = 1.56, X2 = 0.64, Y2 = 1 } }];
        Merge = 0;
        IsActive = true;
    }
}
