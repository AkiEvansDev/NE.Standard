using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// Verifies external content-addressed compact view metadata baselines (<c>/_ne/views/{hash}.meta.json</c>), head preloads,
/// Brotli/ETag caching, inline delta sizing, and cold-restart warming.
/// </summary>
public sealed partial class WebViewMetadataEndpointTests : IAsyncDisposable
{
    private const string SessionId = "view-metadata-endpoint-session";

    private readonly TempDirectory _folder = new("ne.test.view-metadata");
    private WebApplication? _app;

    [Fact]
    public async Task ControllerAndStatelessPagesPreloadImmutableCompactMetadataAndInlineTinyDelta()
    {
        _app = BuildHost();
        await WebTestHostStart.StartAsync(_app, SessionId).ConfigureAwait(true);

        using HttpClient client = _app.GetTestClient();

        foreach (var route in new[] { "/form", "/static" })
        {
            using HttpRequestMessage pageRequest = new(HttpMethod.Get, new Uri(route, UriKind.Relative));
            pageRequest.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");

            using HttpResponseMessage pageResponse = await client.SendAsync(pageRequest, CancellationToken.None).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, pageResponse.StatusCode);

            var html = await pageResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            Match scriptMatch = ExternalMetadataScriptRegex().Match(html);
            Assert.True(scriptMatch.Success, $"{route}: missing data-ui-metadata-ref script.");

            var href = scriptMatch.Groups["href"].Value;
            var inlineJson = scriptMatch.Groups["json"].Value;

            Assert.Equal("{}", inlineJson);
            Assert.Contains($"<link rel=\"preload\" href=\"{href}\" as=\"fetch\" crossorigin=\"use-credentials\">", html, StringComparison.Ordinal);

            using HttpRequestMessage assetRequest = new(HttpMethod.Get, new Uri(href, UriKind.Relative));
            assetRequest.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

            using HttpResponseMessage assetResponse = await client.SendAsync(assetRequest, CancellationToken.None).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, assetResponse.StatusCode);
            Assert.Contains("immutable", assetResponse.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("br", assetResponse.Content.Headers.ContentEncoding);

            string decompressedJson;
            using (Stream compressedStream = await assetResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken).ConfigureAwait(true))
            using (BrotliStream brotli = new(compressedStream, CompressionMode.Decompress))
            using (StreamReader reader = new(brotli, Encoding.UTF8))
            {
                decompressedJson = await reader.ReadToEndAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            }

            using JsonDocument doc = JsonDocument.Parse(decompressedJson);
            Assert.Equal(WebMetadataCompactSerializer.FormatVersion, doc.RootElement.GetProperty("v").GetInt32());

            var etag = assetResponse.Headers.ETag?.Tag;
            Assert.False(string.IsNullOrEmpty(etag));

            using HttpRequestMessage revalidation = new(HttpMethod.Get, new Uri(href, UriKind.Relative));
            _ = revalidation.Headers.TryAddWithoutValidation("If-None-Match", etag);

