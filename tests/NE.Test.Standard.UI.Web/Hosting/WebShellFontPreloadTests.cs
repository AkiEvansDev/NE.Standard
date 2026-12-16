using System;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The shell preloads the faces a page draws with: the glyph face always, Geist only under a theme that names it — a theme naming
/// another face never draws with Geist, and a preload would fetch it for nothing.
/// </summary>
public sealed class WebShellFontPreloadTests
{
    [Fact]
    public void TheDefaultThemePreloadsGeistBesideTheGlyphs()
    {
        var head = Head(UIThemeDefaults.Default);

        Assert.Contains("/_ne/fonts/ne-glyphs.woff2", head, StringComparison.Ordinal);
        Assert.Contains("/_ne/fonts/geist.woff2", head, StringComparison.Ordinal);
    }

    [Fact]
    public void AThemeNamingAnotherFacePreloadsNoGeist()
    {
        UITheme theme = UIThemeDefaults.Default;
        var head = Head(theme with { Typography = theme.Typography with { FontFamily = "Georgia" } });

        Assert.Contains("/_ne/fonts/ne-glyphs.woff2", head, StringComparison.Ordinal);
        Assert.DoesNotContain("geist.woff2", head, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Geist Mono, monospace")]
    [InlineData("Geistlich, sans-serif")]
    public void AFaceWhoseNameStartsLikeGeistPreloadsNoGeist(string family)
    {
        UITheme theme = UIThemeDefaults.Default;

        Assert.DoesNotContain("geist.woff2", Head(theme with { Typography = theme.Typography with { FontFamily = family } }), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Geist, sans-serif")]
    [InlineData("system-ui, geist")]
    public void AThemeNamingGeistAmongOthersPreloadsIt(string family)
    {
        UITheme theme = UIThemeDefaults.Default;

        Assert.Contains("/_ne/fonts/geist.woff2", Head(theme with { Typography = theme.Typography with { FontFamily = family } }), StringComparison.Ordinal);
    }

    /// <summary>A package's face (an icon pack's) is preloaded at the versioned address its <c>@font-face</c> names.</summary>
    [Fact]
    public void APackagesFontIsPreloadedAtItsVersionedAddress()
    {
        WebAssetDescriptor font = new()
        {
            Key = "pack.woff2",
            Kind = UIWebAssetKind.Font,
            SourceKind = UIWebAssetSourceKind.Content,
            Source = "pack",
            Content = "pack",
            PublicPath = "/_ne/fonts/pack.woff2",
            Order = 100
        };

        var head = Head(UIThemeDefaults.Default, font);

        Assert.Contains($"<link rel=\"preload\" href=\"{font.ResolveVersionedPublicPath()}\" as=\"font\" type=\"font/woff2\" crossorigin>", head, StringComparison.Ordinal);
    }

    private static string Head(UITheme theme, params WebAssetDescriptor[] more)
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = theme,
            Assets = [StandardWebAssetDescriptors.Font, StandardWebAssetDescriptors.GlyphFont, StandardWebAssetDescriptors.Css, .. more]
        });

        return html[..html.IndexOf("</head>", StringComparison.Ordinal)];
    }
}
