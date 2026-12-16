using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A cache folder that cannot be written — a read-only application folder — costs the cache, never the host's start or a page.
/// </summary>
public sealed class WebViewRenderCacheFailureTests : IDisposable
{
    private const string Key = "/view:en:fingerprint";

    // A file where the cache folder's parent should be: nothing can be created beneath it, on any platform.
    private readonly string _blocker = Path.GetTempFileName();

    private string UnwritableDirectory => Path.Combine(_blocker, "cache");

    public void Dispose()
        => File.Delete(_blocker);

    [Fact]
    public async Task UnwritableFolderCostsTheCacheAndIsReportedOncePerCause()
    {
        RecordingLogger<FileSystemWebViewRenderCache> logger = new();
        FileSystemWebViewRenderCache cache = new(Options.Create(new WebViewRenderCacheOptions { DirectoryPath = UnwritableDirectory }), logger);

        await cache.ClearAsync(CancellationToken.None);
        await cache.SetRenderAsync(Key, Render(), CancellationToken.None);
        await cache.SetRenderAsync("/other:en:fingerprint", Render(), CancellationToken.None);

        // What could not reach the disk is still held by the process.
        Assert.NotNull(await cache.GetRenderAsync(Key, CancellationToken.None));
        Assert.Equal(["clear", "write"], logger.Entries.SelectMany(static entry => entry.Values).Where(static value => value.Key == "Operation").Select(static value => value.Value as string));
    }

    [Fact]
    public async Task HostStartsAndServesAPageOverAnUnwritableFolder()
    {
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = UnwritableDirectory));

        await using (app.ConfigureAwait(false))
        {
            await WebTestHostStart.StartAsync(app, "cache-failure-session");

            using HttpClient client = app.GetTestClient();
            using HttpResponseMessage response = await client.GetAsync(new Uri("/page", UriKind.Relative), CancellationToken.None);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(PageView.Marker, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DefaultFolderIsTheApplicationsOwnUnderTheTempFolder()
    {
        var path = FileSystemWebViewRenderCache.DefaultDirectoryPath();

        Assert.StartsWith(Path.Combine(Path.GetTempPath(), "NE.Standard.UI") + Path.DirectorySeparatorChar, path, StringComparison.Ordinal);
        Assert.Equal(path, FileSystemWebViewRenderCache.DefaultDirectoryPath());
    }

    private static WebCachedViewRender Render()
        => new()
        {
            Html = "<p>cached</p>"u8.ToArray(),
            MetadataJson = "{}"u8.ToArray(),
            InitBindingIds = []
        };

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<PageView>("/page");
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => services.AddStandardRenderers();
    }

    private sealed class PageView : UIViewBase, IUIViewDefinition
    {
        public const string Marker = "cache-failure-page-marker";

        public static string ViewKey => "test.cache-failure.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle(Marker));
    }
}
