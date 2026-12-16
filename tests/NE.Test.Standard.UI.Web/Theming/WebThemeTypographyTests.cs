using System;
using System.Globalization;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>A role's size is written so its capitals stand an even number of whole pixels tall by the theme's cap height; its line height as authored.</summary>
public sealed class WebThemeTypographyTests
{
    [Theory]
    [InlineData("display", "28.169px")]
    [InlineData("title", "22.535px")]
    [InlineData("subtitle", "16.901px")]
    [InlineData("body", "14.085px")]
    [InlineData("caption", "11.268px")]
    [InlineData("overline", "11.268px")]
    public void TheDefaultRolesStandOnEvenCapitals(string role, string size)
        => Assert.Equal(size, Variable(WebThemeCssBuilder.Build(UIThemeDefaults.Default), $"text-{role}-font-size"));

    [Fact]
    public void TheDefaultRolesCapitalsAreEvenWholePixels()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        foreach (var role in (string[])["display", "title", "subtitle", "body", "caption", "overline"])
        {
            var size = double.Parse(Variable(css, $"text-{role}-font-size").TrimEnd('p', 'x'), CultureInfo.InvariantCulture);

            Assert.Equal(2d * Math.Round(size * 0.71 / 2d), size * 0.71, 0.001);
        }
    }

    [Fact]
    public void LineHeightsStayAsAuthored()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        Assert.Equal("20px", Variable(css, "text-body-line-height"));
        Assert.Equal("14px", Variable(css, "text-overline-line-height"));
    }

    [Fact]
    public void AnotherFacesCapHeightSnapsByItsOwnRatio()
    {
        UITheme theme = UIThemeDefaults.Default;
        var css = WebThemeCssBuilder.Build(theme with { Typography = theme.Typography with { FontFamily = "Georgia", CapHeight = 0.75 } });

        // 14 × 0.75 = 10.5 capitals to the even 10; 10 × 0.75 = 7.5 to 8; 12 × 0.75 = 9, halfway, up to 10.
        Assert.Equal("13.333px", Variable(css, "text-body-font-size"));
        Assert.Equal("10.667px", Variable(css, "text-overline-font-size"));
        Assert.Equal("13.333px", Variable(css, "text-caption-font-size"));
    }

    [Fact]
    public void AnAuthoredSizeOnEvenCapitalsIsKept()
    {
        UITheme theme = UIThemeDefaults.Default;
        var css = WebThemeCssBuilder.Build(theme with { Typography = theme.Typography with { CapHeight = 0.5, Body = theme.Typography.Body with { FontSize = 16 } } });

        Assert.Equal("16px", Variable(css, "text-body-font-size"));
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(1d)]
    [InlineData(-0.7d)]
    [InlineData(double.NaN)]
    public void ACapHeightOutsideTheFontSizeIsRefused(double capHeight)
    {
        UITheme theme = UIThemeDefaults.Default;

        _ = Assert.Throws<InvalidOperationException>(() => WebThemeCssBuilder.Build(theme with { Typography = theme.Typography with { CapHeight = capHeight } }));
    }

    [Theory]
    [InlineData("Geist", "\"Geist\"")]
    [InlineData("Geist, sans-serif", "\"Geist\", sans-serif")]
    [InlineData("Segoe UI,system-ui , Roboto", "\"Segoe UI\", system-ui, \"Roboto\"")]
    [InlineData("Inter, UI-Monospace", "\"Inter\", UI-Monospace")]
    [InlineData("Geist Mono, monospace", "\"Geist Mono\", monospace")]
    public void AFamilyListQuotesEachNameAndLeavesAGenericFamilyBare(string family, string css)
        => Assert.Equal(css, WebCssValues.FontFamily(family));

    [Fact]
    public void TheThemeWritesItsFamilyListAsOne()
    {
        UITheme theme = UIThemeDefaults.Default;

        Assert.Equal("\"Geist\", sans-serif", Variable(WebThemeCssBuilder.Build(theme with { Typography = theme.Typography with { FontFamily = "Geist, sans-serif" } }), "font-family"));
    }

    [Theory]
    [InlineData(",")]
    [InlineData(" , ,")]
    public void AListNamingNoFamilyIsRefused(string family)
        => _ = Assert.Throws<ArgumentException>(() => WebCssValues.FontFamily(family));

    private static string Variable(string css, string name)
    {
        var start = css.IndexOf($"--ui-{name}: ", StringComparison.Ordinal);

        Assert.True(start >= 0, $"--ui-{name} is not written.");

        start += name.Length + 7;

        return css[start..css.IndexOf(';', start, StringComparison.Ordinal)];
    }
}
