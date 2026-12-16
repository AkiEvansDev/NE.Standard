using System;
using System.Drawing;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// The washes by mode: on the dark palette neutral — the pointer's 4 % and a chosen entry's 12 % of the text, with 3rd-degree
/// selected text (<c>#F6F6F6</c>) — over neutral grounds; the light one keeps the brand's 16 % for a chosen entry. Each palette writes
/// its own, so a light subtree under a dark page never inherits the dark ones.
/// </summary>
public sealed class WebThemeSelectedWashTests
{
    [Fact]
    public void EachPaletteWritesItsOwnWashesPopupBaseAndTint()
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);
        var light = ThemeCssTestMath.Block(css, "[data-ui-theme=\"light\"] {");
        var dark = ThemeCssTestMath.Block(css, "[data-ui-theme=\"dark\"] {");

        Assert.Contains("--ui-wash-hover-share: 10%;", light, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-hover: color-mix(in srgb, var(--ui-color-on-surface) var(--ui-wash-hover-share), transparent);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-selected: color-mix(in srgb, var(--ui-mark-selected) 16%, transparent);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-popup-base: var(--ui-color-background);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-tint-ground: var(--ui-color-background);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-tint-share: 20%;", light, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-descendant: color-mix(in srgb, var(--ui-mark-selected) 8%, transparent);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-text-selected: var(--ui-color-on-surface);", light, StringComparison.Ordinal);
        Assert.Contains("--ui-text-muted-share: 66%;", light, StringComparison.Ordinal);
        Assert.Contains("--ui-field-rest-share: 8%;", light, StringComparison.Ordinal);

        Assert.Contains("--ui-wash-hover-share: 8%;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-hover: color-mix(in srgb, var(--ui-color-on-surface) var(--ui-wash-hover-share), transparent);", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-selected: color-mix(in srgb, var(--ui-color-on-surface) 12%, transparent);", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-popup-base: var(--ui-color-background);", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-tint-ground: var(--ui-color-surface);", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-tint-share: 28%;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-descendant: color-mix(in srgb, var(--ui-color-on-surface) 12%, transparent);", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-text-selected: #F4F4F4;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-text-muted-share: 60%;", dark, StringComparison.Ordinal);
        Assert.Contains("--ui-field-rest-share: 8%;", dark, StringComparison.Ordinal);
    }

    /// <summary>A press is one share in both modes, written beside its wash so a control with a fill of its own mixes the share into it.</summary>
    [Fact]
    public void ThePressWashIsBuiltFromItsShare()
    {
        var root = ThemeCssTestMath.Block(WebThemeCssBuilder.Build(UIThemeDefaults.Default), ":root {");

        Assert.Contains("--ui-wash-active-share: 16%;", root, StringComparison.Ordinal);
        Assert.Contains("--ui-wash-active: color-mix(in srgb, var(--ui-color-on-surface) var(--ui-wash-active-share), transparent);", root, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDarkGroundsAreNeutralGreysAndOneInkStandsOnBoth()
    {
        UIColorPalette palette = UIThemeDefaults.DarkPalette;

        Assert.Equal(Color.FromArgb(20, 20, 20), palette.Background.ToColor());
        Assert.Equal(Color.FromArgb(30, 30, 30), palette.Surface.ToColor());
        Assert.Equal(palette.OnBackground.ToColor(), palette.OnSurface.ToColor());
        Assert.Equal(Color.FromArgb(216, 216, 216), palette.OnSurface.ToColor());
    }

    [Fact]
    public void ADarkChosenRowStandsFurtherOffThePageThanAHoveredOne()
    {
        UIColorPalette palette = UIThemeDefaults.DarkPalette;
        Color page = palette.Background.ToColor();
        Color text = palette.OnSurface.ToColor();
        Color hovered = ThemeCssTestMath.Composite(page, (text, 0.08));
        Color chosen = ThemeCssTestMath.Composite(page, (text, 0.12));

        Assert.True(ThemeCssTestMath.Luminance(chosen) > ThemeCssTestMath.Luminance(hovered), $"The chosen row ({chosen}) is dimmer than the hovered one ({hovered}).");
    }

    /// <summary>The light wash is the primary's, so a reader's own primary moves it; the words over it still read.</summary>
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, null)]
    [InlineData(true, "#000000FF")]
    [InlineData(false, "#000000FF")]
    [InlineData(true, "#FFFFFFFF")]
    [InlineData(false, "#FFFFFFFF")]
    [InlineData(true, "#F0DC78FF")]
    [InlineData(false, "#1E3A8AFF")]
    [InlineData(true, "#E11D48FF")]
    public void AChosenEntrysWordsReadOverItsWashOnEveryGroundWhateverThePrimary(bool light, string? primary)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;

        if (primary is not null)
            palette = palette.WithPrimary(ColorVariant.TryParseHex(primary, out ColorVariant own) ? own : throw new ArgumentException(primary));

        Color text = palette.OnSurface.ToColor();
        Color selectedInk = light ? text : Color.FromArgb(244, 244, 244);
        Color surface = palette.Surface.ToColor();
        // The wash: 16 % of --ui-mark-selected on a light palette, 12 % of --ui-color-on-surface on a dark one (AppendModeVariables).
        (Color Color, double Share) wash = light ? (palette.ResolvePrimaryMark().ToColor(), 0.16) : (text, 0.12);

        foreach ((var name, Color ground) in new[]
        {
            ("page", palette.Background.ToColor()),
            ("card", surface),
            ("popup", palette.Background.ToColor())
        })
        {
            var ratio = ThemeCssTestMath.Contrast(selectedInk, ThemeCssTestMath.Composite(ground, wash));

            Assert.True(ratio >= 4.5, $"A chosen entry's words over its wash on the {name} read {ratio:0.00}:1.");
        }
    }

    /// <summary>The mark stays raw AstralTeal on the default palettes and floors pale or very dark custom primaries so it always reads.</summary>
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, null)]
    [InlineData(true, "#000000FF")]
    [InlineData(false, "#000000FF")]
    [InlineData(true, "#FFFFFFFF")]
    [InlineData(false, "#FFFFFFFF")]
    [InlineData(true, "#F0DC78FF")]
    [InlineData(false, "#F0DC78FF")]
    [InlineData(true, "#1E3A8AFF")]
    [InlineData(false, "#1E3A8AFF")]
    [InlineData(true, "#E11D48FF")]
    [InlineData(false, "#E11D48FF")]
    [InlineData(true, "#7C3AEDFF")]
    [InlineData(false, "#7C3AEDFF")]
    public void AChosenEntrysMarkReadsOnEveryGroundWhateverThePrimary(bool light, string? primary)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;

        if (primary is null)
            Assert.Equal(palette.Primary, palette.ResolvePrimaryMark());
        else
            palette = palette.WithPrimary(ColorVariant.TryParseHex(primary, out ColorVariant own) ? own : throw new ArgumentException(primary));

        Color text = palette.OnSurface.ToColor();
        Color brand = palette.Primary.ToColor();
        // The emitted --ui-color-primary-mark (WebThemeCssBuilder's --ui-mark-selected when SelectionMark is Brand).
        Color mark = palette.ResolvePrimaryMark().ToColor();
        Color surface = palette.Surface.ToColor();
        // A tinted surface: the primary at the mode's share over the mode's ground (tint-share, tint-ground); the wash by mode.
        Color tinted = light ? ThemeCssTestMath.Composite(palette.Background.ToColor(), (brand, 0.20)) : ThemeCssTestMath.Composite(surface, (brand, 0.28));
        (Color Color, double Share) wash = light ? (mark, 0.16) : (text, 0.12);

        foreach ((var name, Color ground, var floor) in new[]
        {
            ("page", palette.Background.ToColor(), light ? 3.0 : 2.4),
            ("card", surface, light ? 3.0 : 2.4),
            ("page's wash", ThemeCssTestMath.Composite(palette.Background.ToColor(), wash), light ? 3.0 : 1.8),
            ("card's wash", ThemeCssTestMath.Composite(surface, wash), light ? 3.0 : 1.6),
            ("tinted ground's wash", ThemeCssTestMath.Composite(tinted, wash), !light ? 0.0 : primary is not null ? 2.9 : 3.0),
            ("tinted ground", tinted, light ? 3.0 : 0.0)
        })
        {
            var ratio = ThemeCssTestMath.Contrast(mark, ground);

            Assert.True(ratio >= floor, $"The mark on the {name} reads {ratio:0.00}:1.");
        }
    }
}
