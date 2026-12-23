using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Kari.UI.Controls;

namespace Kari.UI.Gallery;

public partial class App : Application
{
    public static KariToastService Toasts { get; } = new();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            if (desktop.Args is ["--shots", var folder])
                window.Opened += async (_, _) => await window.SaveShotsAsync(folder);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