            using HttpResponseMessage notModified = await client.SendAsync(revalidation, CancellationToken.None).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        }
    }

    [Fact]
    public async Task FreshServerInstanceServesMetadataHashBeforeAnyPageRenderOnColdStart()
    {
        _app = BuildHost();
        await WebTestHostStart.StartAsync(_app, SessionId).ConfigureAwait(true);

        string href;
        string expectedJson;

        using (HttpClient firstClient = _app.GetTestClient())
        {
            using HttpRequestMessage pageRequest = new(HttpMethod.Get, new Uri("/form", UriKind.Relative));
            pageRequest.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");

            using HttpResponseMessage pageResponse = await firstClient.SendAsync(pageRequest, CancellationToken.None).ConfigureAwait(true);
            var html = await pageResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            href = ExternalMetadataScriptRegex().Match(html).Groups["href"].Value;
            expectedJson = await firstClient.GetStringAsync(new Uri(href, UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(true);
        _app = null;

        WebApplication restarted = BuildHost();
        try
        {
            await WebTestHostStart.StartAsync(restarted, SessionId).ConfigureAwait(true);

            using HttpClient restartedClient = restarted.GetTestClient();
            using HttpResponseMessage coldResponse = await restartedClient.GetAsync(new Uri(href, UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, coldResponse.StatusCode);
            Assert.Equal(expectedJson, await coldResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(restarted).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ConcurrentColdStartRequestsForControllerAndStatelessMetadataAllSucceed()
    {
        _app = BuildHost();
        await WebTestHostStart.StartAsync(_app, SessionId).ConfigureAwait(true);

        string formHref;
        string formJson;
        string staticHref;
        string staticJson;

        using (HttpClient warmClient = _app.GetTestClient())
        {
            using HttpRequestMessage formRequest = new(HttpMethod.Get, new Uri("/form", UriKind.Relative));
            formRequest.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
            using HttpResponseMessage formPage = await warmClient.SendAsync(formRequest, CancellationToken.None).ConfigureAwait(true);
            var formHtml = await formPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            formHref = ExternalMetadataScriptRegex().Match(formHtml).Groups["href"].Value;
            formJson = await warmClient.GetStringAsync(new Uri(formHref, UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);

            using HttpRequestMessage staticRequest = new(HttpMethod.Get, new Uri("/static", UriKind.Relative));
            staticRequest.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
            using HttpResponseMessage staticPage = await warmClient.SendAsync(staticRequest, CancellationToken.None).ConfigureAwait(true);
            var staticHtml = await staticPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            staticHref = ExternalMetadataScriptRegex().Match(staticHtml).Groups["href"].Value;
            staticJson = await warmClient.GetStringAsync(new Uri(staticHref, UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(true);
        _app = null;

        WebApplication restarted = BuildHost();
        try
        {
            await WebTestHostStart.StartAsync(restarted, SessionId).ConfigureAwait(true);

            using HttpClient restartedClient = restarted.GetTestClient();
            Task<HttpResponseMessage>[] tasks = new Task<HttpResponseMessage>[16];

            for (var i = 0; i < tasks.Length; i++)
            {
                var targetHref = (i & 1) == 0 ? formHref : staticHref;
                tasks[i] = restartedClient.GetAsync(new Uri(targetHref, UriKind.Relative), TestContext.Current.CancellationToken);
            }

            HttpResponseMessage[] responses = await Task.WhenAll(tasks).ConfigureAwait(true);

            for (var i = 0; i < responses.Length; i++)
            {
                using HttpResponseMessage response = responses[i];
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Contains("immutable", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

                var expected = (i & 1) == 0 ? formJson : staticJson;
                Assert.Equal(expected, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(restarted).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task SerializeMetadataEmitsInternedCompactFormatV2OnBoundView()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundFieldsView>().ConfigureAwait(true);

        var shellBytes = WebShellRenderer.SerializeMetadataToUtf8(metadata);
        var compactBytes = WebMetadataCompactSerializer.SerializeToUtf8(metadata);

        Assert.Equal(compactBytes, shellBytes);

        using JsonDocument doc = JsonDocument.Parse(shellBytes);
        Assert.Equal(WebMetadataCompactSerializer.FormatVersion, doc.RootElement.GetProperty("v").GetInt32());
        Assert.Equal(3, doc.RootElement.GetProperty("b").GetArrayLength());
    }

    public async ValueTask DisposeAsync()
    {
        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        _folder.Dispose();
    }

    private WebApplication BuildHost()
        => WebTestHostStart.Build<MetadataTestWebStartup, MetadataTestUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );

    [GeneratedRegex("<script type=\"application/json\" data-ui-metadata data-ui-metadata-ref=\"(?<href>[^\"]+)\">(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex ExternalMetadataScriptRegex();

    private sealed class MetadataTestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<FormView, FormController>("/form");
            _ = application.Route<StaticView>("/static");
        }
    }

    private sealed class MetadataTestWebStartup : WebStartupBase<MetadataTestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    internal sealed class FormView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.metadata-endpoint.form";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("name").SetTitle("Name").BindValue(nameof(FormController.Name)))
                .AddChild(new TextInputComponent("email").SetTitle("Email").BindValue(nameof(FormController.Email)))
                .AddChild(new ButtonComponent("save").SetTitle("Save").OnClick(nameof(FormController.Save)));
    }

    internal sealed class StaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.metadata-endpoint.static";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Static content");
    }

    internal sealed class BoundFieldsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.metadata-endpoint.bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("first").SetTitle("First").BindValue("Text"))
                .AddChild(new TextInputComponent("second").SetTitle("Second").BindValue("Text"))
                .AddChild(new TextComponent("echo").BindTitle("Text"));
    }

    private sealed partial class FormController : UIControllerBase
    {
        [RecursiveMember]
        public partial string Name { get; set; } = "Ada";

        [RecursiveMember]
        public partial string Email { get; set; } = "ada@example.com";

        [UICommand]
        public void Save()
        {
        }
    }
}
