using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kari.UI.Controls;

/// <summary>
/// Compact theme accent color picker combining curated Kari.UI presets,
/// a live 360-degree rainbow hue strip, and a monospace hex color input.
/// </summary>
[TemplatePart("PART_PresetsPanel", typeof(Panel))]
[TemplatePart("PART_HueStrip", typeof(KariHueStrip))]
[TemplatePart("PART_HexBox", typeof(TextBox))]
[TemplatePart("PART_ResetButton", typeof(Button))]
public class KariAccentPicker : TemplatedControl
{
    public static readonly StyledProperty<KariAccent> SelectedAccentProperty =
        AvaloniaProperty.Register<KariAccentPicker, KariAccent>(
            nameof(SelectedAccent),
            KariAccent.Sky,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<Color?> CustomColorProperty =
        AvaloniaProperty.Register<KariAccentPicker, Color?>(
            nameof(CustomColor),
            null,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> AutoApplyToThemeProperty =
        AvaloniaProperty.Register<KariAccentPicker, bool>(nameof(AutoApplyToTheme), true);

    public static readonly DirectProperty<KariAccentPicker, Color> ActiveColorProperty =
        AvaloniaProperty.RegisterDirect<KariAccentPicker, Color>(nameof(ActiveColor), o => o.ActiveColor);

    public static readonly DirectProperty<KariAccentPicker, IBrush> ActiveBrushProperty =
        AvaloniaProperty.RegisterDirect<KariAccentPicker, IBrush>(nameof(ActiveBrush), o => o.ActiveBrush);

    public static readonly DirectProperty<KariAccentPicker, string> ActiveHexProperty =
        AvaloniaProperty.RegisterDirect<KariAccentPicker, string>(nameof(ActiveHex), o => o.ActiveHex);

    public KariAccent SelectedAccent
    {
        get => GetValue(SelectedAccentProperty);
        set => SetValue(SelectedAccentProperty, value);
    }

    public Color? CustomColor
    {
        get => GetValue(CustomColorProperty);
        set => SetValue(CustomColorProperty, value);
    }

    public bool AutoApplyToTheme
    {
        get => GetValue(AutoApplyToThemeProperty);
        set => SetValue(AutoApplyToThemeProperty, value);
    }

    private Color _activeColor = KariAccentCatalog.GetSwatchColor(KariAccent.Sky);
    private IBrush _activeBrush = new SolidColorBrush(KariAccentCatalog.GetSwatchColor(KariAccent.Sky));
    private string _activeHex = "#38BDF8";

    public Color ActiveColor
    {
        get => _activeColor;
        private set => SetAndRaise(ActiveColorProperty, ref _activeColor, value);
    }

    public IBrush ActiveBrush
    {
        get => _activeBrush;
        private set => SetAndRaise(ActiveBrushProperty, ref _activeBrush, value);
    }

    public string ActiveHex
    {
        get => _activeHex;
        private set => SetAndRaise(ActiveHexProperty, ref _activeHex, value);
    }

    public event EventHandler? AccentChanged;

    private Panel? _presetsPanel;
    private KariHueStrip? _hueStrip;
    private TextBox? _hexBox;
    private Button? _resetButton;
    private readonly List<(KariAccent Accent, Button Button)> _presetButtons = new();
    private bool _syncing;

    /// <summary>
    /// Reads the active preset/custom color from <see cref="KariTheme"/> without re-triggering theme writes.
    /// </summary>
    public void SyncFromTheme(KariTheme? theme = null)
    {
        var t = theme ?? KariTheme.TryGetCurrent();
        if (t == null) return;

        _syncing = true;
        try
        {
            SetCurrentValue(SelectedAccentProperty, t.Accent);
            SetCurrentValue(CustomColorProperty, t.CustomAccentColor);
            RefreshVisualState(applyToTheme: false, raiseEvent: false);
        }
        finally
        {
            _syncing = false;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KariAutomationPeer(this, AutomationControlType.Group, () => "Accent color");

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_hueStrip != null) _hueStrip.HuePicked -= OnHuePicked;
        if (_hexBox != null)
        {
            _hexBox.KeyDown -= OnHexBoxKeyDown;
            _hexBox.LostFocus -= OnHexBoxLostFocus;
        }
        if (_resetButton != null) _resetButton.Click -= OnResetClick;

        _presetsPanel = e.NameScope.Find<Panel>("PART_PresetsPanel");
        _hueStrip = e.NameScope.Find<KariHueStrip>("PART_HueStrip");
        _hexBox = e.NameScope.Find<TextBox>("PART_HexBox");
        _resetButton = e.NameScope.Find<Button>("PART_ResetButton");

        BuildPresetSwatches();

        if (_hueStrip != null)
            _hueStrip.HuePicked += OnHuePicked;

        if (_hexBox != null)
        {
            _hexBox.KeyDown += OnHexBoxKeyDown;
            _hexBox.LostFocus += OnHexBoxLostFocus;
        }

        if (_resetButton != null)
            _resetButton.Click += OnResetClick;

        RefreshVisualState(applyToTheme: false, raiseEvent: false);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_syncing) return;

        if (change.Property == SelectedAccentProperty || change.Property == CustomColorProperty)
            RefreshVisualState(applyToTheme: AutoApplyToTheme, raiseEvent: true);
    }

    private void BuildPresetSwatches()
    {
        _presetButtons.Clear();
        if (_presetsPanel == null) return;
        _presetsPanel.Children.Clear();

        foreach (var preset in KariAccentCatalog.Presets)
        {
            var dot = new Border
            {
                Width = 11,
                Height = 11,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(preset.SwatchColor),
                VerticalAlignment = VerticalAlignment.Center
            };

            var label = new TextBlock
            {
                Text = preset.Name,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };

            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { dot, label }
            };

            var btn = new Button
            {
                Content = content,
                Classes = { "kariAccentSwatch" },
                Margin = new Thickness(0, 0, 6, 6)
            };
            ToolTip.SetTip(btn, $"{preset.Name} ({FormatHex(preset.SwatchColor)})");

            var captured = preset.Accent;
            btn.Click += (_, _) => SelectPreset(captured);

            _presetButtons.Add((captured, btn));
            _presetsPanel.Children.Add(btn);
        }
    }

