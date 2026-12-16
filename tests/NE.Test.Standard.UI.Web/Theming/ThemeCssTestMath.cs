using System;
using System.Drawing;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// Shared CSS block extraction and sRGB/WCAG luminance, contrast and colour-mixing helpers for theme tests.
/// </summary>
internal static class ThemeCssTestMath
{
    internal static string Block(string css, string header)
    {
        var start = css.IndexOf(header, StringComparison.Ordinal);

        Assert.True(start >= 0, $"No block {header}");

        return css[start..css.IndexOf('}', start, StringComparison.Ordinal)];
    }

    internal static Color Composite(Color ground, params (Color Color, double Share)[] layers)
    {
        var rest = 1.0;
        var r = 0.0;
        var g = 0.0;
        var b = 0.0;

        foreach ((Color Color, double Share) layer in layers)
        {
            r += layer.Color.R * layer.Share;
            g += layer.Color.G * layer.Share;
            b += layer.Color.B * layer.Share;
            rest -= layer.Share;
        }

        return Color.FromArgb((int)Math.Round(r + (ground.R * rest)), (int)Math.Round(g + (ground.G * rest)), (int)Math.Round(b + (ground.B * rest)));
    }

    internal static Color Mix(Color first, Color second, double share)
        => Color.FromArgb(Channel(first.R, second.R, share), Channel(first.G, second.G, share), Channel(first.B, second.B, share));

    internal static double Contrast(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    internal static double Luminance(Color color)
        => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    internal static double Linear(byte channel)
    {
        var value = channel / 255.0;

        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    internal static string Hex(Color color)
        => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static int Channel(byte first, byte second, double share)
        => (int)Math.Round((first * share) + (second * (1 - share)));
}
