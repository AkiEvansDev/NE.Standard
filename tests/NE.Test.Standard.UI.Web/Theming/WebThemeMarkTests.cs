using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// Each palette writes its own mark (<c>Border2</c>) and border (<c>Border1</c>); the role reaches an author's colour as the border does.
/// </summary>
public sealed class WebThemeMarkTests
{
    [Fact]
    public void EachPaletteWritesItsOwnMark()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        Assert.Contains($"--ui-color-mark: {UIThemeDefaults.LightPalette.Mark.ToHex()};", ThemeCssTestMath.Block(css, "[data-ui-theme=\"light\"] {"), StringComparison.Ordinal);
        Assert.Contains($"--ui-color-mark: {UIThemeDefaults.DarkPalette.Mark.ToHex()};", ThemeCssTestMath.Block(css, "[data-ui-theme=\"dark\"] {"), StringComparison.Ordinal);
        Assert.NotEqual(UIThemeDefaults.LightPalette.Mark, UIThemeDefaults.DarkPalette.Mark);
    }

    [Fact]
    public void DarkPaletteWritesDistinctBorderAndMarkTokens()
    {
        var dark = ThemeCssTestMath.Block(WebThemeCssBuilder.Build(UIThemeDefaults.Default), "[data-ui-theme=\"dark\"] {");

        Assert.Contains("--ui-color-border: #2C2C2CFF;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-page-border: #2C2C2CFF;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-color-mark: #383838FF;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-page-mark: #383838FF;", dark, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAuthorsColourCanBeTheMark()
    {
        Assert.Equal("var(--ui-color-mark)", WebCssValues.ThemeColor(UIThemeColor.Mark));
        Assert.Equal("ui-color--mark", WebClassNames.Color(UIColorStyle.Mark));
    }
}
