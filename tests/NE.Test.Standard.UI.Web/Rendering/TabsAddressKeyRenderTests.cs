using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies SSR rendering of <c>SetAddressKey</c> on <see cref="TabsComponent"/> and <see cref="TabsViewComponent"/>,
/// and confirms that controllerless view caching strips request query parameters before writing to <see cref="IWebViewRenderCache"/>.
/// </summary>
public sealed class TabsAddressKeyRenderTests
{
    private const string ControllerRoute = "/tabs-ssr";
    private const string StaticRoute = "/tabs-static-cache";

    [Fact]
    public async Task ControllerBackedRenderPreSelectsQueryTabOnFirstPaintAndEmitsDefaultAttribute()
    {
        using ServiceProvider provider = RenderedView.CreateProvider<AddressTabsWebStartup, AddressTabsUIStartup>();
        IUIHost host = provider.GetRequiredService<IUIHost>();
        IWebViewRenderer renderer = provider.GetRequiredService<IWebViewRenderer>();

        UIViewResolution resolution = await host.ResolveViewAsync(
            UINavigationAddress.Parse($"{ControllerRoute}?section=logs&box=sent"),
            new UserSessionInitData { ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab-1" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        var html = RenderedView.Write(renderer.Render(resolution, new NamedRenderValues()));

        var tabs = RenderedView.From(html, "ui-tabs");
        var tabsRootTag = RenderedView.FirstTag(tabs);
        Assert.Contains("data-ui-address-key=\"section\"", tabsRootTag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tabs-default=\"metrics\"", tabsRootTag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tabs-selected=\"logs\"", tabsRootTag, StringComparison.Ordinal);

        var metricsCaption = RenderedView.TagWith(tabs, "data-ui-tab-key=\"metrics\"");
        var logsCaption = RenderedView.TagWith(tabs, "data-ui-tab-key=\"logs\"");
        Assert.Contains("aria-selected=\"false\"", metricsCaption, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-tab-caption--selected", metricsCaption, StringComparison.Ordinal);
        Assert.Contains("aria-selected=\"true\"", logsCaption, StringComparison.Ordinal);
        Assert.Contains("ui-tab-caption--selected", logsCaption, StringComparison.Ordinal);

        var metricsPage = RenderedView.TagWith(tabs, "data-ui-tab-page=\"metrics\"");
        var logsPage = RenderedView.TagWith(tabs, "data-ui-tab-page=\"logs\"");
        Assert.Contains("hidden", metricsPage, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden", logsPage, StringComparison.Ordinal);

        var metricsActions = RenderedView.TagWith(tabs, "data-ui-tab-actions=\"metrics\"");
        var logsActions = RenderedView.TagWith(tabs, "data-ui-tab-actions=\"logs\"");
        Assert.Contains("hidden", metricsActions, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden", logsActions, StringComparison.Ordinal);

        var tabsView = RenderedView.From(html, "ui-tabs-view");
        var tabsViewRootTag = RenderedView.FirstTag(tabsView);
        Assert.Contains("data-ui-address-key=\"box\"", tabsViewRootTag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tabs-selected=\"sent\"", tabsViewRootTag, StringComparison.Ordinal);

        var inboxItemSection = tabsView[tabsView.IndexOf("data-ui-key=\"inbox\"", StringComparison.Ordinal)..];
        var sentItemSection = tabsView[tabsView.IndexOf("data-ui-key=\"sent\"", StringComparison.Ordinal)..];
        Assert.DoesNotContain("ui-tab-item--selected", RenderedView.TagWith(inboxItemSection, "class=\"ui-tab-item"), StringComparison.Ordinal);
        Assert.Contains("ui-tab-item--selected", RenderedView.TagWith(sentItemSection, "class=\"ui-tab-item"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ControllerlessRouteDoesNotBakeRequestQueryTabIntoSharedRenderCache()
    {
        var cacheDir = Path.Combine(Path.GetTempPath(), $"ne.test.tabs-cache.{Guid.NewGuid():N}");

        try
        {
            await using WebApplication app = WebTestHostStart.Build<AddressTabsWebStartup, AddressTabsUIStartup>(
                services: services => _ = services.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = cacheDir)
            );
            await WebTestHostStart.StartAsync(app, "secret-tabs-cache");

            using HttpClient client = app.GetTestClient();

            // First request warms the shared controllerless render cache WITH `?section=logs&box=sent` in the request URL.
            var firstHtml = await client.GetStringAsync(new Uri($"http://localhost{StaticRoute}?section=logs&box=sent"), TestContext.Current.CancellationToken);
            var secondHtml = await client.GetStringAsync(new Uri($"http://localhost{StaticRoute}"), TestContext.Current.CancellationToken);

            foreach (var html in new[] { firstHtml, secondHtml })
            {
                var tabsRootTag = RenderedView.FirstTag(RenderedView.From(html, "ui-tabs"));
                Assert.Contains("data-ui-address-key=\"section\"", tabsRootTag, StringComparison.Ordinal);
                Assert.Contains("data-ui-tabs-selected=\"metrics\"", tabsRootTag, StringComparison.Ordinal);
                Assert.DoesNotContain("data-ui-tabs-selected=\"logs\"", tabsRootTag, StringComparison.Ordinal);

                var tabsViewRootTag = RenderedView.FirstTag(RenderedView.From(html, "ui-tabs-view"));
                Assert.Contains("data-ui-address-key=\"box\"", tabsViewRootTag, StringComparison.Ordinal);
                Assert.DoesNotContain("data-ui-tabs-selected=\"sent\"", tabsViewRootTag, StringComparison.Ordinal);
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
                Directory.Delete(cacheDir, recursive: true);
        }
    }

    internal sealed class AddressTabsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.web.tabs-address-key";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TabsComponent()
                    .SetAddressKey("section")
                    .SetSelectedKey("metrics")
                    .AddTab("overview", "Overview", new TextComponent().SetTitle("Overview Page"))
                    .AddTab("metrics", "Metrics", new TextComponent().SetTitle("Metrics Page"))
                    .AddTabAction("metrics", new ButtonComponent().SetTitle("Export Metrics"))
                    .AddTab("logs", "Logs", new TextComponent().SetTitle("Logs Page"))
                    .AddTabAction("logs", new ButtonComponent().SetTitle("Clear Logs"))
                )
                .AddChild(new TabsViewComponent()
                    .SetAddressKey("box")
                    .SetItems([
                        new TabItem { Id = "inbox", Title = "Inbox" },
                        new TabItem { Id = "sent", Title = "Sent" }
                    ])
                );
    }

    internal sealed class AddressTabsController : UIControllerBase;

    internal sealed class AddressTabsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<AddressTabsView, AddressTabsController>(ControllerRoute);
            _ = application.Route<AddressTabsView>(StaticRoute);
        }
    }

    internal sealed class AddressTabsWebStartup : WebStartupBase<AddressTabsUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }
}
