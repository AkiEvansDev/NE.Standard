using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// A badge tinted or outlined in a colour writes its words in that colour's ink lifted for the tint, and they read 4.5:1 on the page and
/// on a card, over the tint and with none under them; a plain badge, with no ground of its own, writes its glyph in the muted ink, which
/// reads as words on the page and a card. A raw colour's words are shaded from it to the theme's bounds and read the same way.
/// </summary>
public sealed class WebThemeInkContrastTests
{
    // A tinted badge's ground is 16 % of the raw colour (@ui-own-tint-share); the theme lifts an ink on it toward the text, a brand ink by
    // 56 %, a status ink by 80 %.
    private const double TintShare = 0.16;
    private const double BrandInkShare = 0.56;
    private const double StatusInkShare = 0.80;
    // tokens.less's @ui-text-muted on a ground with no on-colour of its own: the text at @ui-text-muted-share (64% in dark mode, 70% in light mode).
    private const double MutedShare = 0.60;
    private const double LightMutedShare = 0.66;
    private const double Readable = 4.5;

    /// <summary>
    /// The share these inks are judged on is the one drawn: the theme's tint, which it bounds a raw colour's ink against and the
    /// stylesheet draws (ThemeShareSyncTests).
    /// </summary>
    [Fact]
    public void TheTintIsTheOneDrawn()
    {
        var bound = (double)typeof(WebThemeCssBuilder).GetField("BadgeTintShare", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;

        Assert.Equal(TintShare, bound);
    }

    /// <summary>The muted ink judged here is the stylesheet's: its share of the text is the one tokens.less draws.</summary>
    [Fact]
    public void TheMutedShareIsTheOneDrawn()
    {
        var tokens = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "core", "tokens.less"));

        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"@ui-text-muted-share: {MutedShare:0.00};"), tokens, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStatusInkLiftedForItsTintedOrOutlinedBadgeReadsOverThePageAndACard(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        Color text = palette.OnSurface.ToColor();

        AssertReads(palette, "Info", palette.Info, ThemeCssTestMath.Mix(palette.InfoInk.ToColor(), text, StatusInkShare));
        AssertReads(palette, "Warning", palette.Warning, ThemeCssTestMath.Mix(palette.WarningInk.ToColor(), text, StatusInkShare));
        AssertReads(palette, "Success", palette.Success, ThemeCssTestMath.Mix(palette.SuccessInk.ToColor(), text, StatusInkShare));
        AssertReads(palette, "Danger", palette.Danger, ThemeCssTestMath.Mix(palette.DangerInk.ToColor(), text, StatusInkShare));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABrandInkLiftedForItsTintedOrOutlinedBadgeReadsOverThePageAndACard(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        Color text = palette.OnSurface.ToColor();

        AssertReads(palette, "Primary", palette.Primary, ThemeCssTestMath.Mix(palette.PrimaryInk.ToColor(), text, BrandInkShare));
        AssertReads(palette, "Accent", palette.Accent, ThemeCssTestMath.Mix(palette.AccentInk.ToColor(), text, BrandInkShare));
    }

    [Theory]
    [InlineData("primary", "56%")]
    [InlineData("accent", "56%")]
    [InlineData("info", "80%")]
    [InlineData("warning", "80%")]
    [InlineData("success", "80%")]
    [InlineData("danger", "80%")]
    public void ThemeEmitsEachInkLiftedForATintedGround(string role, string share)
    {
        var css = WebThemeCssBuilder.Build(UIThemeDefaults.Default);

        Assert.Contains($"--ui-color-{role}-ink-on-tint: color-mix(in srgb, var(--ui-color-{role}-ink) {share}, var(--ui-color-on-surface));", css, StringComparison.Ordinal);
    }

    // Light ones that vanish on a light page, dark ones that vanish on a dark one, and some between.
    public static TheoryData<string> RawColors => ["#F2C94C", "#FFEB3B", "#00E5FF", "#B2FF59", "#FF80AB", "#E0E0E0", "#DC5050", "#1A237E", "#212121", "#4A148C"];

    [Theory]
    [MemberData(nameof(RawColors))]
    public void ARawColoursInkReadsOverItsTintOrNoneOnThePageAndACardInBothThemes(string hex)
    {
        UITheme theme = UIThemeDefaults.Default;

        AssertRawInkReads(theme, light: true, hex);
        AssertRawInkReads(theme, light: false, hex);
    }

    // The bounds are the theme's own: a cream page with brown words, a navy one with pale blue words.
    [Theory]
    [MemberData(nameof(RawColors))]
    public void ARawColoursInkReadsOnAThemeWithGroundsOfItsOwn(string hex)
    {
        UITheme theme = UIThemeDefaults.Default with
        {
            Light = UIThemeDefaults.LightPalette with { Background = ColorVariant.FromRgb(0xFB, 0xF6, 0xE9), Surface = ColorVariant.FromRgb(0xEE, 0xE2, 0xC4), OnSurface = ColorVariant.FromRgb(0x3A, 0x2E, 0x1F) },
            Dark = UIThemeDefaults.DarkPalette with { Background = ColorVariant.FromRgb(0x0E, 0x16, 0x2B), Surface = ColorVariant.FromRgb(0x1B, 0x26, 0x45), OnSurface = ColorVariant.FromRgb(0xE6, 0xEC, 0xFF) }
        };

        AssertRawInkReads(theme, light: true, hex);
        AssertRawInkReads(theme, light: false, hex);
    }

    [Fact]
    public void ARawColourKeepsItsHueAndMovesNoFurtherThanItMust()
    {
        UITheme theme = UIThemeDefaults.Default;
        Color gold = Color.FromArgb(0xF2, 0xC9, 0x4C);
        Color lightInk = RawInk(gold, Bound(theme, light: true, "max"), Bound(theme, light: true, "min"));
        Color darkInk = RawInk(gold, Bound(theme, light: false, "max"), Bound(theme, light: false, "min"));

        // Darkened on a light page, left alone on a dark one, where it already reads; gold either way.
        Assert.InRange(lightInk.GetHue(), gold.GetHue() - 3, gold.GetHue() + 3);
        Assert.Equal(gold, darkInk);

        // Lifted on a dark page as far as its own blue goes before any white: still a blue, not a grey.
        Color indigo = Color.FromArgb(0x1A, 0x23, 0x7E);
        Color liftedInk = RawInk(indigo, Bound(theme, light: false, "max"), Bound(theme, light: false, "min"));

        Assert.InRange(liftedInk.GetHue(), indigo.GetHue() - 6, indigo.GetHue() + 6);
        Assert.True(liftedInk.GetSaturation() >= 0.5, $"The lifted indigo {ColorTranslator.ToHtml(liftedInk)} has gone grey.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APlainBadgesMutedInkReadsOverThePageAndACard(bool light)
    {
        UIColorPalette palette = light ? UIThemeDefaults.LightPalette : UIThemeDefaults.DarkPalette;
        Color text = palette.OnSurface.ToColor();
        Color surface = palette.Surface.ToColor();
        var share = light ? LightMutedShare : MutedShare;

        foreach ((var ground, Color color) in new[] { ("page", palette.Background.ToColor()), ("card", surface) })
        {
            var ratio = ThemeCssTestMath.Contrast(ThemeCssTestMath.Mix(text, color, share), color);

            Assert.True(ratio >= Readable, $"A plain badge's muted ink over the {ground} reads {ratio:0.00}:1.");
        }
    }

    private static void AssertReads(UIColorPalette palette, string role, ColorVariant fill, Color ink)
    {
        Color surface = palette.Surface.ToColor();

        foreach ((var ground, Color color) in new[] { ("page", palette.Background.ToColor()), ("card", surface) })
        {
            Color tinted = ThemeCssTestMath.Mix(fill.ToColor(), color, TintShare);
            var ratio = ThemeCssTestMath.Contrast(ink, tinted);

            Assert.True(ratio >= Readable, $"{role} ink on its tinted badge over the {ground} reads {ratio:0.00}:1.");

            var outlined = ThemeCssTestMath.Contrast(ink, color);

            Assert.True(outlined >= Readable, $"{role} ink on its outlined badge over the {ground} reads {outlined:0.00}:1.");
        }
    }

    private static void AssertRawInkReads(UITheme theme, bool light, string hex)
    {
        UIColorPalette palette = light ? theme.Light : theme.Dark;
        Color raw = ColorTranslator.FromHtml(hex);
        Color ink = RawInk(raw, Bound(theme, light, "max"), Bound(theme, light, "min"));
        Color surface = palette.Surface.ToColor();

        foreach ((var ground, Color color) in new[] { ("page", palette.Background.ToColor()), ("card", surface) })
        {
            var tinted = ThemeCssTestMath.Contrast(ink, ThemeCssTestMath.Mix(raw, color, TintShare));
            var outlined = ThemeCssTestMath.Contrast(ink, color);

            Assert.True(tinted >= Readable, $"{hex} tinted over the {(light ? "light" : "dark")} {ground} reads {tinted:0.00}:1 in {ColorTranslator.ToHtml(ink)}.");
            Assert.True(outlined >= Readable, $"{hex} outlined on the {(light ? "light" : "dark")} {ground} reads {outlined:0.00}:1 in {ColorTranslator.ToHtml(ink)}.");
        }
    }

    // The bound the theme writes for a palette (WebThemeCssBuilder), read back from the stylesheet the page is given.
    private static double Bound(UITheme theme, bool light, string end)
    {
        Match match = Regex.Match(WebThemeCssBuilder.Build(theme), $@"\[data-ui-theme=""{(light ? "light" : "dark")}""\] \{{[^}}]*--ui-ink-luminance-{end}: ([0-9.]+);");

        Assert.True(match.Success, $"No --ui-ink-luminance-{end} for the {(light ? "light" : "dark")} palette.");

        return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // mixins/color.less's .ui-raw-ink(): in linear light, scaled down to the max, or up to the min until a channel is full and toward
    // white for the rest; then drawn in whole levels, as the browser draws it.
    private static Color RawInk(Color color, double max, double min)
    {
        var r = ThemeCssTestMath.Linear(color.R);
        var g = ThemeCssTestMath.Linear(color.G);
        var b = ThemeCssTestMath.Linear(color.B);
        var y = (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
        var f = Math.Min(1 / Math.Max(Math.Max(r, Math.Max(g, b)), 0.0001), Math.Max(Math.Min(1, max / Math.Max(y, 0.0001)), min / Math.Max(y, 0.0001)));
        var t = Math.Clamp((min - (y * f)) / Math.Max(1 - (y * f), 0.0001), 0, 1);

        return Color.FromArgb(Encode((r * f) + ((1 - (r * f)) * t)), Encode((g * f) + ((1 - (g * f)) * t)), Encode((b * f) + ((1 - (b * f)) * t)));
    }

    private static int Encode(double linear)
    {
        var value = linear <= 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;

        return (int)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }
}
