using NE.Standard.UI.Web.Abstractions.Assets;

namespace NE.Standard.UI.Web.Assets;

internal static class StandardWebAssetDescriptors
{
    public static WebAssetDescriptor Css { get; } = new()
    {
        Key = "ui.css",
        Kind = UIWebAssetKind.Css,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.dist.ui.css",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/css/ui.css",
        Order = 0
    };

    public static WebAssetDescriptor Boot { get; } = new()
    {
        Key = "ui-boot.js",
        Kind = UIWebAssetKind.HeadScript,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.dist.ui-boot.js",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/js/ui-boot.js",
        Order = 0
    };

    public static WebAssetDescriptor JavaScript { get; } = new()
    {
        Key = "ui.js",
        Kind = UIWebAssetKind.JavaScript,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.dist.ui.js",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/js/ui.js",
        Order = 0
    };

    /// <summary>
    /// The framework's service worker, which shows a page's system notification where its browser shows none the page raised itself and
    /// takes its click; served at <c>/_ne/</c>, the scope it takes, and only where <c>AddSystemNotifications</c> turned it on.
    /// </summary>
    public static WebAssetDescriptor Worker { get; } = new()
    {
        Key = "ui-worker.js",
        Kind = UIWebAssetKind.ServiceWorker,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.dist.ui-worker.js",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/sw.js",
        Order = 0
    };

    /// <summary>
    /// Geist, the theme's default face, shipped for machines without it: the variable weight file, upright only, Latin and
    /// Cyrillic, cached for a year. OFL 1.1 license in <c>Client/fonts/LICENSE-geist.txt</c>.
    /// </summary>
    public static WebAssetDescriptor Font { get; } = new()
    {
        Key = "ui-geist.woff2",
        Kind = UIWebAssetKind.Font,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.fonts.GeistVariable.woff2",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/fonts/geist.woff2",
        Order = 0
    };

    /// <summary>
    /// The framework's own static glyph font — chrome marks, standard icons, and the <c>ne-</c> pack (<c>UIGlyphs</c>) — compiled from
    /// Lucide, framework SVGs, and retained Material Symbols Rounded glyphs, so a host needs no icon pack. Licences in
    /// <c>Client/fonts/LICENSE-lucide.txt</c> and <c>Client/fonts/LICENSE-material-symbols.txt</c>.
    /// </summary>
    public static WebAssetDescriptor GlyphFont { get; } = new()
    {
        Key = "ui-glyphs.woff2",
        Kind = UIWebAssetKind.Font,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Client.fonts.NEGlyphs.woff2",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/fonts/ne-glyphs.woff2",
        Order = 0
    };

    /// <summary>
    /// Both faces declared on versioned addresses, before <c>ui.css</c>, so the first paint already names faces that load. A theme
    /// with another <c>FontFamily</c> never asks for Geist; the glyph face is blocked, not swapped, since a fallback glyph draws as a box.
    /// </summary>
    public static WebAssetDescriptor FontCss { get; } = new()
    {
        Key = "ui-fonts.css",
        Kind = UIWebAssetKind.Css,
        SourceKind = UIWebAssetSourceKind.Content,
        Source = "ui-fonts",
        Content = $"@font-face{{font-family:\"Geist\";font-style:normal;font-weight:100 900;font-display:swap;src:url(\"{Font.ResolveVersionedPublicPath()}\") format(\"woff2\");}}"
            + $"@font-face{{font-family:\"NE Glyphs\";font-style:normal;font-weight:400;font-display:block;src:url(\"{GlyphFont.ResolveVersionedPublicPath()}\") format(\"woff2\");}}",
        PublicPath = "/_ne/css/ui-fonts.css",
        Order = -1
    };

    /// <summary>
    /// The framework's default mark, linked by the shell when neither <see cref="Hosting.WebEndpointOptions.Icon"/> nor
    /// <c>UIApplication.Icon</c> names another.
    /// </summary>
    public static WebAssetDescriptor Icon { get; } = new()
    {
        Key = "icon.svg",
        Kind = UIWebAssetKind.Icon,
        SourceKind = UIWebAssetSourceKind.EmbeddedResource,
        Source = "NE.Standard.UI.Web.Assets.icon.svg",
        ResourceAssemblyName = "NE.Standard.UI.Web",
        PublicPath = "/_ne/icon.svg",
        Order = 0
    };
}
