using System;
using System.Collections.Generic;
using System.Drawing;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>
/// The series a chart's lines, bars and sectors take: each default hue moved toward the page's text by the fewest tenths that read
/// 3:1 on the page and on a card of its own palette — lifted on the dark one, deepened on the light one — and still eight colours a
/// reader tells apart; an author's own run is the palette's as given.
/// </summary>
public sealed class UIColorPaletteSeriesTests
{
    private const double Graphic = 3.0;
    // Two neighbours in the run closer than this, in the RGB cube, would read as one colour in a legend.
    private const double Apart = 40;

    public static TheoryData<bool> Modes => [true, false];

    [Theory]
    [MemberData(nameof(Modes))]
    public void EverySeriesReadsAsAGraphicOnThePageAndOnACard(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;

        foreach (ColorVariant series in palette.Series)
        {
            Assert.True(UIColorContrast.Ratio(series, palette.Background) >= Graphic, $"{series.ToHex()} on the page: {UIColorContrast.Ratio(series, palette.Background):0.00}:1");
            Assert.True(UIColorContrast.Ratio(series, palette.Surface) >= Graphic, $"{series.ToHex()} on a card: {UIColorContrast.Ratio(series, palette.Surface):0.00}:1");
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void EverySeriesMovesTowardThePagesTextByTheFewestTenths(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        ColorAdjustment toText = light ? ColorAdjustment.Shade : ColorAdjustment.Tint;

        foreach (ColorVariant series in palette.Series)
        {
            Assert.True(series.Factor == 0 || series.Adjustment == toText, $"{series.Name} moves away from the page's text: {series.Adjustment}");

            if (series.Factor == 0)
                continue;

            ColorVariant before = series.Factor == 1 ? new ColorVariant(series.Name) : new ColorVariant(series.Name, toText, series.Factor - 1);

            Assert.False(UIColorContrast.Ratio(before, palette.Background) >= Graphic && UIColorContrast.Ratio(before, palette.Surface) >= Graphic, $"{series.Name} could stop a tenth sooner, at {before.ToHex()}");
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void NeighboursInTheRunStayApart(bool light)
    {
        IReadOnlyList<ColorVariant> run = (light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette).Series;

        Assert.Equal(8, run.Count);

        // Round the run, as a chart of more series than the run cycles it.
        for (var i = 0; i < run.Count; i++)
        {
            ColorVariant first = run[i];
            ColorVariant second = run[(i + 1) % run.Count];

            Assert.True(Distance(first.ToColor(), second.ToColor()) >= Apart, $"{first.ToHex()} and {second.ToHex()} read as one colour");
        }
    }

    [Fact]
    public void TheTwoThemesDrawTheirOwnRunFromTheSameHues()
    {
        IReadOnlyList<ColorVariant> light = UIThemeDefaults.LightPalette.Series;
        IReadOnlyList<ColorVariant> dark = UIThemeDefaults.DarkPalette.Series;

        Assert.Equal(light.Count, dark.Count);
        Assert.NotEqual(light, dark);

        for (var i = 0; i < light.Count; i++)
            Assert.Equal(light[i].Name, dark[i].Name);
    }

    [Fact]
    public void AnAuthorsOwnRunIsThePalettesAsGiven()
    {
        ColorVariant[] own = [new(ColorName.IronFog), new(ColorName.LunarYellow)];
        UIColorPalette palette = UIThemeDefaults.LightPalette with { Series = own };

        Assert.Equal(own, palette.Series);
        Assert.Equal(own, (palette with { Background = UIThemeDefaults.DarkPalette.Background }).Series);
    }

    [Fact]
    public void APaletteOnOtherGroundsDrawsTheRunForThem()
    {
        UIColorPalette palette = UIThemeDefaults.DarkPalette with { Background = UIThemeDefaults.LightPalette.Background, Surface = UIThemeDefaults.LightPalette.Surface };

        Assert.Equal(UIThemeDefaults.LightPalette.Series, palette.Series);
    }

    private static double Distance(Color first, Color second)
        => Math.Sqrt(Math.Pow(first.R - second.R, 2) + Math.Pow(first.G - second.G, 2) + Math.Pow(first.B - second.B, 2));
}
