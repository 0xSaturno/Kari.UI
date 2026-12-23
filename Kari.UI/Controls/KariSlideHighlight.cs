using System;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// Attached behavior for a container of <see cref="Button"/>s where one carries the <c>active</c> class:
/// when another becomes active, its highlight slides over from the previous one. Buttons never move,
/// and groups without an active button (plain action buttons) are unaffected.
/// </summary>
public static class KariSlideHighlight
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(160);

    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Enabled", typeof(KariSlideHighlight));

    private static readonly AttachedProperty<Slider?> SliderProperty =
        AvaloniaProperty.RegisterAttached<Control, Slider?>("Slider", typeof(KariSlideHighlight));

    static KariSlideHighlight()
    {
        EnabledProperty.Changed.AddClassHandler<Control>((group, e) =>
        {
            if (e.NewValue is not true || group.GetValue(SliderProperty) != null) return;
            var slider = new Slider(group);
            group.SetValue(SliderProperty, slider);
            if (group.IsLoaded) slider.Hook();
            else group.Loaded += (_, _) => slider.Hook();
        });
    }

    public static bool GetEnabled(Control element) => element.GetValue(EnabledProperty);
    public static void SetEnabled(Control element, bool value) => element.SetValue(EnabledProperty, value);

    // shortcut: buttons are found once, on first load; re-scan if a group ever adds buttons at runtime.
    private sealed class Slider(Control group)
    {
        private Button[]? _buttons;
        private Button? _active;
        private bool _queued;
        private Border? _bar;
        private Action? _finish;

        public void Hook()
        {
            if (_buttons != null) return;
            _buttons = group.GetVisualDescendants().OfType<Button>().ToArray();
            _active = FindActive();
            foreach (var button in _buttons)
                button.Classes.CollectionChanged += (_, _) => Queue();
        }

        private Button? FindActive() => _buttons!.FirstOrDefault(b => b.Classes.Contains("active"));

        // Bindings flip the old and new button one after the other; look once both are done, before the next frame.
        private void Queue()
        {
            if (_queued) return;
            _queued = true;
            Dispatcher.UIThread.Post(() =>
            {
                _queued = false;
                var next = FindActive();
                if (next == _active) return;
                var previous = _active;
                _active = next;
                if (previous != null && next != null) Slide(previous, next);
                else _finish?.Invoke();
            }, DispatcherPriority.Send);
        }

        private async void Slide(Button previous, Button next)
        {
            Rect? inFlight = _bar is { } old ? new Rect(Canvas.GetLeft(old), 0, old.Width, 0) : null;
            _finish?.Invoke();

            if (!group.IsEffectivelyVisible || !previous.IsEffectivelyVisible || !next.IsEffectivelyVisible) return;
            if (AdornerLayer.GetAdornerLayer(group) is not { } layer) return;
            if (Presenter(previous) is not { } from || Presenter(next) is not { } to) return;

            group.UpdateLayout(); // the active style may change text weight, and with it the widths
            if (from.TranslatePoint(default, group) is not { } start || to.TranslatePoint(default, group) is not { } end) return;
            double startLeft = inFlight?.X ?? start.X, startWidth = inFlight?.Width ?? from.Bounds.Width;

            // Without transitions both buttons snap to their final look, which the bar then copies.
            from.Transitions = null;
            to.Transitions = null;
            var bar = new Border
            {
                Width = startWidth,
                Height = to.Bounds.Height,
                Background = to.Background,
                BorderBrush = to.BorderBrush,
                BorderThickness = to.BorderThickness,
                CornerRadius = to.CornerRadius
            };
            Canvas.SetLeft(bar, startLeft);
            Canvas.SetTop(bar, end.Y);
            to.Background = null;
            to.BorderBrush = null;

            var host = new Canvas { IsHitTestVisible = false, Children = { bar } };
            AdornerLayer.SetAdornedElement(host, group);
            layer.Children.Add(host);

            var cts = new CancellationTokenSource();
            _bar = bar;
            bool done = false;
            _finish = Finish;

            // Called when the slide ends or a newer one replaces it, whichever is first.
            void Finish()
            {
                if (done) return;
                done = true;
                _finish = null;
                _bar = null;
                layer.Children.Remove(host);
                to.ClearValue(ContentPresenter.BackgroundProperty);
                to.ClearValue(ContentPresenter.BorderBrushProperty);
                to.ClearValue(Animatable.TransitionsProperty);
                from.ClearValue(Animatable.TransitionsProperty);
                cts.Cancel();
            }

            var animation = new Animation
            {
                Duration = Duration,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    Frame(0, startLeft, startWidth),
                    Frame(1, end.X, to.Bounds.Width)
                }
            };

            try
            {
                await animation.RunAsync(bar, cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Replaced by a newer slide
            }

            Finish();
        }

        private static KeyFrame Frame(double cue, double left, double width) => new()
        {
            Cue = new Cue(cue),
            Setters = { new Setter(Canvas.LeftProperty, left), new Setter(Layoutable.WidthProperty, width) }
        };

        private static ContentPresenter? Presenter(Button button) =>
            button.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(p => p.Name == "PART_ContentPresenter");
    }
}
