using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Kari.UI.Controls;

namespace Kari.UI;

/// <summary>
/// Single-line Kari.UI design system theme for Avalonia.
/// Include via <c>&lt;kari:KariTheme Accent="Sky" /&gt;</c> inside <c>Application.Styles</c>.
/// Supports built-in presets (<see cref="Accent"/>) and arbitrary custom colors (<see cref="CustomAccentColor"/>),
/// on a blue-tinted, black or gray base (<see cref="Tone"/>).
/// </summary>
public class KariTheme : Styles
{
    private KariAccent _accent = KariAccent.Sky;
    private Color? _customAccentColor;
    private IResourceProvider? _accentDictionary;
    private KariTone _tone;
    private ResourceDictionary? _toneDictionary;

    public KariTheme(IServiceProvider? sp = null)
    {
        AvaloniaXamlLoader.Load(sp, this);
#if AVALONIA12
        Insert(0, new StyleInclude((Uri?)null) { Source = new Uri("avares://Kari.UI/Themes/Avalonia12.axaml") });
#endif
        ApplyAccent();
    }

#if AVALONIA12
    static KariTheme()
    {
        // Avalonia 12 ends the animations of a theme when their control leaves the window, and does not start them when it comes back.
        Control.LoadedEvent.AddClassHandler<Control>((control, _) =>
        {
            string? running = control switch
            {
                KariSpinner { IsActive: true } => ":active",
                KariEasingPreview { IsPlaying: true } => ":playing",
                ProgressBar { IsIndeterminate: true } => ":indeterminate",
                _ => null
            };
            if (running == null) return;
            ((IPseudoClasses)control.Classes).Set(running, false);
            ((IPseudoClasses)control.Classes).Set(running, true);
        });

        // Selectors cannot read IsSelected, and CarouselPage.peek dims the other pages
        SelectingItemsControl.IsSelectedProperty.Changed.AddClassHandler<Control>((item, e) =>
        {
            if (item.Parent is CarouselPage or Carousel) item.Classes.Set("current", e.GetNewValue<bool>());
        });

        // The outermost visible dot of a PipsPager is smaller where more pages follow
        ScrollViewer.ScrollChangedEvent.AddClassHandler<PipsPager>((pager, e) =>
        {
            if (e.Source is not ScrollViewer { TemplatedParent: ListBox list } viewer) return;
            bool across = pager.Orientation == Orientation.Horizontal;
            var (offset, view, all) = (viewer.Offset, viewer.Viewport, viewer.Extent);
            double from = across ? offset.X : offset.Y, to = from + (across ? view.Width : view.Height), end = across ? all.Width : all.Height;
            foreach (var pip in list.GetRealizedContainers())
            {
                double middle = across ? pip.Bounds.Center.X : pip.Bounds.Center.Y, size = across ? pip.Bounds.Width : pip.Bounds.Height;
                pip.Classes.Set("edge", from > 1 && middle < from + size || to < end - 1 && middle > to - size);
            }
        });
    }
#else
    // Avalonia 11 must be told which layers belong to a popup. Avalonia 12 dropped the property, so the templates cannot set it.
    static KariTheme() => TemplatedControl.TemplateAppliedEvent.AddClassHandler<TemplatedControl>((control, e) =>
    {
        if (control is PopupRoot or OverlayPopupHost && e.NameScope.Find<VisualLayerManager>("PART_VisualLayerManager") is { } layers)
            layers.IsPopup = true;
    });
#endif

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
            ApplyAccent();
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
            ApplyAccent();
        }
    }

    /// <summary>The base colors: <see cref="KariTone.Blue"/> by default. Can be changed while the app runs.</summary>
    public KariTone Tone
    {
        get => _tone;
        set
        {
            if (_tone == value) return;
            _tone = value;
            if (_toneDictionary != null)
                Resources.MergedDictionaries.Remove(_toneDictionary);
            _toneDictionary = null;
            ApplyAccent();
            if (value == KariTone.Blue) return;

            var tokens = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Kari.UI/Tokens/KariColors.axaml"));
            _toneDictionary = new ResourceDictionary();
            foreach (var (key, token) in tokens.Keys.Select(key => ((string)key, tokens[key])).ToArray())
            {
                if (token is not Color color) continue;
                color = IsBaseGray(color) ? InTone(color) : Lifted(color);
                _toneDictionary[key] = color;
                _toneDictionary[key[..^"Color".Length]] = new SolidColorBrush(color);
            }
            Resources.MergedDictionaries.Add(_toneDictionary);
        }
    }

    /// <summary>
    /// A color of the blue-tinted base in the current <see cref="Tone"/>, for what an app draws itself. Colors that are not a
    /// blue-tinted gray come back unchanged. Can be called from the render thread.
    /// </summary>
    public Color InTone(Color color)
    {
        if (_tone == KariTone.Blue || !IsBaseGray(color))
            return color;
        if (_tone == KariTone.Gray)
        {
            double linear = Lift(Luminance(color));
            byte level = (byte)Math.Round(255 * KariLinearColor.ToSrgb(linear));
            return Color.FromArgb(color.A, level, level, level);
        }
        double light = 0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B;
        if (light < 60) light = Math.Max(0, (light - 14) * 60 / 46); // the canvas (14) becomes black, from 60 on it stays as light as it was
        byte gray = (byte)Math.Round(light);
        return Color.FromArgb(color.A, gray, gray, gray);
    }

    private static bool IsBaseGray(Color color) => color.R <= color.G && color.G <= color.B && color.B - color.R <= 64;

    /// <summary>
    /// The luminance in <see cref="KariTone.Gray"/>. (luminance + 0.05) times one factor leaves every contrast ratio as it is in blue;
    /// the factor makes the canvas #282828. Light colors have less room, so from 0.4 on the steps shrink up to white.
    /// </summary>
    private static double Lift(double luminance) => luminance <= 0.4 ? 1.31 * (luminance + 0.05) - 0.05 : 0.5395 + (luminance - 0.4) * 0.7675;

    /// <summary>An accent or status color, as much lighter as the surfaces are in the current tone.</summary>
    private Color Lifted(Color color)
    {
        if (_tone != KariTone.Gray) return color;
        var lifted = WithContrast(color, Colors.Black, (Lift(Luminance(color)) + 0.05) / 0.05);
        return Color.FromArgb(color.A, lifted.R, lifted.G, lifted.B);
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

    private void ApplyAccent()
    {
        var uri = new Uri($"avares://Kari.UI/Tokens/Accents/{_accent}.axaml");
        if (_customAccentColor is { } custom)
            ApplyAccentDictionary(custom, null);
        else if (_tone == KariTone.Gray)
            ApplyAccentDictionary(EffectiveAccentColor, (ResourceDictionary)AvaloniaXamlLoader.Load(uri));
        else
            ReplaceAccentDictionary(new ResourceInclude(uri) { Source = uri });
    }

    /// <summary>Derives every accent token from one color, except for what a preset already chose: its buttons and its text.</summary>
    private void ApplyAccentDictionary(Color accent, ResourceDictionary? preset)
    {
        Color Chosen(string key, Color derived) => preset?[key] is Color color ? color : derived;
        var full = Color.FromArgb(255, accent.R, accent.G, accent.B);
        var (h, s, l) = RgbToHsl(full);

        // Derive balanced dark-theme shades from any user color. The ratios are WCAG 2.1 AA (4.5 for text) with some room:
        // the accent on the lightest surface, and white text on the filled buttons.
        full = Lifted(WithContrast(full, Color.Parse("#232E45"), 4.55));
        var solid = Chosen("KariAccentSolidColor", WithContrast(HslToRgb(h, Math.Min(1.0, s * 1.05), Math.Clamp(l - 0.17, 0.24, 0.46)), Colors.White, 5.3));
        var solidHover = Chosen("KariAccentSolidHoverColor", WithContrast(HslToRgb(h, Math.Min(1.0, s * 1.04), Math.Clamp(l - 0.08, 0.32, 0.56)), Colors.White, 4.55));
        var solidPressed = Chosen("KariAccentSolidPressedColor", WithContrast(HslToRgb(h, Math.Min(1.0, s * 1.05), Math.Clamp(l - 0.24, 0.18, 0.38)), Colors.White, 7));
        var textTint = Lifted(Chosen("KariAccentTextColor", WithContrast(HslToRgb(h, Math.Clamp(s * 0.95, 0.35, 1.0), Math.Clamp(Math.Max(l + 0.16, 0.76), 0.72, 0.88)), Color.Parse("#232E45"), 5.9)));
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
            ["KariAccentBorderColor"] = WithAlpha(full, 0xB0),
            ["KariAccentBorderSubtleColor"] = WithAlpha(full, 0xAC),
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
            ["KariAccentBorder"] = new SolidColorBrush(WithAlpha(full, 0xB0)),
            ["KariAccentBorderSubtle"] = new SolidColorBrush(WithAlpha(full, 0xAC)),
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
                    new GradientStop(solidHover, 0),
                    new GradientStop(solidHover, 1)
                }
            },

            ["KariFocusRingShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 1, Color = WithAlpha(full, 0xB0) }),
            ["KariSelectedShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 1, IsInset = true, Color = WithAlpha(full, 0xB0) }),
            ["KariSliderThumbHoverShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 3, Color = WithAlpha(full, 0x38) }),
            ["KariSliderThumbPressedShadow"] = new BoxShadows(new BoxShadow { Blur = 0, Spread = 4, Color = WithAlpha(full, 0x4A) }),
            ["KariAccentHeroShadow"] = new BoxShadows(new BoxShadow { OffsetY = 2, Blur = 10, Spread = 0, Color = WithAlpha(solid, 0x48) }),
            ["KariAccentHeroHoverShadow"] = new BoxShadows(new BoxShadow { Blur = 14, Spread = 0, Color = WithAlpha(full, 0x66) })
        };

        ReplaceAccentDictionary(dict);
    }

    /// <summary>The contrast ratio of WCAG 2.1 between two opaque colors, from 1 to 21.</summary>
    public static double ContrastRatio(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Linear(byte channel) => KariLinearColor.ToLinear(channel / 255.0);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    /// <summary>The color, lighter on a dark background or darker on a light one until it has the contrast ratio.</summary>
    private static Color WithContrast(Color color, Color background, double ratio)
    {
        var (h, s, l) = RgbToHsl(color);
        double step = ContrastRatio(background, Colors.White) > ContrastRatio(background, Colors.Black) ? 0.005 : -0.005;
        while (ContrastRatio(color, background) < ratio && l + step is > 0 and < 1)
            color = HslToRgb(h, s, l += step);
        return color;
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
