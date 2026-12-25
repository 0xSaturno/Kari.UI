using Avalonia.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class Avalonia12Page : UserControl
{
    public Avalonia12Page()
    {
        InitializeComponent();

        string[] types = ["Image", "Mesh", "Clipping", "Path"];
        Table.ItemsSource = PlainTable.ItemsSource = Enumerable.Range(1, 500)
            .Select(i => new LayerRow { Name = $"layer_{i:000}", Type = types[i * 7 % 4], Keys = i * 37 % 120 }).ToList();
        Table.SelectedIndex = PlainTable.SelectedIndex = 2;

        Navigation.Content = CreatePage("Library");
        Navigation.PushAsync(CreatePage("Nameplates"), null);
        Navigation.PushAsync(CreatePage("Frostbite Fairy"), null);
        OpenPage.Click += (_, _) => Navigation.PushAsync(CreatePage($"Page {Navigation.StackDepth + 1}"));
        OpenModal.Click += (_, _) => Navigation.PushModalAsync(new ContentPage
        {
            Header = "Duplicate",
            Content = new TextBox { Text = "Frostbite Fairy copy", Width = 220, Margin = new(12) }
        });
    }

    private static ContentPage CreatePage(string name)
    {
        var page = new ContentPage { Header = name, Content = new TextBlock { Text = $"{name} page", Margin = new(12) } };
        var commands = new CommandBar();
        foreach (var (label, icon) in new[] { ("Undo", "Undo"), ("Save", "Save") })
            commands.PrimaryCommands!.Add(new CommandBarButton { Label = label, Icon = new PathIcon { Data = MainWindow.GetIcon(icon) } });
        NavigationPage.SetTopCommandBar(page, commands);
        return page;
    }
}
