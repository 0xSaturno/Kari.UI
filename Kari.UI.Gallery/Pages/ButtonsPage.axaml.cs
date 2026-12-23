using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Kari.UI.Gallery.Pages;

public partial class ButtonsPage : UserControl
{
    public ButtonsPage() => InitializeComponent();

    private void OnSegmentClick(object? sender, RoutedEventArgs e)
    {
        foreach (var button in ((Panel)sender!).Children)
            button.Classes.Set("active", button == e.Source);
    }
}
