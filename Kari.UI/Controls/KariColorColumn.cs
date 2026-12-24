using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Kari.UI.Controls;

/// <summary>
/// A <see cref="DataGrid"/> column for a <see cref="Color"/>, shown as a <see cref="KariColorValue"/>. Editing takes four numbers,
/// three for an opaque color, or a hex color. The numbers go from 0 to 255 unless <see cref="Channels"/> says otherwise.
/// For a <see cref="KariLinearColor"/>, which may be brighter than white, set <see cref="IsHdr"/>. A click on the swatch opens a <see cref="KariColorPicker"/>, which writes to the row while you drag
/// and does not raise the edit events of the grid; <see cref="CanPick"/> turns it off.
/// A color has no order: set <see cref="DataGridColumn.SortMemberPath"/> (for example <c>Tint.A</c>) to sort.
/// </summary>
public class KariColorColumn : DataGridTextColumn
{
    public static readonly StyledProperty<bool> CanPickProperty = AvaloniaProperty.Register<KariColorColumn, bool>(nameof(CanPick), true);

    /// <summary>Whether a click on a swatch opens the color picker. A read-only column or grid never does.</summary>
    public bool CanPick { get => GetValue(CanPickProperty); set => SetValue(CanPickProperty, value); }

    public static readonly StyledProperty<KariColorChannels> ChannelsProperty =
        AvaloniaProperty.Register<KariColorColumn, KariColorChannels>(nameof(Channels));

    /// <summary>The numbers in the cells and in the color picker. Hidden, the default, means 0 to 255 in the cells and none in the picker.</summary>
    public KariColorChannels Channels { get => GetValue(ChannelsProperty); set => SetValue(ChannelsProperty, value); }

    /// <summary>The column holds <see cref="KariLinearColor"/> values and always shows linear channels.</summary>
    public bool IsHdr { get; set; }

    public KariColorColumn()
    {
        CellStyleClasses.Add("color");
        IsReadOnly = false; // left unset, the grid decides, and it only edits the types it knows
    }

    public override IBinding Binding
    {
        get => base.Binding;
        set
        {
#if AVALONIA12
            if (value is CompiledBinding { Converter: null } compiled) compiled.Converter = new ChannelText(this);
            else if (value is ReflectionBinding { Converter: null } reflection) reflection.Converter = new ChannelText(this);
#else
            if (value is BindingBase { Converter: null } binding) binding.Converter = new ChannelText(this);
#endif
            base.Binding = value;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChannelsProperty) NotifyPropertyChanged(nameof(Channels)); // the grid refreshes its cells
    }

    protected override void RefreshCellContent(Control element, string propertyName)
    {
        base.RefreshCellContent(element, propertyName);
        (element as KariColorValue)?.Refresh();
    }

    protected override Control GenerateElement(DataGridCell cell, object dataItem)
    {
        var element = new KariColorValue { Column = this };
        if (Binding != null) element.Bind(element.Source, Binding);
        return element;
    }

    protected override Control GenerateEditingElementDirect(DataGridCell cell, object dataItem)
    {
        var box = base.GenerateEditingElementDirect(cell, dataItem);
        string numbers = IsHdr ? "red, green and blue from 0 up, alpha from 0 to 1" : $"red, green, blue and alpha from 0 to {(UsesBytes ? 255 : 1)}";
        DataValidationErrors.SetErrorConverter(box, _ => new FormatException($"Type {numbers}, or a hex color."));
        return box;
    }

    internal bool UsesBytes => !IsHdr && Channels is KariColorChannels.Hidden or KariColorChannels.Byte;

    /// <summary>The channels as this column shows them.</summary>
    internal double[] Read(Color color) => Channels == KariColorChannels.Linear
        ? Read(KariLinearColor.FromColor(color))
        : new[] { color.R, color.G, color.B, color.A }.Select(c => UsesBytes ? c : c / 255.0).ToArray();

    internal static double[] Read(KariLinearColor color) => [color.R, color.G, color.B, color.A];

