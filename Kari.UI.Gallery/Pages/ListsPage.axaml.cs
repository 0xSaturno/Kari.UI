using Avalonia.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class ListsPage : UserControl
{
    public ListsPage()
    {
        InitializeComponent();
        ZebraItems.ItemsSource = Enumerable.Range(1, 500).Select(i => $"Row {i}");
        ZebraItems.SelectedIndex = 2;
        Tree.SelectedItem = SelectedNode;
    }
}
