using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The framework's service worker is served and named to the page only where the application turned system notifications on, and
/// the manifest only where it set one.
/// </summary>
public sealed class WebSystemNotificationTests
{
    private const string SessionSecret = "system-notification-session";

    [Fact]
    public async Task TheWorkerIsServedOnlyWhereNotificationsAreOn()
    {
        WebApplication off = await StartAsync(static _ => { });

        await using (off.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(off, "/_ne/sw.js");

            // The shell's catch-all answers the address, as any other the application has not: no script.
            Assert.NotEqual("application/javascript", response.Content.Headers.ContentType?.MediaType);
        }

        WebApplication on = await StartAsync(static services => services.AddSystemNotifications().AddSystemNotifications());

        await using (on.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(on, "/_ne/sw.js");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/javascript", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData(WebServiceWorkerMode.Off, false, false)]
    [InlineData(WebServiceWorkerMode.Framework, true, false)]
    [InlineData(WebServiceWorkerMode.Imported, true, true)]
    public void TheShellNamesTheWorkerAsTheApplicationAsked(WebServiceWorkerMode mode, bool named, bool imported)
    {
        var html = Render(mode, manifest: false);
        var document = html[..html.IndexOf("<head>", StringComparison.Ordinal)];

        Assert.Equal(named, document.Contains("data-ui-service-worker=\"/_ne/sw.js", StringComparison.Ordinal));
        Assert.Equal(imported, document.Contains("data-ui-service-worker-imported", StringComparison.Ordinal));
    }

    [Fact]
    public void TheShellLinksTheManifestOnlyWhereOneIsSet()
    {
        Assert.Contains("<link rel=\"manifest\" href=\"/_ne/manifest.webmanifest\" crossorigin=\"use-credentials\">", Render(WebServiceWorkerMode.Off, manifest: true), StringComparison.Ordinal);
        Assert.DoesNotContain("rel=\"manifest\"", Render(WebServiceWorkerMode.Off, manifest: false), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheManifestIsServedInTheFormatsOwnMembers()
    {
        WebApplication app = await StartAsync(static services => services.Configure<WebEndpointOptions>(static options =>
        {
            options.Manifest = new WebManifestOptions { Name = "Orvane Console", ShortName = "Orvane", ThemeColor = "#3b5bdb" };
            options.Manifest.Icons.Add(new WebManifestIcon { Source = "/icons/192.png", Sizes = "192x192", Type = "image/png" });
        }));

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, "/_ne/manifest.webmanifest");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);

            using JsonDocument manifest = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            JsonElement root = manifest.RootElement;

            Assert.Equal("Orvane Console", root.GetProperty("name").GetString());
            Assert.Equal("Orvane", root.GetProperty("short_name").GetString());
            Assert.Equal("/", root.GetProperty("start_url").GetString());
            Assert.Equal("standalone", root.GetProperty("display").GetString());
            Assert.Equal("192x192", root.GetProperty("icons")[0].GetProperty("sizes").GetString());
            Assert.False(root.TryGetProperty("description", out _));
        }
    }

    private static string Render(WebServiceWorkerMode mode, bool manifest)
        => WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            Assets = [StandardWebAssetDescriptors.Css],
            ServiceWorker = mode,
            HasManifest = manifest
        });

    private static async Task<WebApplication> StartAsync(Action<IServiceCollection> configure)
    {
        WebApplication app = WebTestHostStart.Build<WebTestEmptyWebStartup, WebTestEmptyUIStartup>(services: configure);

        await WebTestHostStart.StartAsync(app, SessionSecret).ConfigureAwait(false);

        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path)
    {
        using HttpClient client = app.GetTestClient();

        return await client.GetAsync(new Uri(path, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }
}