    public void SelectPreset(KariAccent accent)
    {
        _syncing = true;
        try
        {
            SetCurrentValue(SelectedAccentProperty, accent);
            SetCurrentValue(CustomColorProperty, null);
        }
        finally
        {
            _syncing = false;
        }

        RefreshVisualState(applyToTheme: AutoApplyToTheme, raiseEvent: true);
    }

    public void SetCustomColor(Color color)
    {
        var opaque = Color.FromArgb(255, color.R, color.G, color.B);
        _syncing = true;
        try
        {
            SetCurrentValue(CustomColorProperty, opaque);
        }
        finally
        {
            _syncing = false;
        }

        RefreshVisualState(applyToTheme: AutoApplyToTheme, raiseEvent: true);
    }

    private void OnHuePicked(object? sender, double hue)
    {
        if (_syncing) return;
        var color = KariTheme.HslToRgb(hue, 0.88, 0.60);
        SetCustomColor(color);
    }

    private void OnHexBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitHexText();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_hexBox != null) _hexBox.Text = ActiveHex;
            e.Handled = true;
        }
    }

    private void OnHexBoxLostFocus(object? sender, RoutedEventArgs e) => CommitHexText();

    private void CommitHexText()
    {
        if (_hexBox == null) return;
        string raw = _hexBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(raw))
        {
            _hexBox.Text = ActiveHex;
            return;
        }

        if (!raw.StartsWith('#'))
            raw = "#" + raw;

        if (Color.TryParse(raw, out var parsed))
            SetCustomColor(parsed);
        else
            _hexBox.Text = ActiveHex;
    }

    private void OnResetClick(object? sender, RoutedEventArgs e) => SelectPreset(KariAccent.Sky);

    private void RefreshVisualState(bool applyToTheme, bool raiseEvent)
    {
        Color effective = CustomColor ?? KariAccentCatalog.GetSwatchColor(SelectedAccent);
        ActiveColor = effective;
        ActiveBrush = new SolidColorBrush(effective);
        ActiveHex = FormatHex(effective);

        foreach (var (accent, btn) in _presetButtons)
        {
            bool active = CustomColor == null && accent == SelectedAccent;
            btn.Classes.Set("active", active);
            AutomationProperties.SetName(btn, active ? $"{accent}, selected" : $"{accent}");
        }

        if (_hueStrip != null)
        {
            var (h, _, _) = KariTheme.RgbToHsl(effective);
            _hueStrip.Hue = h;
        }

        if (_hexBox != null && !_hexBox.IsFocused)
            _hexBox.Text = ActiveHex;

        if (applyToTheme && KariTheme.TryGetCurrent() is { } theme)
        {
            if (CustomColor is { } custom)
                theme.CustomAccentColor = custom;
            else
                theme.Accent = SelectedAccent;
        }

        if (raiseEvent)
            AccentChanged?.Invoke(this, EventArgs.Empty);
    }

    public static string FormatHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
