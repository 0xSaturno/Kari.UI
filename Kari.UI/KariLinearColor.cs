using System;
using Avalonia.Media;

namespace Kari.UI;

/// <summary>
/// A color in linear light: the numbers of Unreal's <c>FLinearColor</c> and of shaders. Red, green and blue above 1 are brighter than white (HDR).
/// </summary>
public readonly record struct KariLinearColor(float R, float G, float B, float A = 1)
{
    /// <summary>The largest half float, the format of HDR render targets.</summary>
    public const double MaxChannel = 65504;

    public static KariLinearColor FromColor(Color color) => FromSrgb(color.R / 255.0, color.G / 255.0, color.B / 255.0, color.A / 255.0);

    internal static KariLinearColor FromSrgb(double r, double g, double b, double a, double intensity = 1) =>
        new((float)(ToLinear(r) * intensity), (float)(ToLinear(g) * intensity), (float)(ToLinear(b) * intensity), (float)a);

    /// <summary>The color as a screen shows it. What is above 1 is cut off.</summary>
    public Color ToColor()
    {
        static byte Byte(double unit) => (byte)Math.Round(Math.Min(1, unit) * 255);
        return Color.FromArgb(Byte(Usable(A)), Byte(ToSrgb(Usable(R))), Byte(ToSrgb(Usable(G))), Byte(ToSrgb(Usable(B))));
    }

    /// <summary>The color with its brightest channel at 1 at most, and what to multiply it with to get this one back.</summary>
    internal (KariLinearColor Base, double Intensity) Split()
    {
        double r = Usable(R), g = Usable(G), b = Usable(B), intensity = Math.Max(1, Math.Max(r, Math.Max(g, b)));
        return (new((float)(r / intensity), (float)(g / intensity), (float)(b / intensity), (float)Math.Min(1, Usable(A))), intensity);
    }

    // Not a number and negative become 0
    private static double Usable(float channel) => channel > 0 ? Math.Min(channel, MaxChannel) : 0;

    internal static double ToLinear(double srgb) => srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
    internal static double ToSrgb(double linear) => linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
}
