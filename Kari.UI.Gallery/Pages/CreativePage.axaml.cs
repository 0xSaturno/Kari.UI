using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Kari.UI.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class CreativePage : UserControl
{
    private readonly KariCommand[] _tools;

    public CreativePage()
    {
        InitializeComponent();
        Picker.SavedColors = new ObservableCollection<Color>(KariAccentCatalog.Presets.Select(p => p.SwatchColor));
        _tools = new[] { "Move", "Rotate", "Scale", "Shear", "Eyedropper", "Layers", "Select" }
            .Select(name => new KariCommand(name, () => ToolText.Text = $"{name} is active") { Icon = MainWindow.GetIcon(name) }).ToArray();
    }

    private MainWindow Window => (MainWindow)TopLevel.GetTopLevel(this)!;

    public void ToggleKey(object? row)
    {
        if (row is KariPropertyRow property) property.HasKey = !property.HasKey;
    }

    private void OnPaletteClick(object? sender, RoutedEventArgs e) => Window.Palette.IsOpen = true;

    private void OnCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        Window.OrbitMenu.Commands = _tools;
        Window.OrbitMenu.Open(e);
    }
}
