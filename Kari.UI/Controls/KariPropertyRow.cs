using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

namespace Kari.UI.Controls;

/// <summary>
/// One number of an inspector: label, <see cref="ScrubNumberBox"/>, a button that goes back to <see cref="DefaultValue"/> while the value
/// differs from it, and a keyframe diamond when <see cref="KeyCommand"/> is set. An animated property has an orbit around its diamond.
/// </summary>
[TemplatePart("PART_Box", typeof(ScrubNumberBox))]
[TemplatePart("PART_ResetButton", typeof(Button))]
[PseudoClasses(":modified")]
public class KariPropertyRow : TemplatedControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<KariPropertyRow, string?>(nameof(Label));

    public static readonly StyledProperty<double> ValueProperty =
        ScrubNumberBox.ValueProperty.AddOwner<KariPropertyRow>();

    public static readonly StyledProperty<double> DefaultValueProperty =
        AvaloniaProperty.Register<KariPropertyRow, double>(nameof(DefaultValue), double.NaN);

    public static readonly StyledProperty<double> StepProperty = ScrubNumberBox.StepProperty.AddOwner<KariPropertyRow>();
    public static readonly StyledProperty<string> FormatStringProperty = ScrubNumberBox.FormatStringProperty.AddOwner<KariPropertyRow>();
    public static readonly StyledProperty<string> SuffixProperty = ScrubNumberBox.SuffixProperty.AddOwner<KariPropertyRow>();
    public static readonly StyledProperty<double> MinimumProperty = ScrubNumberBox.MinimumProperty.AddOwner<KariPropertyRow>();
    public static readonly StyledProperty<double> MaximumProperty = ScrubNumberBox.MaximumProperty.AddOwner<KariPropertyRow>();

    public static readonly StyledProperty<ICommand?> KeyCommandProperty = AvaloniaProperty.Register<KariPropertyRow, ICommand?>(nameof(KeyCommand));
    public static readonly StyledProperty<object?> KeyCommandParameterProperty = AvaloniaProperty.Register<KariPropertyRow, object?>(nameof(KeyCommandParameter));
    public static readonly StyledProperty<bool> HasKeyProperty = AvaloniaProperty.Register<KariPropertyRow, bool>(nameof(HasKey));
    public static readonly StyledProperty<bool> IsAnimatedProperty = AvaloniaProperty.Register<KariPropertyRow, bool>(nameof(IsAnimated));

    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    /// <summary>What the reset button goes back to. NaN, the default, shows no button.</summary>
    public double DefaultValue { get => GetValue(DefaultValueProperty); set => SetValue(DefaultValueProperty, value); }
    public double Step { get => GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public string FormatString { get => GetValue(FormatStringProperty); set => SetValue(FormatStringProperty, value); }
    public string Suffix { get => GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    /// <summary>Runs when the diamond is clicked, to set or remove the key. The diamond is hidden without it.</summary>
    public ICommand? KeyCommand { get => GetValue(KeyCommandProperty); set => SetValue(KeyCommandProperty, value); }
    public object? KeyCommandParameter { get => GetValue(KeyCommandParameterProperty); set => SetValue(KeyCommandParameterProperty, value); }

    /// <summary>There is a key at the current time: the diamond is filled.</summary>
    public bool HasKey { get => GetValue(HasKeyProperty); set => SetValue(HasKeyProperty, value); }

    /// <summary>There are keys at other times: the diamond has its orbit.</summary>
    public bool IsAnimated { get => GetValue(IsAnimatedProperty); set => SetValue(IsAnimatedProperty, value); }

    /// <inheritdoc cref="ScrubNumberBox.DragStarted"/>
    public event EventHandler? DragStarted;

    /// <inheritdoc cref="ScrubNumberBox.ValueCommitted"/>
    public event EventHandler<double>? ValueCommitted;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<ScrubNumberBox>("PART_Box") is { } box)
        {
            box.DragStarted += (_, _) => DragStarted?.Invoke(this, EventArgs.Empty);
            box.ValueCommitted += (_, value) => ValueCommitted?.Invoke(this, value);
        }
        if (e.NameScope.Find<Button>("PART_ResetButton") is { } reset)
            reset.Click += (_, _) =>
            {
                DragStarted?.Invoke(this, EventArgs.Empty);
                SetCurrentValue(ValueProperty, DefaultValue);
                ValueCommitted?.Invoke(this, Value);
            };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty || change.Property == DefaultValueProperty)
            PseudoClasses.Set(":modified", Math.Abs(Value - DefaultValue) > 1e-6); // false for NaN
    }
}
