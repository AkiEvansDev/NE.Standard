using System;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// The two marks a theme sets the tone of — a field's focused edge and a selection's line — a field's focused edge neutral by default
/// and the selection mark the brand's, each configurable on its own; written with the mode-free variables, on :root and on every themed
/// subtree, so a light subtree under a dark page resolves them against its own palette.
/// </summary>
public sealed class WebThemeMarkToneTests
{
    private const string Neutral = "color-mix(in srgb, var(--ui-color-on-surface) 20%, var(--ui-color-mark))";

    [Fact]
    public void ByDefaultFieldMarkIsNeutralAndSelectionMarkIsTheBrands()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        foreach (var block in new[] { Block(css, ":root {"), Block(css, "[data-ui-theme] {") })
        {
            Assert.DoesNotContain("--ui-mark-keyboard", block, StringComparison.Ordinal);
            Assert.Contains($"--ui-mark-field: {Neutral};", block, StringComparison.Ordinal);
            Assert.Contains("--ui-mark-selected: var(--ui-color-primary-mark);", block, StringComparison.Ordinal);
        }

        Assert.Contains($"--ui-color-primary-mark: {UIThemeDefaults.LightPalette.Primary.ToHex()};", Block(css, "[data-ui-theme=\"light\"] {"), StringComparison.Ordinal);
        Assert.Contains($"--ui-color-primary-mark: {UIThemeDefaults.DarkPalette.Primary.ToHex()};", Block(css, "[data-ui-theme=\"dark\"] {"), StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-mark-", Block(css, "[data-ui-theme=\"dark\"] {"), StringComparison.Ordinal);
    }

    [Fact]
    public void EachToneTurnsItsOwnMarkNeutralOrBrandAlone()
    {
        UITheme allBrand = UIThemeDefaults.Default with { FieldFocus = UIMarkTone.Brand };

        Assert.Empty(NeutralMarks(allBrand));
        Assert.Equal(["field"], NeutralMarks(UIThemeDefaults.Default));
        Assert.Equal(["selected"], NeutralMarks(allBrand with { SelectionMark = UIMarkTone.Neutral }));
    }

    private static string[] NeutralMarks(UITheme theme)
    {
        var block = Block(WebThemeCssBuilder.Build(theme), "[data-ui-theme] {");

        return Array.FindAll(["field", "selected"], mark => block.Contains($"--ui-mark-{mark}: {Neutral};", StringComparison.Ordinal));
    }

    private static string Block(string css, string header)
    {
        var start = css.IndexOf(header, StringComparison.Ordinal);

        Assert.True(start >= 0, $"No block {header}");

        return css[start..css.IndexOf('}', start, StringComparison.Ordinal)];
    }
}
