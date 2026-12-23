using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Kari.UI.Controls;

namespace Kari.UI.Gallery;

public partial class MainWindow : KariWindow
{
    public MainWindow() => InitializeComponent();

    /// <summary>"--shots folder": saves every page at full height as a PNG, then exits. Diff two runs to spot visual regressions (Feedback always differs: its spinners move).</summary>
    public async Task SaveShotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var item in Nav.Items.Cast<ListBoxItem>())
        {
            Nav.SelectedItem = item;
            await Task.Delay(300); // layout and hover/selection transitions
            using var shot = new RenderTargetBitmap(PixelSize.FromSize(PageHost.Bounds.Size, 1));
            shot.Render(PageHost);
            shot.Save(Path.Combine(folder, $"{item.Content}.png"));
        }
        Close();
    }
}
