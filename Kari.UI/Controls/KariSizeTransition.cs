using Avalonia.Animation;

namespace Kari.UI.Controls;

/// <summary>A DoubleTransition for a width or height that is NaN (automatic) in some states: from there it jumps. DoubleTransition gets stuck at NaN.</summary>
public class KariSizeTransition : InterpolatingTransitionBase<double>
{
    protected override double Interpolate(double progress, double from, double to) => double.IsNaN(from) ? to : from + (to - from) * progress;
}
