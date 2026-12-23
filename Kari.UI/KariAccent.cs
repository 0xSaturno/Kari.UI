using Avalonia.Media;

namespace Kari.UI;

/// <summary>
/// Built-in accent palette presets for <see cref="KariTheme"/>.
/// Consumers can also apply any custom color via <see cref="KariTheme.CustomAccentColor"/>.
/// </summary>
public enum KariAccent
{
    Sky,
    Teal,
    Emerald,
    Amber,
    Rose,
    Violet
}

/// <summary>
/// Metadata helpers for built-in <see cref="KariAccent"/> presets.
/// </summary>
public static class KariAccentCatalog
{
    public sealed record PresetInfo(KariAccent Accent, string Name, Color SwatchColor);

    public static readonly PresetInfo[] Presets =
    [
        new(KariAccent.Sky, "Sky", Color.Parse("#38BDF8")),
        new(KariAccent.Teal, "Teal", Color.Parse("#2DD4BF")),
        new(KariAccent.Emerald, "Emerald", Color.Parse("#34D399")),
        new(KariAccent.Amber, "Amber", Color.Parse("#FBBF24")),
        new(KariAccent.Rose, "Rose", Color.Parse("#FB7185")),
        new(KariAccent.Violet, "Violet", Color.Parse("#A78BFA")),
    ];

    public static Color GetSwatchColor(KariAccent accent) => accent switch
    {
        KariAccent.Sky => Color.Parse("#38BDF8"),
        KariAccent.Teal => Color.Parse("#2DD4BF"),
        KariAccent.Emerald => Color.Parse("#34D399"),
        KariAccent.Amber => Color.Parse("#FBBF24"),
        KariAccent.Rose => Color.Parse("#FB7185"),
        KariAccent.Violet => Color.Parse("#A78BFA"),
        _ => Color.Parse("#38BDF8")
    };
}
