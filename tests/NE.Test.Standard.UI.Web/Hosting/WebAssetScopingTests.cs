using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// Add-on assets scoped by component type are linked only on views whose compiled graph uses one of those components,
/// and rendered metadata reports the view's component types so client engines can gate startup the same way.
/// </summary>
public sealed class WebAssetScopingTests : IAsyncDisposable
{
    private const string SessionId = "asset-scoping-session";
    private const string ScopedCssPath = "/_ne/css/test-scoped-addon.css";
    private const string ScopedJsPath = "/_ne/js/test-scoped-addon.js";
    private const string ScopedSliderCssPath = "/_ne/css/test-slider-addon.css";
    private const string ScopedSliderJsPath = "/_ne/js/test-slider-addon.js";

    private readonly TempDirectory _folder = new("ne.test.asset-scoping");
    private readonly WebApplication _app;

    public WebAssetScopingTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
    }

    [Fact]
    public async Task PlainViewOmitsScopedAddonAssetsWhileKeepingEndpointReachable()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage page = await GetAsync("/plain");
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("/_ne/css/ui.css", html, StringComparison.Ordinal);
        Assert.Contains("/_ne/js/ui.js", html, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedCssPath, html, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedJsPath, html, StringComparison.Ordinal);

        using HttpClient client = _app.GetTestClient();
        using HttpResponseMessage asset = await client.GetAsync(new Uri(ScopedJsPath, UriKind.Relative), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
    }

    [Fact]
    public async Task ViewUsingRequiredComponentTypeLinksScopedAddonAssets()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage page = await GetAsync("/with-search");
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains(ScopedCssPath, html, StringComparison.Ordinal);
        Assert.Contains(ScopedJsPath, html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-deferred-assets", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ViewUsingRequiredComponentTypeOnlyInDialogDefersAddonAssetsUntilSurfaceOpen()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage page = await GetAsync("/dialog-search");
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.DoesNotContain($"<link rel=\"stylesheet\" href=\"{ScopedCssPath}?v=1\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain($"<script type=\"module\" src=\"{ScopedJsPath}?v=1\"></script>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-deferred-assets", html, StringComparison.Ordinal);
        Assert.Contains($"{ScopedCssPath}?v=1", html, StringComparison.Ordinal);
        Assert.Contains($"{ScopedJsPath}?v=1", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MetadataReportsComponentTypesIncludingDialogBodies()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<ViewWithDialogSlider>();
        var json = WebShellRenderer.SerializeMetadata(metadata);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement types = doc.RootElement.GetProperty("ct");

        Assert.Equal(JsonValueKind.Array, types.ValueKind);

        var hasText = false;
        var hasSlider = false;

        foreach (JsonElement entry in types.EnumerateArray())
        {
            var value = entry.GetString();

            if (value == TextComponent.ComponentTypeKey)
                hasText = true;
            else if (value == SliderComponent.ComponentTypeKey)
                hasSlider = true;
        }

        Assert.True(hasText);
        Assert.True(hasSlider);
    }

    [Fact]
    public async Task PerTemplateDeferredAssetsIsolateEachSurfaceAndStatelessQueryTabLoadsEagerly()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        // Requesting `?tab=search` first warms the shared stateless render cache while eagerly linking the query-selected tab's bundle.
        using HttpResponseMessage queryTabPage = await GetAsync("/multi-deferred?tab=search");
        var queryHtml = await queryTabPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, queryTabPage.StatusCode);
        Assert.Contains($"<link rel=\"stylesheet\" href=\"{ScopedCssPath}?v=1\">", queryHtml, StringComparison.Ordinal);
        Assert.Contains($"<script type=\"module\" src=\"{ScopedJsPath}?v=1\"></script>", queryHtml, StringComparison.Ordinal);
        Assert.DoesNotContain($"<link rel=\"stylesheet\" href=\"{ScopedSliderCssPath}?v=1\">", queryHtml, StringComparison.Ordinal);
        Assert.DoesNotContain($"<script type=\"module\" src=\"{ScopedSliderJsPath}?v=1\"></script>", queryHtml, StringComparison.Ordinal);

        // Requesting the default tab hits the shared render cache and defers both the inactive `search` tab and the `slider` dialog independently.
        using HttpResponseMessage defaultPage = await GetAsync("/multi-deferred");
        var defaultHtml = await defaultPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, defaultPage.StatusCode);
        Assert.DoesNotContain($"<link rel=\"stylesheet\" href=\"{ScopedCssPath}?v=1\">", defaultHtml, StringComparison.Ordinal);
        Assert.DoesNotContain($"<script type=\"module\" src=\"{ScopedJsPath}?v=1\"></script>", defaultHtml, StringComparison.Ordinal);
        Assert.DoesNotContain($"<link rel=\"stylesheet\" href=\"{ScopedSliderCssPath}?v=1\">", defaultHtml, StringComparison.Ordinal);
        Assert.DoesNotContain($"<script type=\"module\" src=\"{ScopedSliderJsPath}?v=1\"></script>", defaultHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("<script type=\"application/json\" data-ui-deferred-assets", defaultHtml, StringComparison.Ordinal);

        var tabTemplateTag = RenderedView.TagWith(defaultHtml, "data-ui-tab-template");
        Assert.Contains("data-ui-deferred-assets=", tabTemplateTag, StringComparison.Ordinal);
        Assert.Contains($"{ScopedCssPath}?v=1", tabTemplateTag, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedSliderCssPath, tabTemplateTag, StringComparison.Ordinal);

        var dialogTemplateTag = RenderedView.TagWith(defaultHtml, "data-ui-dialog-template");
        Assert.Contains("data-ui-deferred-assets=", dialogTemplateTag, StringComparison.Ordinal);
        Assert.Contains($"{ScopedSliderCssPath}?v=1", dialogTemplateTag, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedCssPath, dialogTemplateTag, StringComparison.Ordinal);

        var flyoutTemplateTag = RenderedView.TagWith(defaultHtml, "data-ui-flyout-template");
        Assert.DoesNotContain("data-ui-deferred-assets", flyoutTemplateTag, StringComparison.Ordinal);

        // Nested deferred surfaces (`Dialog` -> `Tabs` -> `Flyout`) stamp only each surface's immediate live subtree.
        using HttpResponseMessage nestedPage = await GetAsync("/nested-deferred");
        var nestedHtml = await nestedPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, nestedPage.StatusCode);
        Assert.DoesNotContain(ScopedCssPath, RenderedView.TagWith(nestedHtml, "data-ui-dialog-template"), StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedSliderCssPath, RenderedView.TagWith(nestedHtml, "data-ui-dialog-template"), StringComparison.Ordinal);

        var nestedTabTag = RenderedView.TagWith(nestedHtml, "data-ui-tab-template");
        Assert.Contains($"{ScopedCssPath}?v=1", nestedTabTag, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedSliderCssPath, nestedTabTag, StringComparison.Ordinal);

        var nestedFlyoutTag = RenderedView.TagWith(nestedHtml, "data-ui-flyout-template");
        Assert.Contains($"{ScopedSliderCssPath}?v=1", nestedFlyoutTag, StringComparison.Ordinal);
        Assert.DoesNotContain(ScopedCssPath, nestedFlyoutTag, StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> GetAsync(string route)
    {
        using HttpClient client = _app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");

        return await client.GetAsync(new Uri(route, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        _folder.Dispose();
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<PlainView>("/plain");
            _ = application.Route<SearchView>("/with-search");
            _ = application.Route<DialogSearchView>("/dialog-search");
            _ = application.Route<MultiDeferredView>("/multi-deferred");
            _ = application.Route<NestedDeferredView>("/nested-deferred");
        }
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddStandardRenderers();

            _ = services.AddSingleton(new WebAssetDescriptor
            {
                Key = "test-scoped-addon.css",
                Kind = UIWebAssetKind.Css,
                SourceKind = UIWebAssetSourceKind.Content,
                Source = ScopedCssPath,
                Content = ".test-scoped {}",
                PublicPath = ScopedCssPath,
                Order = 100,
                Version = "1",
                RequiredComponentTypes = [SearchComponent.ComponentTypeKey]
            });

            _ = services.AddSingleton(new WebAssetDescriptor
            {
                Key = "test-scoped-addon.js",
                Kind = UIWebAssetKind.JavaScript,
                SourceKind = UIWebAssetSourceKind.Content,
                Source = ScopedJsPath,
                Content = "/* scoped */",
                PublicPath = ScopedJsPath,
                Order = 100,
                Version = "1",
                RequiredComponentTypes = [SearchComponent.ComponentTypeKey]
            });

            _ = services.AddSingleton(new WebAssetDescriptor
            {
                Key = "test-slider-addon.css",
                Kind = UIWebAssetKind.Css,
                SourceKind = UIWebAssetSourceKind.Content,
                Source = ScopedSliderCssPath,
                Content = ".test-slider {}",
                PublicPath = ScopedSliderCssPath,
                Order = 101,
                Version = "1",
                RequiredComponentTypes = [SliderComponent.ComponentTypeKey]
            });

            _ = services.AddSingleton(new WebAssetDescriptor
            {
                Key = "test-slider-addon.js",
                Kind = UIWebAssetKind.JavaScript,
                SourceKind = UIWebAssetSourceKind.Content,
                Source = ScopedSliderJsPath,
                Content = "/* slider */",
                PublicPath = ScopedSliderJsPath,
                Order = 101,
                Version = "1",
                RequiredComponentTypes = [SliderComponent.ComponentTypeKey]
            });
        }
    }

    private sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.plain";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Plain"));
    }

    private sealed class SearchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.search";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new SearchComponent());
    }

    private sealed class DialogSearchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.dialog-search";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Main"));

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "finder", Content = new ContainerComponent().AddChild(new SearchComponent()) }];
    }

    private sealed class ViewWithDialogSlider : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.dialog-slider";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Main"));

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "settings", Content = new ContainerComponent().AddChild(new SliderComponent()) }];
    }

    private sealed class MultiDeferredView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.multi-deferred";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TabsComponent()
                    .SetAddressKey("tab")
                    .AddTab("overview", "Overview", new TextComponent().SetTitle("Overview"))
                    .AddTab("search", "Search", new SearchComponent())
                )
                .AddChild(new FlyoutComponent()
                    .SetAnchor(new TextComponent().SetTitle("Open"))
                    .SetContent(new TextComponent().SetTitle("Plain Flyout"))
                );

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "slider-dialog", Content = new ContainerComponent().AddChild(new SliderComponent()) }];
    }

    private sealed class NestedDeferredView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.asset-scoping.nested-deferred";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Main"));

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            =>
            [
                new UIDialog
                {
                    Key = "nested-dialog",
                    Content = new TabsComponent()
                        .AddTab(
                            "first",
                            "First",
                            new FlyoutComponent()
                                .SetAnchor(new TextComponent().SetTitle("Open nested"))
                                .SetContent(new SliderComponent())
                        )
                        .AddTab("second", "Second", new SearchComponent())
                }
            ];
    }
}
