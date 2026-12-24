using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media;

namespace Kari.UI.Gallery.Pages;

public partial class ListsPage : UserControl
{
    public ListsPage()
    {
        InitializeComponent();
        ZebraItems.ItemsSource = Enumerable.Range(1, 500).Select(i => $"Row {i}");
        ZebraItems.SelectedIndex = 2;
        Tree.SelectedItem = SelectedNode;

        string[] types = ["Image", "Mesh", "Clipping", "Path"];
        var layers = new DataGridCollectionView(Enumerable.Range(1, 5000).Select(i => new LayerRow
        {
            Name = $"layer_{i:0000}",
            Type = types[i * 7 % 4],
            Visible = i % 5 != 0,
            Keys = i * 37 % 120,
            Opacity = i * 13 % 101 / 100.0,
            Tint = HsvColor.ToRgb(i * 47 % 360, 0.75, 0.95, i % 3 == 0 ? 0.4 : 1),
            Glow = new KariLinearColor(i % 4 * 1.5f, 0.25f, i % 7 * 0.5f, 1),
            File = $"textures/set_{i % 9}/layer_{i:0000}.png"
        }).ToList());
        Layers.ItemsSource = layers;
        Layers.SelectedIndex = 1;
        GroupLayers.IsCheckedChanged += (_, _) =>
        {
            if (!Layers.CommitEdit()) layers.CommitEdit(); // rows can't be grouped during an edit. A refused value never reached its row.
            layers.GroupDescriptions.Clear();
            if (GroupLayers.IsChecked == true) layers.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(LayerRow.Type)));
        };
    }
}

public sealed class LayerRow
{
    public string Name { get; set; } = "";
    public string Type { get; init; } = "";
    public bool Visible { get; set; }
    public int Keys { get; set; }
    public double Opacity { get; init; }
    public Color Tint { get; set; }
    public KariLinearColor Glow { get; set; }
    public string File { get; init; } = "";
}
