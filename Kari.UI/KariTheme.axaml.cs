using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;

namespace Kari.UI;

/// <summary>
/// Single-line Kari.UI design system theme for Avalonia.
/// Include via <c>&lt;kari:KariTheme Accent="Sky" /&gt;</c> inside <c>Application.Styles</c>.
/// Supports built-in presets (<see cref="Accent"/>) and arbitrary custom colors (<see cref="CustomAccentColor"/>).
/// </summary>
public class KariTheme : Styles
{
    private KariAccent _accent = KariAccent.Sky;
    private Color? _customAccentColor;
    private IResourceProvider? _accentDictionary;

    public KariTheme(IServiceProvider? sp = null)
    {
        AvaloniaXamlLoader.Load(sp, this);
        ApplyAccentPreset(_accent);
    }

    /// <summary>
    /// Selects one of the built-in accent palettes (<see cref="KariAccent.Sky"/> by default).
    /// Setting this property clears <see cref="CustomAccentColor"/> and dynamically updates all
    /// controls bound to <c>KariAccent*</c> tokens.
    /// </summary>
    public KariAccent Accent
    {
        get => _accent;
        set
        {
            if (_accent == value && _customAccentColor == null && _accentDictionary != null)
                return;
            _accent = value;
            _customAccentColor = null;
            ApplyAccentPreset(value);
        }
    }

    /// <summary>
    /// Optional custom accent color. When set to a non-null <see cref="Color"/>, derives a full
    /// balanced set of <c>KariAccent*</c> surface, border, gradient, text, and shadow tokens dynamically.
    /// Setting to <c>null</c> restores the active <see cref="Accent"/> preset.
    /// </summary>
    public Color? CustomAccentColor
    {
        get => _customAccentColor;
        set
        {
            if (_customAccentColor == value && _accentDictionary != null)
                return;
            _customAccentColor = value;
            if (value is { } color)
                ApplyCustomAccentDictionary(color);
            else
                ApplyAccentPreset(_accent);
        }
    }

    /// <summary>
    /// Returns the currently active primary accent <see cref="Color"/> (custom color if set, otherwise preset color).
    /// </summary>
    public Color EffectiveAccentColor => _customAccentColor ?? KariAccentCatalog.GetSwatchColor(_accent);

    /// <summary>
    /// Convenience helper to locate the active <see cref="KariTheme"/> instance on an <see cref="Application"/>.
    /// </summary>
    public static KariTheme? TryGetCurrent(Application? app = null)
    {
        var target = app ?? Application.Current;
        return target?.Styles.OfType<KariTheme>().FirstOrDefault();
    }

    /// <summary>
    /// Applies a persisted accent setting (either a preset name like "Sky" or a hex string like "#FF5E7E").
    /// </summary>
    public void ApplySavedAccent(string? presetName, string? customHex)
    {
        if (!string.IsNullOrWhiteSpace(customHex) && Color.TryParse(customHex.Trim(), out var parsed))
        {
            CustomAccentColor = parsed;
            return;
        }

        if (!string.IsNullOrWhiteSpace(presetName) && Enum.TryParse<KariAccent>(presetName.Trim(), ignoreCase: true, out var preset))
        {
            Accent = preset;
            return;
        }

        Accent = KariAccent.Sky;
    }

    private void ApplyAccentPreset(KariAccent accent)
    {
        var uri = new Uri($"avares://Kari.UI/Tokens/Accents/{accent}.axaml");
        var include = new ResourceInclude(uri) { Source = uri };
        ReplaceAccentDictionary(include);
    }

