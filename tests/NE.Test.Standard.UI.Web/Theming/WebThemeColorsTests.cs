using System;
using System.Linq;
using System.Text.Json;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// A reader's own primary and accent: what stands on them, writes in them or shares their hue follows by the palette's one rule, the
/// text on them and their ink read 4.5:1 however pale the colour, and the page carries them as a block of variables after the
/// application's stylesheet — the block the hub answers a live switch with.
/// </summary>
public sealed class WebThemeColorsTests
{
    private static readonly ColorVariant PaleYellow = new(ColorName.Photon);
    private static readonly ColorVariant Lemon = new(ColorName.NebulaLemon);
    private static readonly ColorVariant Blue = new(ColorName.QuantumBlue);
    private static readonly ColorVariant Red = new(ColorName.Flare);

    [Fact]
    public void APalettesOwnColoursGiveThePaletteBackAndNoBlock()
    {
        UITheme theme = UIThemeDefaults.Default;

        Assert.Same(theme.Light, theme.Light.WithPrimary(theme.Light.Primary));
        Assert.Same(theme.Dark, theme.Dark.WithAccent(theme.Dark.Accent));
        Assert.Empty(WebThemeCssBuilder.BuildColors(theme, UIThemeColors.Create(theme.Light.Primary, theme.Light.Accent)));
        Assert.Empty(WebThemeCssBuilder.BuildColors(theme, new UIThemeColors()));
        Assert.Empty(WebThemeCssBuilder.BuildColors(theme, colors: null));
    }

