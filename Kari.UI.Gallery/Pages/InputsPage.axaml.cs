using Avalonia.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class InputsPage : UserControl
{
    public InputsPage()
    {
        InitializeComponent();
        AccentBox.ItemsSource = Enum.GetNames<KariAccent>();
    }
}