    private void ApplyCustomAccentDictionary(Color accent)
    {
        var full = Color.FromArgb(255, accent.R, accent.G, accent.B);
        var (h, s, l) = RgbToHsl(full);

        // Derive balanced dark-theme shades from any user color
        var solid = HslToRgb(h, Math.Min(1.0, s * 1.05), Math.Clamp(l - 0.17, 0.24, 0.46));
        var solidHover = HslToRgb(h, Math.Min(1.0, s * 1.04), Math.Clamp(l - 0.08, 0.32, 0.56));
        var solidPressed = HslToRgb(h, Math.Min(1.0, s * 1.05), Math.Clamp(l - 0.24, 0.18, 0.38));
        var textTint = HslToRgb(h, Math.Clamp(s * 0.95, 0.35, 1.0), Math.Clamp(Math.Max(l + 0.16, 0.76), 0.72, 0.88));
        var lightTint = HslToRgb(h, Math.Clamp(s * 0.9, 0.3, 1.0), 0.92);

        static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

        var dict = new ResourceDictionary
        {
            ["KariAccentColor"] = full,
            ["KariAccentSolidColor"] = solid,
            ["KariAccentSolidHoverColor"] = solidHover,
            ["KariAccentSolidPressedColor"] = solidPressed,
            ["KariAccentTintColor"] = WithAlpha(full, 0x2C),
            ["KariAccentTintHoverColor"] = WithAlpha(full, 0x38),
            ["KariAccentBorderColor"] = WithAlpha(full, 0x88),
            ["KariAccentBorderSubtleColor"] = WithAlpha(full, 0x66),
            ["KariAccentTextColor"] = textTint,
            ["KariAccentLightColor"] = lightTint,
            ["KariAccentSelectionColor"] = WithAlpha(full, 0x33),
            ["KariAccentTextSelectionColor"] = WithAlpha(full, 0x55),
            ["KariAccentMenuHoverColor"] = WithAlpha(full, 0x26),
            ["KariAccentTabBgColor"] = WithAlpha(full, 0x1C),
            ["KariAccentRowSelectedColor"] = WithAlpha(full, 0x24),
            ["KariAccentRowSelectedHoverColor"] = WithAlpha(full, 0x30),

            ["KariAccent"] = new SolidColorBrush(full),
            ["KariAccentSolid"] = new SolidColorBrush(solid),
            ["KariAccentSolidHover"] = new SolidColorBrush(solidHover),
            ["KariAccentSolidPressed"] = new SolidColorBrush(solidPressed),
            ["KariAccentTint"] = new SolidColorBrush(WithAlpha(full, 0x2C)),
            ["KariAccentTintHover"] = new SolidColorBrush(WithAlpha(full, 0x38)),
            ["KariAccentBorder"] = new SolidColorBrush(WithAlpha(full, 0x88)),
            ["KariAccentBorderSubtle"] = new SolidColorBrush(WithAlpha(full, 0x66)),
            ["KariAccentText"] = new SolidColorBrush(textTint),
            ["KariAccentLight"] = new SolidColorBrush(lightTint),
            ["KariAccentSelection"] = new SolidColorBrush(WithAlpha(full, 0x33)),
            ["KariAccentTextSelection"] = new SolidColorBrush(WithAlpha(full, 0x55)),
            ["KariAccentMenuHover"] = new SolidColorBrush(WithAlpha(full, 0x26)),
            ["KariAccentTabBg"] = new SolidColorBrush(WithAlpha(full, 0x1C)),
            ["KariAccentRowSelected"] = new SolidColorBrush(WithAlpha(full, 0x24)),
            ["KariAccentRowSelectedHover"] = new SolidColorBrush(WithAlpha(full, 0x30)),

            ["KariSliderActiveTrackBrush"] = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(solid, 0),
                    new GradientStop(full, 1)
                }
            },
            ["KariSliderActiveTrackVerticalBrush"] = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(solid, 0),
                    new GradientStop(full, 1)
                }
            },
            ["KariAccentHeroGradient"] = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(solidHover, 0),
                    new GradientStop(solid, 1)
                }
            },
            ["KariAccentHeroHoverGradient"] = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(full, 0),
                    new GradientStop(solidHover, 1)
                }
            },

            ["KariFocusRingShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 2, Color = WithAlpha(full, 0x24) }),
            ["KariSliderThumbHoverShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 3, Color = WithAlpha(full, 0x38) }),
            ["KariSliderThumbPressedShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 4, Color = WithAlpha(full, 0x4A) }),
            ["KariAccentHeroShadow"] = new BoxShadows(new BoxShadow { OffsetY = 2, Blur = 10, Spread = 0, Color = WithAlpha(solid, 0x48) }),
            ["KariAccentHeroHoverShadow"] = new BoxShadows(new BoxShadow { Blur = 14, Spread = 0, Color = WithAlpha(full, 0x66) })
        };

        ReplaceAccentDictionary(dict);
    }

    private void ReplaceAccentDictionary(IResourceProvider provider)
    {
        if (_accentDictionary != null)
            Resources.MergedDictionaries.Remove(_accentDictionary);

        Resources.MergedDictionaries.Add(provider);
        _accentDictionary = provider;
    }

    internal static (double H, double S, double L) RgbToHsl(Color c)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) * 0.5;

        if (Math.Abs(max - min) < 1e-6)
            return (0.0, 0.0, l);

        double d = max - min;
        double s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
        double h;
        if (Math.Abs(max - r) < 1e-6)
            h = (g - b) / d + (g < b ? 6.0 : 0.0);
        else if (Math.Abs(max - g) < 1e-6)
            h = (b - r) / d + 2.0;
        else
            h = (r - g) / d + 4.0;

        return (h * 60.0, s, l);
    }

    internal static Color HslToRgb(double h, double s, double l)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        s = Math.Clamp(s, 0.0, 1.0);
        l = Math.Clamp(l, 0.0, 1.0);

        double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = l - c * 0.5;

        double r, g, b;
        if (h < 60) (r, g, b) = (c, x, 0);
        else if (h < 120) (r, g, b) = (x, c, 0);
        else if (h < 180) (r, g, b) = (0, c, x);
        else if (h < 240) (r, g, b) = (0, x, c);
        else if (h < 300) (r, g, b) = (x, 0, c);
        else (r, g, b) = (c, 0, x);

        return Color.FromArgb(
            255,
            (byte)Math.Clamp(Math.Round((r + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((g + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((b + m) * 255.0), 0, 255));
    }
}
