using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace Kari.UI.Gallery.Pages;

public partial class IconsPage : UserControl
{
    public IconsPage()
    {
        InitializeComponent();

        // Read from the library, so new icons show up on their own.
        var icons = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Kari.UI/Icons/KariIcons.axaml"));
        foreach (string key in icons.Keys)
        {
            Icons.Children.Add(new StackPanel
            {
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new PathIcon { Data = (Geometry)icons[key]!, Width = 24, Height = 24 },
                    new TextBlock { Text = key["KariIcon.".Length..], Classes = { "code" }, HorizontalAlignment = HorizontalAlignment.Center },
                }
            });
        }
    }
}
