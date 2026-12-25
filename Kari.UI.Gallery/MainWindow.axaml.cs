using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Kari.UI.Controls;

namespace Kari.UI.Gallery;

public partial class MainWindow : KariWindow
{
    public MainWindow()
    {
        InitializeComponent();
#if AVALONIA12
        Nav.Items.Add(new ListBoxItem { Content = "Avalonia 12", Tag = new Pages.Avalonia12Page() });
#endif
        Tones.ItemsSource = Enum.GetValues<KariTone>();
        Tones.SelectedItem = KariTheme.TryGetCurrent()!.Tone;
        Tones.SelectionChanged += (_, _) => KariTheme.TryGetCurrent()!.Tone = (KariTone)Tones.SelectedItem!;
        Palette.Commands =
        [
            .. Nav.Items.Cast<ListBoxItem>().Select(page => new KariCommand($"Go to {page.Content}", () => Nav.SelectedItem = page)
                { Icon = GetIcon("Grid"), CanRun = () => Nav.SelectedItem != page }),
            .. KariAccentCatalog.Presets.Select(preset => new KariCommand($"{preset.Name} accent", () => KariTheme.TryGetCurrent()!.Accent = preset.Accent)
                { Icon = GetIcon("Palette") }),
            .. Enum.GetValues<KariTone>().Select(tone => new KariCommand($"{tone} base colors", () => Tones.SelectedItem = tone)
                { Icon = GetIcon("Palette"), CanRun = () => !tone.Equals(Tones.SelectedItem) }),
            new KariCommand("Show a toast", () => App.Toasts.Show("TOAST", "From the command palette")) { Icon = GetIcon("Info") },
            new KariCommand("Close the gallery", Close) { Icon = GetIcon("Close"), Shortcut = "Alt+F4" }
        ];
    }

    public static Geometry GetIcon(string name) => (Geometry)Application.Current!.FindResource($"KariIcon.{name}")!;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e is not ({ Key: Key.F3 } or { Key: Key.K, KeyModifiers: KeyModifiers.Control })) return;
        Palette.IsOpen = true;
        e.Handled = true;
    }

    /// <summary>"--shots folder": saves every page at full height as a PNG, then exits. Diff two runs to spot visual regressions (Feedback and Creative always differ: they move).</summary>
    public async Task SaveShotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var item in Nav.Items.Cast<ListBoxItem>())
        {
            Nav.SelectedItem = item;
            await Task.Delay(900); // loading a large page, then hover/selection transitions
            using var shot = new RenderTargetBitmap(PixelSize.FromSize(PageHost.Bounds.Size, 1));
            shot.Render(PageHost);
            shot.Save(Path.Combine(folder, $"{item.Content}.png"));
        }
        Close();
    }
}
