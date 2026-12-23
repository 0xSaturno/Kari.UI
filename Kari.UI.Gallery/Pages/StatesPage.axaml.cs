using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Kari.UI.Controls;

namespace Kari.UI.Gallery.Pages;

public partial class StatesPage : UserControl
{
    private static readonly (string Name, string[] PseudoClasses)[] States =
    [
        ("Default", []),
        ("Hover", [":pointerover"]),
        ("Pressed", [":pointerover", ":pressed"]),
        ("Focus", [":focus", ":focus-visible", ":focus-within"]),
        ("Disabled", []),
    ];

    private static readonly (string Name, Func<Control> Create)[] Samples =
    [
        ("Button", () => new Button { Content = "Button" }),
        ("Button.primary", () => new Button { Content = "Button", Classes = { "primary" } }),
        ("Button.subtle", () => new Button { Content = "Button", Classes = { "subtle" } }),
        ("Button.studioBtn.danger", () => new Button { Content = "Button", Classes = { "studioBtn", "danger" } }),
        ("Button.overlayChip", () => new Button { Content = "Button", Classes = { "overlayChip" } }),
        ("ToggleButton", () => new ToggleButton { Content = "Toggle" }),
        ("ToggleButton checked", () => new ToggleButton { Content = "Toggle", IsChecked = true }),
        ("RepeatButton", () => new RepeatButton { Content = "Repeat" }),
        ("TextBox", () => new TextBox { Text = "Text" }),
        ("TextBox.searchBox", () => new TextBox { Watermark = "Search", Classes = { "searchBox" } }),
        ("ComboBox", () => new ComboBox { ItemsSource = new[] { "Item" }, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch }),
        ("NumericUpDown", () => new NumericUpDown { Value = 12 }),
        ("ScrubNumberBox", () => new ScrubNumberBox { Value = 12 }),
        ("Slider", () => new Slider { Value = 50, Maximum = 100 }),
        ("CheckBox", () => new CheckBox { Content = "Check" }),
        ("CheckBox checked", () => new CheckBox { Content = "Check", IsChecked = true }),
        ("RadioButton", () => new RadioButton { Content = "Radio" }),
        ("RadioButton checked", () => new RadioButton { Content = "Radio", IsChecked = true, GroupName = Guid.NewGuid().ToString() }),
        ("ToggleSwitch", () => new ToggleSwitch { Content = "Switch" }),
        ("ToggleSwitch checked", () => new ToggleSwitch { Content = "Switch", IsChecked = true }),
        ("Expander", () => new Expander { Header = "Expander" }),
        ("TabItem", () => new TabItem { Header = "Tab" }),
        ("TabItem selected", () => new TabItem { Header = "Tab", IsSelected = true }),
        ("TreeViewItem", () => new TreeViewItem { Header = "Node" }),
        ("ListBoxItem", () => new ListBoxItem { Content = "Item" }),
        ("ListBoxItem selected", () => new ListBoxItem { Content = "Item", IsSelected = true }),
    ];

    public StatesPage()
    {
        InitializeComponent();

        AddRow([Caption(""), .. States.Select(s => Caption(s.Name))]);
        foreach (var (name, create) in Samples)
        {
            AddRow([Caption(name), .. States.Select(state =>
            {
                var control = create();
                control.IsEnabled = state.Name != "Disabled";
                control.VerticalAlignment = VerticalAlignment.Center;
                control.Loaded += (_, _) => Force(control, state.PseudoClasses);
                return control;
            })]);
        }
    }

    private static TextBlock Caption(string text) => new() { Text = text, Classes = { "code" } };

    private void AddRow(Control[] cells)
    {
        int row = Table.RowDefinitions.Count;
        Table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int column = 0; column < cells.Length; column++)
        {
            cells[column].Margin = new Thickness(0, 4, 12, 4);
            Grid.SetRow(cells[column], row);
            Grid.SetColumn(cells[column], column);
            Table.Children.Add(cells[column]);
        }
    }

    private static void Force(Control control, string[] pseudoClasses)
    {
        // These two draw their states on a control inside their template.
        Control target = control switch
        {
            NumericUpDown => control.GetVisualDescendants().OfType<ButtonSpinner>().First(),
            Expander => control.GetVisualDescendants().OfType<ToggleButton>().First(),
            _ => control,
        };
        foreach (var name in pseudoClasses)
            ((IPseudoClasses)target.Classes).Set(name, true);
    }
}
