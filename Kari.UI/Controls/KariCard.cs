using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>
/// Lightweight titled studio card (<see cref="HeaderedContentControl"/>) with optional leading vector icon
/// and right-aligned header slot. Ideal for settings sections and structured inspector groups.
/// </summary>
public class KariCard : HeaderedContentControl
{
    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<KariCard, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<IBrush?> IconBrushProperty =
        AvaloniaProperty.Register<KariCard, IBrush?>(nameof(IconBrush));

    public static readonly StyledProperty<object?> HeaderRightContentProperty =
        AvaloniaProperty.Register<KariCard, object?>(nameof(HeaderRightContent));

    public static readonly StyledProperty<double> HeaderSpacingProperty =
        AvaloniaProperty.Register<KariCard, double>(nameof(HeaderSpacing), 10.0);

    public Geometry? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public IBrush? IconBrush { get => GetValue(IconBrushProperty); set => SetValue(IconBrushProperty, value); }
    public object? HeaderRightContent { get => GetValue(HeaderRightContentProperty); set => SetValue(HeaderRightContentProperty, value); }
    public double HeaderSpacing { get => GetValue(HeaderSpacingProperty); set => SetValue(HeaderSpacingProperty, value); }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Group, () => Header as string);
}