    /// <summary>The session's colours and an application's palette given the same colour come out the same.</summary>
    [Fact]
    public void AReadersColoursTakeTheRuleAnApplicationsPaletteTakes()
    {
        UITheme theme = UIThemeDefaults.Default;
        UITheme own = UIThemeColors.Create(PaleYellow, Red).ApplyTo(theme);

        UIColorPalette light = theme.Light.WithPrimary(PaleYellow).WithAccent(Red);
        UIColorPalette dark = theme.Dark.WithPrimary(PaleYellow).WithAccent(Red);

        Assert.Equal(light, own.Light);
        Assert.Equal(dark, own.Dark);

        var css = WebThemeCssBuilder.BuildColors(theme, UIThemeColors.Create(PaleYellow, Red));

        Assert.Contains($"--ui-color-on-primary: {light.OnPrimary.ToHex()};", ThemeCssTestMath.Block(css, "[data-ui-theme=\"light\"] {"), StringComparison.Ordinal);
        Assert.Contains($"--ui-color-primary-ink: {dark.PrimaryInk.ToHex()};", ThemeCssTestMath.Block(css, "[data-ui-theme=\"dark\"] {"), StringComparison.Ordinal);
        Assert.Contains($"--ui-color-focus-ring: {dark.FocusRing.ToHex()};", ThemeCssTestMath.Block(css, "[data-ui-theme=\"dark\"] {"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextOnABrandColourAndItsInkReadHoweverPaleOrDarkTheColour(bool lightTheme)
    {
        UIColorPalette palette = lightTheme ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;

        foreach (ColorVariant color in new[] { PaleYellow, Lemon, Blue, Red })
        {
            UIColorPalette own = palette.WithPrimary(color).WithAccent(color);

            AssertReads($"text on {color.Name}", own.OnPrimary, own.Primary);
            AssertReads($"text on {color.Name} as accent", own.OnAccent, own.Accent);
            AssertReads($"{color.Name} as words on the page", own.PrimaryInk, own.Background);
            AssertReads($"{color.Name} as accent words on the page", own.AccentInk, own.Background);
        }
    }

    [Fact]
    public void APaleYellowGetsTheDarkTextAndADeeperInkInTheLightTheme()
    {
        UIColorPalette own = UIThemeDefaults.LightPalette.WithPrimary(PaleYellow);

        Assert.Equal(UIThemeDefaults.LightPalette.OnBackground, own.OnPrimary);
        Assert.Equal(ColorAdjustment.Shade, own.PrimaryInk.Adjustment);
        Assert.Equal(PaleYellow.Name, own.PrimaryInk.Name);
    }

    [Fact]
    public void SelectedAndTheFocusRingFollowTheAccentTheyAreDrawnFrom()
    {
        UIColorPalette dark = UIThemeDefaults.DarkPalette.WithAccent(Red);

        Assert.Equal(new ColorVariant(ColorName.Flare, UIThemeDefaults.DarkPalette.Selected.Adjustment, UIThemeDefaults.DarkPalette.Selected.Factor, UIThemeDefaults.DarkPalette.Selected.Opacity), dark.Selected);
        Assert.Equal(Red, dark.FocusRing);

        // One the application drew from elsewhere stays its own.
        UIColorPalette own = (UIThemeDefaults.DarkPalette with { FocusRing = Blue }).WithAccent(Red);

        Assert.Equal(Blue, own.FocusRing);
    }

    [Fact]
    public void TheBlockSetsOnlyTheThemesItMovesUnderTheThemesOwnSelectors()
    {
        var css = WebThemeCssBuilder.BuildColors(UIThemeDefaults.Default, new UIThemeColors { LightPrimary = PaleYellow });

        Assert.Contains("[data-ui-theme=\"light\"] {", css, StringComparison.Ordinal);
        Assert.Contains("@media (prefers-color-scheme: light) {\n[data-ui-theme=\"auto\"] {".Replace("\n", Environment.NewLine, StringComparison.Ordinal), css, StringComparison.Ordinal);
        Assert.DoesNotContain("dark", css, StringComparison.Ordinal);
        Assert.Contains("--ui-color-primary: #F0DC78FF;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-color-background", css, StringComparison.Ordinal);
    }

    /// <summary>What the colours move in the application's stylesheet is exactly what their block writes, in each theme.</summary>
    [Fact]
    public void TheBlockWritesEveryVariableTheColoursMoveAndNoOther()
    {
        UITheme theme = UIThemeDefaults.Default;
        UIThemeColors colors = UIThemeColors.Create(PaleYellow, Red);

        var before = WebThemeCssBuilder.Build(theme);
        var after = WebThemeCssBuilder.Build(colors.ApplyTo(theme));
        var block = WebThemeCssBuilder.BuildColors(theme, colors);

        foreach (var selector in new[] { "[data-ui-theme=\"light\"] {", "[data-ui-theme=\"dark\"] {" })
        {
            string[] moved = [.. Lines(ThemeCssTestMath.Block(after, selector)).Except(Lines(ThemeCssTestMath.Block(before, selector)))];

            Assert.NotEmpty(moved);
            Assert.Equal(moved.Order(StringComparer.Ordinal), Lines(ThemeCssTestMath.Block(block, selector)).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void TheShellCarriesTheColoursRightAfterTheThemesStylesheet()
    {
        UIThemeColors colors = UIThemeColors.Create(PaleYellow);

        var html = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [], ThemeColors = colors });
        var plain = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [] });

        var theme = html.IndexOf($" {WebAttributes.ThemeStylesheet}>", StringComparison.Ordinal);
        var own = html.IndexOf($"<style {WebAttributes.ThemeColors}>", StringComparison.Ordinal);

        Assert.True(theme >= 0 && own > theme, "The reader's colours do not follow the theme's stylesheet.");
        Assert.Equal(own, html.IndexOf('<', theme, StringComparison.Ordinal));
        Assert.Contains(WebThemeCssBuilder.BuildColors(UIThemeDefaults.Default, colors), html, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.ThemeColors, plain, StringComparison.Ordinal);
    }

    /// <summary>Each colour travels as the text a colour input writes back, so the page can hand the colours back as it got them.</summary>
    [Fact]
    public void ColoursTravelAsTheirTextAndReadBack()
    {
        JsonSerializerOptions options = UIWireJson.CreateOptions();
        UIThemeColors colors = new() { LightPrimary = PaleYellow, DarkAccent = new ColorVariant(ColorName.Flare, ColorAdjustment.Tint, 2) };

        using JsonDocument effect = JsonDocument.Parse(JsonSerializer.Serialize<ClientEffect>(new SetThemeColorsEffect(colors), options));
        JsonElement wire = effect.RootElement.GetProperty("colors");

        Assert.Equal("Photon/None/0/255", wire.GetProperty("lightPrimary").GetString());
        Assert.Equal("Flare/Tint/2/255", wire.GetProperty("darkAccent").GetString());
        Assert.False(wire.TryGetProperty("darkPrimary", out _));
        Assert.Equal(colors, JsonSerializer.Deserialize<UIThemeColors>(wire.GetRawText(), options));
        Assert.Equal(new UIThemeColors { LightPrimary = ColorVariant.TryParseHex("#F0DC78FF", out ColorVariant hex) ? hex : default }, JsonSerializer.Deserialize<UIThemeColors>("""{"lightPrimary":"#F0DC78FF"}""", options));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIThemeColors>("""{"lightPrimary":"@Primary"}""", options));
        Assert.Null(new SetThemeColorsEffect(new UIThemeColors()).Colors);
    }

    /// <summary>A member the colours do not have is refused, as a moment's is, whatever its value; a colour that is no text likewise.</summary>
    [Fact]
    public void ColoursWithAMemberTheyDoNotHaveOrAColourThatIsNoTextAreRefused()
    {
        JsonSerializerOptions options = UIWireJson.CreateOptions();

        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIThemeColors>("""{"lightPrimary":"#F0DC78FF","brand":"#000000FF"}""", options));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIThemeColors>("""{"brand":{"nested":[1,2]}}""", options));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIThemeColors>("""{"darkAccent":12}""", options));
    }

    private static void AssertReads(string what, ColorVariant ink, ColorVariant ground)
    {
        var ratio = UIColorContrast.Ratio(ink, ground);

        Assert.True(ratio >= 4.5, $"{what} reads {ratio:0.00}:1.");
    }

    private static string[] Lines(string declarations)
        => [.. declarations.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(static line => line.StartsWith("--", StringComparison.Ordinal))];
}
