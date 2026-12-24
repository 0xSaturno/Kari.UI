using System;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace Kari.UI.Controls;

/// <summary>
/// Tells screen readers what a Kari control is and what to call it. <c>AutomationProperties.Name</c> wins over the built-in name.
/// </summary>
internal class KariAutomationPeer(Control owner, AutomationControlType type, Func<string?> name, Func<bool>? isShown = null)
    : ControlAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => type;
    protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } set ? set : name();
    protected override bool IsControlElementCore() => isShown?.Invoke() ?? true;
    protected override bool IsContentElementCore() => IsControlElementCore();
}

/// <summary>A <see cref="KariAutomationPeer"/> whose number screen readers can read and set.</summary>
internal sealed class KariRangeAutomationPeer(
    Control owner, AutomationControlType type, Func<string?> name,
    Func<(double Value, double Minimum, double Maximum, double Step)> range, Action<double> setValue)
    : KariAutomationPeer(owner, type, name), IRangeValueProvider
{
    public bool IsReadOnly => !Owner.IsEffectivelyEnabled;
    public double Value => range().Value;
    public double Minimum => range().Minimum;
    public double Maximum => range().Maximum;
    public double SmallChange => range().Step;
    public double LargeChange => range().Step * 10;

    public void SetValue(double value)
    {
        EnsureEnabled();
        setValue(value);
    }

    public void RaiseValueChanged(double oldValue, double newValue)
        => RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, oldValue, newValue);
}
