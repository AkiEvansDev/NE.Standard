using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// What the stylesheet reads about the page off the document and its root, written at render rather than found by a <c>:has()</c>:
/// a shell scrolling its own regions on the document too, a left side that is the bottom bar, a content root that fills the height.
/// </summary>
public sealed partial class WebShellMarksTests
{
    [Fact]
    public void AShellScrollingItsRegionsMarksTheDocumentAndTheRoot()
    {
        var html = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css], ScrollContentOnly = true });

        Assert.Contains("data-ui-scroll-content", OpeningTag(html, "<html"), StringComparison.Ordinal);
        Assert.Contains("data-ui-scroll-content", OpeningTag(html, "<form"), StringComparison.Ordinal);
    }

    [Fact]
    public void ThePageRunsUnderAPhonesSystemBarsWhichTheShellKeepsClearOf()
    {
        var html = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css] });

        Assert.Contains("content=\"width=device-width, initial-scale=1, viewport-fit=cover, interactive-widget=resizes-content\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void MarkedFontPreloadsOnlyWhenRenderedMarkupOrGlyphMapDrawsIt()
    {
        WebAssetDescriptor font = new()
        {
            Key = "ui-icons-material.woff2",
            Kind = UIWebAssetKind.Font,
            SourceKind = UIWebAssetSourceKind.Content,
            Source = "ui-icons-material.woff2",
            Content = string.Empty,
            PublicPath = "/_ne/fonts/ui-icons-material.woff2",
            Version = "1",
            PreloadMarker = "ui-icon-glyph--ms-"
        };

        HtmlContentBuilder plainContent = new();
        _ = plainContent.Element("span", static span => _ = span.Class("ui-text"));

        var plain = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [font],
            Content = plainContent
        });

        Assert.DoesNotContain("/_ne/fonts/ui-icons-material.woff2", plain, StringComparison.Ordinal);

        HtmlContentBuilder iconContent = new();
        _ = iconContent.Element("span", static span => _ = span.Class("ui-icon ui-icon-glyph--ms-settings"));

        var withIcon = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [font],
            Content = iconContent
        });

        Assert.Contains("rel=\"preload\" href=\"/_ne/fonts/ui-icons-material.woff2?v=1\"", withIcon, StringComparison.Ordinal);
    }

    [Fact]
    public void StreamingMarkerFlagsCoverOtherIconPacksCustomClassesNestedFragmentsAndRawHtml()
    {
        WebAssetDescriptor materialFont = new()
        {
            Key = "ui-icons-material.woff2",
            Kind = UIWebAssetKind.Font,
            SourceKind = UIWebAssetSourceKind.Content,
            Source = "ui-icons-material.woff2",
            Content = string.Empty,
            PublicPath = "/_ne/fonts/ui-icons-material.woff2",
            Version = "1",
            PreloadMarker = "ui-icon-glyph--ms-"
        };
        WebAssetDescriptor customFont = new()
        {
            Key = "custom-pack.woff2",
            Kind = UIWebAssetKind.Font,
            SourceKind = UIWebAssetSourceKind.Content,
            Source = "custom-pack.woff2",
            Content = string.Empty,
            PublicPath = "/_ne/fonts/custom-pack.woff2",
            Version = "1",
            PreloadMarker = "custom-pack-"
        };
        WebAssetDescriptor substringGlyphFont = new()
        {
            Key = "fa-pack.woff2",
            Kind = UIWebAssetKind.Font,
            SourceKind = UIWebAssetSourceKind.Content,
            Source = "fa-pack.woff2",
            Content = string.Empty,
            PublicPath = "/_ne/fonts/fa-pack.woff2",
            Version = "1",
            PreloadMarker = "--fa-"
        };

        // Multi-token class with a ui-* prefix first and a custom non-ui-* marker second.
        HtmlContentBuilder multiClass = new();
        _ = multiClass.Element("span", static span => _ = span.Class("ui-icon custom-pack-star"));

        var renderedMulti = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [materialFont, customFont, substringGlyphFont],
            Content = multiClass
        });

        Assert.DoesNotContain("ui-icons-material.woff2", renderedMulti, StringComparison.Ordinal);
        Assert.DoesNotContain("fa-pack.woff2", renderedMulti, StringComparison.Ordinal);
        Assert.Contains("rel=\"preload\" href=\"/_ne/fonts/custom-pack.woff2?v=1\"", renderedMulti, StringComparison.Ordinal);

        // Non-ui-* substring marker matched inside a ui-icon-glyph--* class.
        HtmlContentBuilder substringGlyph = new();
        _ = substringGlyph.Element("span", static span => _ = span.Class("ui-icon ui-icon-glyph--fa-star"));

        var renderedSubstringGlyph = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [materialFont, customFont, substringGlyphFont],
            Content = substringGlyph
        });

        Assert.DoesNotContain("ui-icons-material.woff2", renderedSubstringGlyph, StringComparison.Ordinal);
        Assert.DoesNotContain("custom-pack.woff2", renderedSubstringGlyph, StringComparison.Ordinal);
        Assert.Contains("rel=\"preload\" href=\"/_ne/fonts/fa-pack.woff2?v=1\"", renderedSubstringGlyph, StringComparison.Ordinal);

        // Nested HtmlContentBuilder and Raw HTML fallback.
        HtmlContentBuilder inner = new();
        _ = inner.Element("div", static div => _ = div.Raw("<i class=\"ui-icon-glyph--ms-bolt\"></i>"));
        HtmlContentBuilder outer = new();
        _ = outer.Content(inner);

        var renderedRaw = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [materialFont, customFont],
            Content = outer
        });

        Assert.Contains("rel=\"preload\" href=\"/_ne/fonts/ui-icons-material.woff2?v=1\"", renderedRaw, StringComparison.Ordinal);
        Assert.DoesNotContain("custom-pack.woff2", renderedRaw, StringComparison.Ordinal);
    }

    [Fact]
    public void TheViewsFactsAreOnTheRoot()
    {
        var root = OpeningTag(WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css], BottomBar = true, ContentFills = true }), "<form");

        Assert.Contains("data-ui-left-bar", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-content-fills", root, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(UISideDrawers.BelowMd, "md")]
    [InlineData(UISideDrawers.BelowXl, "xl")]
    [InlineData(UISideDrawers.BelowXxl, "xxl")]
    [InlineData(UISideDrawers.Always, "always")]
    public void TheRootNamesTheWidthItsSidesAreDrawersBelow(UISideDrawers drawers, string written)
    {
        var root = OpeningTag(WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css], SideDrawers = drawers, RightDrawerModal = false }), "<form");

        Assert.Contains($"data-ui-side-drawers=\"{written}\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-drawer-modeless=\"right-side\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public void SidesNeverDrawersMarkNoWidthNorVeil()
    {
        var html = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css], SideDrawers = UISideDrawers.Never, LeftDrawerModal = false });

        Assert.DoesNotContain("data-ui-side-drawers", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-drawer-modeless", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-shell__drawer-backdrop", html, StringComparison.Ordinal);
    }

    [Fact]
    public void APlainShellMarksNothing()
    {
        var html = WebShellRenderer.Render(new WebShellContext { ThemeMode = null, Theme = UIThemeDefaults.Default, Assets = [StandardWebAssetDescriptors.Css] });

        Assert.DoesNotContain("data-ui-scroll-content", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-left-bar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-content-fills", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AContentRootFillingTheHeightFillsThePage()
        => Assert.True(WebViewRenderer.ContentFills(await RenderedView.CompileAsync<FilledView>(), null));

    /// <summary>Only the base tier: a pane that fills from a breakpoint up is a phone's scrolling page below it.</summary>
    [Fact]
    public async Task AContentRootFillingFromABreakpointOrNotAtAllDoesNot()
    {
        Assert.False(WebViewRenderer.ContentFills(await RenderedView.CompileAsync<FilledFromMdView>(), null));
        Assert.False(WebViewRenderer.ContentFills(await RenderedView.CompileAsync<PlainView>(), null));
    }

    /// <summary>A bound height as the session holds it, which the page paints: none to read is no fill.</summary>
    [Fact]
    public async Task ABoundContentRootFillsByTheSessionsValue()
    {
        CompiledView view = await RenderedView.CompileAsync<BoundView, BoundController>();

        Assert.True(WebViewRenderer.ContentFills(view, Height(UILayoutLength.Fill())));
        Assert.False(WebViewRenderer.ContentFills(view, Height(UILayoutLength.Auto())));
        Assert.False(WebViewRenderer.ContentFills(view, null));
    }

    private static NamedRenderValues Height(UILayoutLength height)
        => new(new Dictionary<string, object?> { [IVisualComponent.HeightProperty.Name] = UIResponsive<UILayoutLength>.FromValue(height) });

    private static string OpeningTag(string html, string start)
    {
        var at = html.IndexOf(start, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {start}.");

        return html[at..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class FilledView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-filled";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .SetHeight(UILayoutLength.Fill())
                .AddChild(new TextComponent().SetTitle("Content"));
    }

    internal sealed class FilledFromMdView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-filled-md";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .SetHeight(UIResponsive<UILayoutLength>.Create(UILayoutLength.Auto(), md: UILayoutLength.Fill()))
                .AddChild(new TextComponent().SetTitle("Content"));
    }

    internal sealed class BoundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-bound";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .Bind(IVisualComponent.HeightProperty, nameof(BoundController.Height))
                .AddChild(new TextComponent().SetTitle("Content"));
    }

    internal sealed partial class BoundController : UIControllerBase
    {
        [RecursiveMember]
        public partial UIResponsive<UILayoutLength>? Height { get; set; }
    }

    internal sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-plain";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }
}
