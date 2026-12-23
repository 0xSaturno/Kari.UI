using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// Attached behavior that plays a skewed specular light sweep across any clicked <see cref="Button"/>
/// in the adorner layer, clipped to its rounded corners (or an inner child <see cref="Border"/> class).
/// </summary>
public static class KariSweepEffect
{
    private const double MinBarWidth = 14;
    private const double MaxBarWidth = 26;

    private static readonly List<(AdornerLayer Layer, Control Host, CancellationTokenSource Cts)> ActiveSweeps = new();
    private static readonly IBrush DefaultSweepBrush = new SolidColorBrush(Colors.White, 0.7);

    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<Button, bool>("Enabled", typeof(KariSweepEffect));

    public static readonly AttachedProperty<string?> TargetClassProperty =
        AvaloniaProperty.RegisterAttached<Button, string?>("TargetClass", typeof(KariSweepEffect));

    public static readonly AttachedProperty<IBrush?> BrushProperty =
        AvaloniaProperty.RegisterAttached<Button, IBrush?>("Brush", typeof(KariSweepEffect));

    public static readonly AttachedProperty<TimeSpan> DurationProperty =
        AvaloniaProperty.RegisterAttached<Button, TimeSpan>("Duration", typeof(KariSweepEffect), TimeSpan.FromMilliseconds(500));

    static KariSweepEffect()
    {
        Button.ClickEvent.AddClassHandler<Button>(OnButtonClick, RoutingStrategies.Bubble, handledEventsToo: false);
    }

    public static bool GetEnabled(Button element) => element.GetValue(EnabledProperty);
    public static void SetEnabled(Button element, bool value) => element.SetValue(EnabledProperty, value);

    public static string? GetTargetClass(Button element) => element.GetValue(TargetClassProperty);
    public static void SetTargetClass(Button element, string? value) => element.SetValue(TargetClassProperty, value);

    public static IBrush? GetBrush(Button element) => element.GetValue(BrushProperty);
    public static void SetBrush(Button element, IBrush? value) => element.SetValue(BrushProperty, value);

    public static TimeSpan GetDuration(Button element) => element.GetValue(DurationProperty);
    public static void SetDuration(Button element, TimeSpan value) => element.SetValue(DurationProperty, value);

    /// <summary>
    /// Immediately stops and removes any in-flight adorner sweeps (e.g. when switching views).
    /// </summary>
    public static void CancelAll()
    {
        for (int i = ActiveSweeps.Count - 1; i >= 0; i--)
        {
            var (layer, host, cts) = ActiveSweeps[i];
            layer.Children.Remove(host);
            try { cts.Cancel(); } catch { }
        }
        ActiveSweeps.Clear();
    }

    private static void OnButtonClick(Button button, RoutedEventArgs e)
    {
        if (!GetEnabled(button)) return;

        var brush = GetBrush(button);
        var duration = GetDuration(button);
        var targetClass = GetTargetClass(button);

        if (!string.IsNullOrWhiteSpace(targetClass))
        {
            var childBorder = button.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.Classes.Contains(targetClass));
            if (childBorder != null)
            {
                Play(childBorder, childBorder.CornerRadius, brush, duration);
                return;
            }
        }

        Play(button, button.CornerRadius, brush, duration);
    }

    public static async void Play(Control target, CornerRadius cornerRadius, IBrush? brush = null, TimeSpan? duration = null)
    {
        if (!target.IsEffectivelyVisible) return;
        if (AdornerLayer.GetAdornerLayer(target) is not { } layer) return;

        var height = target.Bounds.Height;
        var width = target.Bounds.Width;
        if (width <= 0 || height <= 0) return;

        IBrush sweepBrush = brush
            ?? (target.TryFindResource("KariSweepBrush", out var res) && res is IBrush tokenBrush ? tokenBrush : DefaultSweepBrush);

        var barWidth = Math.Clamp(width * 0.12, MinBarWidth, MaxBarWidth);

        var bar = new Border
        {
            Width = barWidth,
            Height = height * 2,
            Background = sweepBrush,
            RenderTransform = new SkewTransform(-35, 0),
            IsHitTestVisible = false
        };
        Canvas.SetTop(bar, -height / 2);

        var host = new Border
        {
            ClipToBounds = true,
            CornerRadius = cornerRadius,
            IsHitTestVisible = false,
            Child = new Canvas { Children = { bar } }
        };
        AdornerLayer.SetAdornedElement(host, target);
        layer.Children.Add(host);

        var cts = new CancellationTokenSource();
        var entry = (layer, (Control)host, cts);
        ActiveSweeps.Add(entry);

        void OnDetached(object? s, VisualTreeAttachmentEventArgs args)
        {
            layer.Children.Remove(host);
            try { cts.Cancel(); } catch { }
        }
        target.DetachedFromVisualTree += OnDetached;

        var animation = new Animation
        {
            Duration = duration ?? TimeSpan.FromMilliseconds(500),
            Easing = new SineEaseOut(),
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Canvas.LeftProperty, -barWidth - height) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Canvas.LeftProperty, width + height) } }
            }
        };

        try
        {
            await animation.RunAsync(bar, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Sweep interrupted cleanly
        }
        finally
        {
            target.DetachedFromVisualTree -= OnDetached;
            layer.Children.Remove(host);
            ActiveSweeps.Remove(entry);
            cts.Dispose();
        }
    }
}
