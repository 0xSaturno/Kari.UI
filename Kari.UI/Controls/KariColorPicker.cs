using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>How to show red, green, blue and alpha as numbers.</summary>
public enum KariColorChannels
{
    Hidden,
    /// <summary>0 to 255.</summary>
    Byte,
    /// <summary>0 to 1, the bytes divided by 255.</summary>
    Unit,
    /// <summary>0 to 1 in linear light, see <see cref="KariLinearColor"/>. The only one that goes above 1 in HDR.</summary>
    Linear
}

/// <summary>
/// Color picker around a <see cref="KariColorWheel"/>, with hex and opacity fields, an eyedropper, nine phases from dark to light,
/// color harmonies and saved colors. Fits in a flyout. For the app's accent color use <see cref="KariAccentPicker"/>.
/// Off by default: <see cref="Channels"/> adds a number field for each channel, <see cref="IsHdr"/> colors brighter than white.
/// </summary>
[TemplatePart("PART_HexBox", typeof(TextBox))]
[TemplatePart("PART_PickButton", typeof(Button))]
[TemplatePart("PART_SaveButton", typeof(Button))]
[TemplatePart("PART_Phases", typeof(Panel))]
[TemplatePart("PART_Channels", typeof(Panel))]
[TemplatePart("PART_ChannelChoice", typeof(ListBox))]
[PseudoClasses(":channels", ":hdr")]
public class KariColorPicker : TemplatedControl
{
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<KariColorPicker, Color>(nameof(Color), Colors.Red, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<HsvColor> HsvProperty = KariColorWheel.HsvProperty.AddOwner<KariColorPicker>();
    public static readonly StyledProperty<Color> PreviousColorProperty = KariColorWheel.PreviousColorProperty.AddOwner<KariColorPicker>();
    public static readonly StyledProperty<KariHarmony> HarmonyProperty = KariColorWheel.HarmonyProperty.AddOwner<KariColorPicker>();

    public static readonly StyledProperty<IList<Color>?> SavedColorsProperty =
        AvaloniaProperty.Register<KariColorPicker, IList<Color>?>(nameof(SavedColors));

    public static readonly DirectProperty<KariColorPicker, double> AlphaPercentProperty =
        AvaloniaProperty.RegisterDirect<KariColorPicker, double>(nameof(AlphaPercent), o => o.AlphaPercent, (o, v) => o.AlphaPercent = v);

    public static readonly StyledProperty<KariColorChannels> ChannelsProperty =
        AvaloniaProperty.Register<KariColorPicker, KariColorChannels>(nameof(Channels), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> IsHdrProperty = AvaloniaProperty.Register<KariColorPicker, bool>(nameof(IsHdr));

    public static readonly StyledProperty<KariLinearColor> LinearColorProperty = AvaloniaProperty.Register<KariColorPicker, KariLinearColor>(
        nameof(LinearColor), KariLinearColor.FromColor(Colors.Red), defaultBindingMode: BindingMode.TwoWay);

    public static readonly DirectProperty<KariColorPicker, double> IntensityProperty =
        AvaloniaProperty.RegisterDirect<KariColorPicker, double>(nameof(Intensity), o => o.Intensity, (o, v) => o.Intensity = v);

    public static KariHarmony[] Harmonies { get; } = Enum.GetValues<KariHarmony>();
    public static KariColorChannels[] ChannelChoices { get; } = [KariColorChannels.Byte, KariColorChannels.Unit, KariColorChannels.Linear];
    public static IValueConverter ToChannelsName { get; } = new FuncValueConverter<KariColorChannels, string>(c => c switch
    {
        KariColorChannels.Byte => "0\u2013255",
        KariColorChannels.Unit => "0\u20131",
        _ => c.ToString()
    });
    public static IValueConverter ToHex { get; } = new FuncValueConverter<Color, string>(KariAccentPicker.FormatHex);

    /// <summary>The picked color. With <see cref="IsHdr"/> this is the color without its <see cref="Intensity"/>, bind <see cref="LinearColor"/> then.</summary>
    public Color Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    /// <summary>The picked color in linear light, <see cref="Intensity"/> included. Finer than the 8 bits per channel of <see cref="Color"/>.</summary>
    public KariLinearColor LinearColor { get => GetValue(LinearColorProperty); set => SetValue(LinearColorProperty, value); }

    /// <summary>Which numbers to show. The user can switch between them, unless they are hidden.</summary>
    public KariColorChannels Channels { get => GetValue(ChannelsProperty); set => SetValue(ChannelsProperty, value); }

    /// <summary>Allows colors brighter than white. Turning it on shows the intensity and selects the linear channels, the only ones that go above 1.</summary>
    public bool IsHdr { get => GetValue(IsHdrProperty); set => SetValue(IsHdrProperty, value); }

    /// <inheritdoc cref="KariColorWheel.Hsv"/>
    public HsvColor Hsv { get => GetValue(HsvProperty); set => SetValue(HsvProperty, value); }

    /// <summary>The color to compare with and go back to. Set each time the picker is shown.</summary>
    public Color PreviousColor { get => GetValue(PreviousColorProperty); set => SetValue(PreviousColorProperty, value); }
    public KariHarmony Harmony { get => GetValue(HarmonyProperty); set => SetValue(HarmonyProperty, value); }

    /// <summary>The user's own colors. Set an <see cref="ObservableCollection{T}"/> of the app to keep them between runs.</summary>
    public IList<Color>? SavedColors { get => GetValue(SavedColorsProperty); set => SetValue(SavedColorsProperty, value); }

    public double AlphaPercent
    {
        get => _alphaPercent;
        set
        {
            if (value != _alphaPercent) SetCurrentValue(HsvProperty, new HsvColor(value / 100, Hsv.H, Hsv.S, Hsv.V));
        }
    }

    /// <summary>How many times brighter <see cref="LinearColor"/> is than <see cref="Color"/>, 1 or more.</summary>
    public double Intensity
    {
        get => _intensity;
        set
        {
            if (!SetAndRaise(IntensityProperty, ref _intensity, value)) return;
            WriteLinear();
            Refresh();
        }
    }

    private double _alphaPercent = 100, _intensity = 1;
    private bool _readingLinear, _refreshing;
    private ScrubNumberBox[] _channels = [];
    private ScrubNumberBox? _changing;
    private ListBox? _channelChoice;
    private TextBox? _hexBox;
    private Button? _pickButton, _saveButton;
    private Button[] _phases = [];

    public KariColorPicker()
    {
        SetCurrentValue(SavedColorsProperty, new ObservableCollection<Color>());
        AddHandler(Button.ClickEvent, OnButtonClick);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Group, () => "Color");

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_hexBox != null)
        {
            _hexBox.KeyDown -= OnHexKeyDown;
            _hexBox.LostFocus -= OnHexLostFocus;
        }

        _hexBox = e.NameScope.Find<TextBox>("PART_HexBox");
        _pickButton = e.NameScope.Find<Button>("PART_PickButton");
        _saveButton = e.NameScope.Find<Button>("PART_SaveButton");
        _phases = Enumerable.Range(0, 9).Select(_ => new Button()).ToArray();
        e.NameScope.Find<Panel>("PART_Phases")?.Children.AddRange(_phases);

        _channels = new[] { "R", "G", "B", "A" }.Select(name => new ScrubNumberBox { Label = name, Minimum = 0 }).ToArray();
        foreach (var channel in _channels) channel.PropertyChanged += OnChannelChanged;
        e.NameScope.Find<Panel>("PART_Channels")?.Children.AddRange(_channels);
        if (_channelChoice != null) _channelChoice.SelectionChanged -= OnChannelChoiceChanged;
        _channelChoice = e.NameScope.Find<ListBox>("PART_ChannelChoice");
        if (_channelChoice != null) _channelChoice.SelectionChanged += OnChannelChoiceChanged;

        if (_hexBox != null)
        {
            _hexBox.KeyDown += OnHexKeyDown;
            _hexBox.LostFocus += OnHexLostFocus;
        }
        Refresh();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        SetCurrentValue(PreviousColorProperty, Color);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColorProperty)
        {
            if (Color != Hsv.ToRgb()) SetHsv(Color.ToHsv());
        }
        else if (change.Property == HsvProperty)
        {
            SetCurrentValue(ColorProperty, Hsv.ToRgb());
            SetAndRaise(AlphaPercentProperty, ref _alphaPercent, Math.Round(Hsv.A * 100));
            WriteLinear();
            Refresh();
        }
        else if (change.Property == LinearColorProperty)
        {
            if (LinearColor != ComposeLinear()) ReadLinear();
        }
        else if (change.Property == IsHdrProperty)
        {
            PseudoClasses.Set(":hdr", IsHdr);
            if (!IsHdr) Intensity = 1;
            else SetCurrentValue(ChannelsProperty, KariColorChannels.Linear);
            Refresh();
        }
        else if (change.Property == ChannelsProperty)
        {
            PseudoClasses.Set(":channels", Channels != KariColorChannels.Hidden);
            Refresh();
        }
    }

    // Gray has no hue and black no saturation either: keep the last ones
    private void SetHsv(HsvColor next) =>
        SetCurrentValue(HsvProperty, new HsvColor(next.A, next.S == 0 ? Hsv.H : next.H, next.V == 0 ? Hsv.S : next.S, next.V));

    // Avalonia converts bytes only
    private void SetSrgb(double r, double g, double b, double a)
    {
        double max = Math.Max(r, Math.Max(g, b)), range = max - Math.Min(r, Math.Min(g, b));
        double hue = range == 0 ? 0 : max == r ? (g - b) / range : max == g ? (b - r) / range + 2 : (r - g) / range + 4;
        SetHsv(new HsvColor(a, (hue + 6) % 6 * 60, max == 0 ? 0 : range / max, max));
    }

    private double[] Srgb()
    {
        double Channel(int n)
        {
            double k = (n + Hsv.H / 60) % 6;
            return Hsv.V * (1 - Hsv.S * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))));
        }
        return [Channel(5), Channel(3), Channel(1), Hsv.A];
    }

    private KariLinearColor ComposeLinear()
    {
        var c = Srgb();
        return KariLinearColor.FromSrgb(c[0], c[1], c[2], c[3], Intensity);
    }

    private void WriteLinear()
    {
        if (!_readingLinear) SetCurrentValue(LinearColorProperty, ComposeLinear());
    }

    // The value that was set stays as it is, only what the picker shows follows
    private void ReadLinear()
    {
        _readingLinear = true;
        var (color, intensity) = LinearColor.Split();
        Intensity = intensity;
        SetSrgb(KariLinearColor.ToSrgb(color.R), KariLinearColor.ToSrgb(color.G), KariLinearColor.ToSrgb(color.B), color.A);
        _readingLinear = false;
        Refresh();
    }

    private void OnChannelChoiceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_refreshing && Channels != KariColorChannels.Hidden && _channelChoice!.SelectedItem is KariColorChannels choice)
            SetCurrentValue(ChannelsProperty, choice);
    }

    private void OnChannelChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_refreshing || e.Property != ScrubNumberBox.ValueProperty) return;
        _changing = (ScrubNumberBox)sender!;
        int index = Array.IndexOf(_channels, _changing);
        if (Channels == KariColorChannels.Linear)
        {
            float value = (float)_changing.Value;
            SetCurrentValue(LinearColorProperty, index switch
            {
                0 => LinearColor with { R = value },
                1 => LinearColor with { G = value },
                2 => LinearColor with { B = value },
                _ => LinearColor with { A = value }
            });
        }
        else
        {
            var channels = Srgb();
            channels[index] = _changing.Value / (Channels == KariColorChannels.Byte ? 255 : 1);
            SetSrgb(channels[0], channels[1], channels[2], channels[3]);
        }
        _changing = null;
    }

    private void RefreshChannels()
    {
        _refreshing = true;
        if (_channelChoice != null && Channels != KariColorChannels.Hidden) _channelChoice.SelectedItem = Channels;
        bool bytes = Channels == KariColorChannels.Byte;
        double[] values = Channels switch
        {
            KariColorChannels.Byte => [Color.R, Color.G, Color.B, Color.A],
            KariColorChannels.Linear => [LinearColor.R, LinearColor.G, LinearColor.B, LinearColor.A],
            _ => Srgb()
        };
        for (int i = 0; i < _channels.Length; i++)
        {
            var box = _channels[i];
            box.Maximum = bytes ? 255 : IsHdr && i < 3 && Channels == KariColorChannels.Linear ? KariLinearColor.MaxChannel : 1;
            box.Step = bytes ? 1 : 0.01;
            box.FormatString = bytes ? "0" : values[i] < 10 ? "0.###" : values[i] < 100 ? "0.##" : "0.#"; // as many digits as fit
            if (box != _changing) box.Value = values[i];
        }
        _refreshing = false;
    }

    private void Refresh()
    {
        if (_hexBox is { IsFocused: false }) _hexBox.Text = KariAccentPicker.FormatHex(Color);
        RefreshChannels();
        for (int i = 0; i < _phases.Length; i++)
        {
            double at = i / (_phases.Length - 1.0);
            var phase = at < 0.5
                ? HsvColor.ToRgb(Hsv.H, Math.Min(1, Hsv.S + 0.1), 0.16 + at * 1.52, Hsv.A)
                : HsvColor.ToRgb(Hsv.H, Math.Min(1, Hsv.S * (1.75 - 1.6 * at)), 1, Hsv.A);
            _phases[i].Background = new SolidColorBrush(phase);
            _phases[i].Tag = phase;
            AutomationProperties.SetName(_phases[i], KariAccentPicker.FormatHex(phase));
        }
    }

    private async void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source == _pickButton)
        {
            if (await KariEyedropper.PickAsync(this) is { } picked)
                SetCurrentValue(ColorProperty, Color.FromArgb(Color.A, picked.R, picked.G, picked.B));
        }
        else if (e.Source == _saveButton)
        {
            if (SavedColors is { } saved && !saved.Contains(Color)) saved.Add(Color);
        }
        else if (e.Source is Button { Tag: Color color })
        {
            SetCurrentValue(ColorProperty, color);
        }
    }

    // A saved color is removed with a right click or the Delete key
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) e.Handled = RemoveSaved(e.Source);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Delete) e.Handled = RemoveSaved(e.Source);
    }

    private bool RemoveSaved(object? source) =>
        source is StyledElement { DataContext: Color color } && SavedColors?.Remove(color) == true;

    private void OnHexKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        if (e.Key == Key.Enter) CommitHex();
        _hexBox!.Text = KariAccentPicker.FormatHex(Color);
        e.Handled = true;
    }

    private void OnHexLostFocus(object? sender, RoutedEventArgs e)
    {
        CommitHex();
        _hexBox!.Text = KariAccentPicker.FormatHex(Color);
    }

    private void CommitHex()
    {
        string text = (_hexBox!.Text ?? "").Trim().TrimStart('#');
        if (text == KariAccentPicker.FormatHex(Color)[1..] || !Color.TryParse("#" + text, out var typed)) return;
        byte alpha = text.Length is 4 or 8 ? typed.A : Color.A; // #AARRGGBB sets the opacity too
        SetCurrentValue(ColorProperty, Color.FromArgb(alpha, typed.R, typed.G, typed.B));
    }
}