    private object? Parse(string text)
    {
        var numbers = text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => double.TryParse(p, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out double n) ? n : -1).ToArray();
        double most = IsHdr ? KariLinearColor.MaxChannel : UsesBytes ? 255 : 1;
        bool Fits(double n, int i) => n >= 0 && n <= (i == 3 && !UsesBytes ? 1 : most) && (!UsesBytes || n == Math.Floor(n));
        if (numbers.Length is 3 or 4 && numbers.Select(Fits).All(fits => fits))
        {
            double alpha = numbers.Length == 4 ? numbers[3] : UsesBytes ? 255 : 1;
            if (IsHdr || Channels == KariColorChannels.Linear)
            {
                var linear = new KariLinearColor((float)numbers[0], (float)numbers[1], (float)numbers[2], (float)alpha);
                return IsHdr ? linear : linear.ToColor();
            }
            byte Byte(double n) => (byte)Math.Round(UsesBytes ? n : n * 255);
            return Color.FromArgb(Byte(alpha), Byte(numbers[0]), Byte(numbers[1]), Byte(numbers[2]));
        }
        if (!Color.TryParse(text, out var color)) return null;
        return IsHdr ? KariLinearColor.FromColor(color) : color;
    }

    private sealed class ChannelText(KariColorColumn column) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (targetType == typeof(Color) || targetType == typeof(KariLinearColor)) return value;
            return value switch
            {
                KariLinearColor hdr => FormattableString.Invariant($"{hdr.R}, {hdr.G}, {hdr.B}, {hdr.A}"), // every digit, an edit must not round the others
                Color color => string.Join(", ", column.Read(color).Select(c => c.ToString("0.####", CultureInfo.InvariantCulture))),
                _ => value
            };
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string text ? column.Parse(text) ?? text : value; // the binding refuses a text
    }
}

/// <summary>A color as a swatch and its red, green, blue and alpha values. The left half of the swatch leaves the alpha out.</summary>
[TemplatePart("PART_Swatch", typeof(Button))]
public class KariColorValue : TemplatedControl
{
    public static readonly StyledProperty<Color> ColorProperty = KariColorPicker.ColorProperty.AddOwner<KariColorValue>();
    public static readonly StyledProperty<KariLinearColor> LinearColorProperty = KariColorPicker.LinearColorProperty.AddOwner<KariColorValue>();
    public static readonly DirectProperty<KariColorValue, string> TextProperty =
        AvaloniaProperty.RegisterDirect<KariColorValue, string>(nameof(Text), o => o.Text);

    public Color Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    /// <summary>For an HDR color, instead of <see cref="Color"/>. The swatch leaves its intensity out.</summary>
    public KariLinearColor LinearColor { get => GetValue(LinearColorProperty); set => SetValue(LinearColorProperty, value); }

    public string Text { get => _text; private set => SetAndRaise(TextProperty, ref _text, value); }

    private string _text = "";

    internal AvaloniaProperty Source => Column is { IsHdr: true } ? LinearColorProperty : ColorProperty;
    internal KariColorColumn? Column { get; init; }
    private bool MayPick => Column is { CanPick: true, IsReadOnly: false }; // a column is read-only too when its grid is

    private Button? _swatch;

    public static IValueConverter ToBrush { get; } = new FuncValueConverter<Color, IBrush>(c => new SolidColorBrush(c));
    public static IValueConverter ToOpaqueBrush { get; } = new FuncValueConverter<Color, IBrush>(c => new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)));

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LinearColorProperty) SetCurrentValue(ColorProperty, LinearColor.Split().Base.ToColor());
        if (change.Property == LinearColorProperty || change.Property == ColorProperty) Refresh();
    }

    internal void Refresh()
    {
        bool hdr = Column is { IsHdr: true }, bytes = Column is null or { UsesBytes: true };
        var channels = hdr ? KariColorColumn.Read(LinearColor) : Column?.Read(Color) ?? [Color.R, Color.G, Color.B, Color.A];
        Text = string.Join(" ", channels.Select(c => c.ToString(bytes ? "0" : "0.000", CultureInfo.InvariantCulture).PadLeft(bytes ? 3 : hdr ? 6 : 5)));
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_swatch != null) _swatch.Click -= OnSwatchClick;
        _swatch = e.NameScope.Find<Button>("PART_Swatch");
        if (_swatch != null) _swatch.Click += OnSwatchClick;
        Refresh();
    }

    // A swatch that opens nothing lets the click through to the cell
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_swatch != null) _swatch.IsHitTestVisible = MayPick;
    }

    private void OnSwatchClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (!MayPick) return;
        if (this.FindAncestorOfType<DataGrid>() is { } grid) grid.SelectedItem = DataContext;
        // Bound to the row, not to this cell, which the grid may give to another row
        var picker = new KariColorPicker
        {
            DataContext = DataContext,
            FontFamily = TopLevel.GetTopLevel(this)!.FontFamily,
            Channels = Column!.Channels,
            IsHdr = Column.IsHdr
        };
        picker.Bind(Source, Column.Binding);
        picker.PropertyChanged += (_, change) => // for a row that does not report its changes
        {
            if (change.Property == Source && DataContext == picker.DataContext) SetCurrentValue(Source, change.NewValue);
        };
        picker.Loaded += (_, _) => picker.GetVisualDescendants().OfType<KariColorWheel>().First().Focus(); // so that Esc closes it
        var flyout = new Flyout { Content = picker, Placement = PlacementMode.BottomEdgeAlignedLeft, FlyoutPresenterClasses = { "studioFlyout" } };
        flyout.ShowAt(_swatch!);
    }
}
