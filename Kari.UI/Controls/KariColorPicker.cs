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

/// <summary>
/// Color picker around a <see cref="KariColorWheel"/>, with hex and opacity fields, an eyedropper, nine phases from dark to light,
/// color harmonies and saved colors. Fits in a flyout. For the app's accent color use <see cref="KariAccentPicker"/>.
/// </summary>
[TemplatePart("PART_HexBox", typeof(TextBox))]
[TemplatePart("PART_PickButton", typeof(Button))]
[TemplatePart("PART_SaveButton", typeof(Button))]
[TemplatePart("PART_Phases", typeof(Panel))]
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

    public static KariHarmony[] Harmonies { get; } = Enum.GetValues<KariHarmony>();
    public static IValueConverter ToHex { get; } = new FuncValueConverter<Color, string>(KariAccentPicker.FormatHex);

    public Color Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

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

    private double _alphaPercent = 100;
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
            if (Color == Hsv.ToRgb()) return;
            var next = Color.ToHsv(); // gray has no hue and black no saturation either: keep the last ones
            SetCurrentValue(HsvProperty, new HsvColor(next.A, next.S == 0 ? Hsv.H : next.H, next.V == 0 ? Hsv.S : next.S, next.V));
        }
        else if (change.Property == HsvProperty)
        {
            SetCurrentValue(ColorProperty, Hsv.ToRgb());
            SetAndRaise(AlphaPercentProperty, ref _alphaPercent, Math.Round(Hsv.A * 100));
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_hexBox is { IsFocused: false }) _hexBox.Text = KariAccentPicker.FormatHex(Color);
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
