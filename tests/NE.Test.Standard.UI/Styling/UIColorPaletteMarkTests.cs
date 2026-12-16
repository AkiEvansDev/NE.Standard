using System;
using System.Drawing;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>
/// A palette carries two structural edge tokens: <see cref="UIColorPalette.Border"/> (Border1 — subtle structural dividers and popups) and
/// <see cref="UIColorPalette.Mark"/> (Border2 — stronger outlines for inputs, toggles and segmented capsules).
/// </summary>
public sealed class UIColorPaletteMarkTests
{
    public static TheoryData<bool> Modes => [true, false];

    [Theory]
    [MemberData(nameof(Modes))]
    public void TheMarkStandsFurtherFromTheGroundsThanTheBorder(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        Color mark = palette.Mark.ToColor();
        Color border = palette.Border.ToColor();

        foreach (Color ground in new[] { palette.Background.ToColor(), palette.Surface.ToColor() })
        {
            var markContrast = Contrast(Over(mark, mark.A / 255.0, ground), ground);
            var borderContrast = Contrast(Over(border, border.A / 255.0, ground), ground);

            Assert.True(markContrast > borderContrast, $"Mark ({palette.Mark.ToHex()}, {markContrast:0.00}:1) does not stand further than Border ({palette.Border.ToHex()}, {borderContrast:0.00}:1) on {ground}.");
        }
    }

    [Fact]
    public void TheDefaultPalettesCarryTheirExplicitMarksAndBorders()
    {
        Assert.Equal("#CCCCC8FF", UIThemeDefaults.LightPalette.Mark.ToHex());
        Assert.Equal("#383838FF", UIThemeDefaults.DarkPalette.Mark.ToHex());
        Assert.Equal("#2C2C2CFF", UIThemeDefaults.DarkPalette.Border.ToHex());
    }

    [Fact]
    public void AnAuthorsOwnMarkIsThePalettesAsGiven()
    {
        ColorVariant own = new(ColorName.NovaPurple);
        UIColorPalette palette = UIThemeDefaults.LightPalette with { Mark = own };

        Assert.Equal(own, palette.Mark);
        Assert.Equal(own, (palette with { Background = UIThemeDefaults.DarkPalette.Background }).Mark);
    }

    [Fact]
    public void AReadersPrimaryLeavesTheMarkAsItIs()
        => Assert.Equal(UIThemeDefaults.LightPalette.Mark, UIThemeDefaults.LightPalette.WithPrimary(ColorVariant.FromRgb(0xE1, 0x1D, 0x48)).Mark);

    private static Color Over(Color top, double share, Color ground)
        => Color.FromArgb((int)Math.Round((top.R * share) + (ground.R * (1 - share))), (int)Math.Round((top.G * share) + (ground.G * (1 - share))), (int)Math.Round((top.B * share) + (ground.B * (1 - share))));

    private static double Contrast(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
        => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;

        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
