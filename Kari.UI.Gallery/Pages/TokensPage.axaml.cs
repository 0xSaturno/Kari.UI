using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace Kari.UI.Gallery.Pages;

public partial class TokensPage : UserControl
{
    public TokensPage()
    {
        InitializeComponent();
        AddSwatches(Accents, "Accents/Sky.axaml");
        AddSwatches(Colors, "KariColors.axaml");

        var sizes = Load("TypographyAndSizing.axaml");
        foreach (string key in sizes.Keys)
            Sizes.Children.Add(new TextBlock { Text = $"{key["Kari".Length..]}: {sizes[key]}", Classes = { "code" }, Margin = new Thickness(0, 3, 12, 3), TextTrimming = TextTrimming.CharacterEllipsis });
    }

    private static ResourceDictionary Load(string file) =>
        (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri($"avares://Kari.UI/Tokens/{file}"));

    // Keys come from the library, so new tokens show up on their own.
    private static void AddSwatches(Panel panel, string file)
    {
        var tokens = Load(file);
        foreach (string key in tokens.Keys)
        {
            if (tokens[key] is not IBrush) continue;
            panel.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, 3),
                Children =
                {
                    new Border
                    {
                        Width = 28,
                        Height = 18,
                        CornerRadius = new CornerRadius(4),
                        BorderThickness = new Thickness(1),
                        [!Border.BorderBrushProperty] = new DynamicResourceExtension("KariBorderControl"),
                        [!Border.BackgroundProperty] = new DynamicResourceExtension(key),
                    },
                    new TextBlock { Text = key["Kari".Length..], Classes = { "code" } },
                }
            });
        }
    }
}
