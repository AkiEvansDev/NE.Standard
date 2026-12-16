using System;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The shell always names the page's icon: the host's or the application's where set, <c>data:,</c> when suppressed, else the
/// framework's default <c>/_ne/icon.svg</c> mark so a browser asks for no <c>/favicon.ico</c>.
/// </summary>
public sealed class WebShellIconTests
{
    [Fact]
    public void AnApplicationWithNoIconGetsTheDefaultFrameworkMark()
    {
        var expected = $"<link rel=\"icon\" href=\"{StandardWebAssetDescriptors.Icon.ResolveVersionedPublicPath()}\" type=\"image/svg+xml\">";

        Assert.Contains(expected, Head(icon: null), StringComparison.Ordinal);
    }

    [Fact]
    public void AnApplicationSuppressingTheIconGetsAnEmptyOne()
    {
        var head = Head(UIApplication.NoIcon);

        Assert.Contains("<link rel=\"icon\" href=\"data:,\">", head, StringComparison.Ordinal);
        Assert.DoesNotContain("image/svg+xml", head, StringComparison.Ordinal);
    }

    [Fact]
    public void AnApplicationsSvgIconIsNamedWithSvgType()
    {
        var head = Head("/brand/icon.svg");

        Assert.Contains("<link rel=\"icon\" href=\"/brand/icon.svg\" type=\"image/svg+xml\">", head, StringComparison.Ordinal);
        Assert.DoesNotContain("data:,", head, StringComparison.Ordinal);
    }

    [Fact]
    public void AnApplicationsRasterIconIsNamedWithoutSvgType()
    {
        var head = Head("/brand/icon.ico");

        Assert.Contains("<link rel=\"icon\" href=\"/brand/icon.ico\">", head, StringComparison.Ordinal);
        Assert.DoesNotContain("image/svg+xml", head, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplicationBuilderConfiguresCustomAndSuppressedIcons()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();

        UIApplication defaults = new UIApplicationBuilder().Build(services);
        Assert.Null(defaults.Icon);

        UIApplication custom = new UIApplicationBuilder().SetIcon("/custom/mark.svg").Build(services);
        Assert.Equal("/custom/mark.svg", custom.Icon);

        UIApplication suppressed = new UIApplicationBuilder().SetNoIcon().Build(services);
        Assert.Equal(UIApplication.NoIcon, suppressed.Icon);
    }

    private static string Head(string? icon)
    {
        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css],
            Icon = icon
        });

        return html[..html.IndexOf("</head>", StringComparison.Ordinal)];
    }
}
