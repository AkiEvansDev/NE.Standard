using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The theme's stylesheet is addressed by its content: a theme that changes a colour is another address, never a copy a browser kept
/// for good, and a request finds the theme its page was rendered with.
/// </summary>
public sealed class WebThemeStylesheetTests
{
    [Fact]
    public void AnotherColourIsAnotherAddress()
    {
        UITheme theme = UIThemeDefaults.Default;
        UITheme other = theme with { Light = theme.Light.WithPrimary(new ColorVariant(ColorName.Flare)) };

        Assert.NotEqual(WebThemeStylesheet.For(theme).ResolveVersionedPublicPath(), WebThemeStylesheet.For(other).ResolveVersionedPublicPath());
    }

    [Fact]
    public void AnEqualThemeIsTheSameAddress()
    {
        UITheme theme = UIThemeDefaults.Default;
        UITheme copy = theme with { };

        Assert.Equal(WebThemeStylesheet.For(theme).ResolveVersionedPublicPath(), WebThemeStylesheet.For(copy).ResolveVersionedPublicPath());
    }

    [Fact]
    public void ARequestFindsTheThemeItsPageLinked()
    {
        UITheme theme = UIThemeDefaults.Default;
        UITheme other = theme with { Dark = theme.Dark.WithAccent(new ColorVariant(ColorName.QuantumBlue)) };
        WebAssetDescriptor linked = WebThemeStylesheet.For(other);

        Assert.Same(linked, WebThemeStylesheet.Resolve(linked.ResolveVersion(), theme));
        Assert.Same(WebThemeStylesheet.For(theme), WebThemeStylesheet.Resolve("unknown", theme));
    }
}
