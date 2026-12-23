using Avalonia;
using Avalonia.Controls;

namespace Kari.UI.Controls;

/// <summary>
/// Attached option for where submenus open. On a <see cref="Menu"/> it applies to the top-level items
/// (below them by default); on a <see cref="MenuItem"/> it applies to that item's own submenu.
/// </summary>
public static class KariMenu
{
    public static readonly AttachedProperty<PlacementMode> PlacementProperty =
        AvaloniaProperty.RegisterAttached<Control, PlacementMode>("Placement", typeof(KariMenu), PlacementMode.RightEdgeAlignedTop);

    public static PlacementMode GetPlacement(Control element) => element.GetValue(PlacementProperty);
    public static void SetPlacement(Control element, PlacementMode value) => element.SetValue(PlacementProperty, value);
}
