using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// Attached behavior that resets any <see cref="Slider"/> to its default value on left double-click.
/// Uses an explicit <see cref="DefaultValueProperty"/> when specified, or falls back to
/// the slider's initial value captured when it first attaches to the visual tree.
/// </summary>
public static class SliderReset
{
    private sealed class InitialValueBox(double value)
    {
        public double Value { get; } = value;
    }

    private static readonly ConditionalWeakTable<Slider, InitialValueBox> InitialValues = new();

    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<Slider, bool>("Enabled", typeof(SliderReset));

    public static readonly AttachedProperty<double> DefaultValueProperty =
        AvaloniaProperty.RegisterAttached<Slider, double>("DefaultValue", typeof(SliderReset), double.NaN);

    static SliderReset()
    {
        EnabledProperty.Changed.AddClassHandler<Slider>(OnStateChanged);
        DefaultValueProperty.Changed.AddClassHandler<Slider>(OnStateChanged);
    }

    public static bool GetEnabled(Slider element) => element.GetValue(EnabledProperty);
    public static void SetEnabled(Slider element, bool value) => element.SetValue(EnabledProperty, value);

    public static double GetDefaultValue(Slider element) => element.GetValue(DefaultValueProperty);
    public static void SetDefaultValue(Slider element, double value) => element.SetValue(DefaultValueProperty, value);

    private static void OnStateChanged(Slider slider, AvaloniaPropertyChangedEventArgs e)
    {
        slider.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
        slider.AttachedToVisualTree -= OnAttachedToVisualTree;

        bool active = GetEnabled(slider) || !double.IsNaN(GetDefaultValue(slider));
        if (active)
        {
            slider.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            slider.AttachedToVisualTree += OnAttachedToVisualTree;

            if (slider.IsAttachedToVisualTree())
                CaptureInitialValue(slider);
        }
    }

    private static void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Slider slider)
            CaptureInitialValue(slider);
    }

    private static void CaptureInitialValue(Slider slider)
    {
        if (!InitialValues.TryGetValue(slider, out _))
            InitialValues.Add(slider, new InitialValueBox(slider.Value));
    }

    private static void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Slider slider || !slider.IsEnabled)
            return;

        if (e.ClickCount != 2)
            return;

        var point = e.GetCurrentPoint(slider);
        if (!point.Properties.IsLeftButtonPressed)
            return;

        double target = GetDefaultValue(slider);
        if (double.IsNaN(target))
        {
            if (!InitialValues.TryGetValue(slider, out var box))
                return;
            target = box.Value;
        }

        target = Math.Clamp(target, slider.Minimum, slider.Maximum);
        slider.SetCurrentValue(RangeBase.ValueProperty, target);
        e.Handled = true;
    }
}
