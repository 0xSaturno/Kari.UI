using Avalonia.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class MenusPage : UserControl
{
    public MenusPage()
    {
        InitializeComponent();
        Placements.ItemsSource = new[]
        {
            PlacementMode.BottomEdgeAlignedLeft,
            PlacementMode.BottomEdgeAlignedRight,
            PlacementMode.TopEdgeAlignedLeft,
            PlacementMode.TopEdgeAlignedRight,
            PlacementMode.RightEdgeAlignedTop,
            PlacementMode.LeftEdgeAlignedTop,
        };
        Placements.SelectedIndex = 0;
    }
}
