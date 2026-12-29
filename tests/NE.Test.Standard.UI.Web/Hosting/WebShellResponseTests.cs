using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The page as the response carries it — streamed, private, UTF-8 — and what the framework's own prefix and assets answer.
/// </summary>
public sealed partial class WebShellResponseTests : IAsyncDisposable
{
    private const string SessionId = "shell-response-session";

    // Outside ASCII, and left as it is by the HTML encoder, so the response's own UTF-8 is what carries it.
    private const string Greeting = "Привет, мир";

    private readonly TempDirectory _folder = new("ne.test.shell-response");
    private readonly WebApplication _app;

    public WebShellResponseTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
    }

    [Fact]
    public async Task APageIsStreamedWholeAsPrivateUtf8()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage response = await GetAsync("/greeting");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.True(response.Headers.CacheControl?.Private);
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.Contains(Greeting, html, StringComparison.Ordinal);
        Assert.StartsWith("<!doctype html>", html, StringComparison.Ordinal);
        Assert.EndsWith("</html>", html, StringComparison.Ordinal);
    }

    /// <summary>The view's title names the document, encoded, so a browser's tab and history say which page it is.</summary>
    [Fact]
    public async Task APageCarriesItsViewsTitle()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage response = await GetAsync("/greeting");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("<title>Greeting &amp; welcome</title>", html, StringComparison.Ordinal);
    }

    /// <summary>The faces the page draws with are asked for in its head, not once a rule using them is matched.</summary>
    [Fact]
    public async Task APageAsksForItsFontsInItsHead()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage response = await GetAsync("/greeting");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var head = html[..html.IndexOf("</head>", StringComparison.Ordinal)];

        Assert.Matches(FontPreload("ne-glyphs"), head);
        Assert.Matches(FontPreload("geist"), head);
        Assert.True(head.IndexOf("rel=\"preload\"", StringComparison.Ordinal) < head.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal));
    }

    private static string FontPreload(string font)
        => $"<link rel=\"preload\" href=\"/_ne/fonts/{font}\\.woff2[^\"]*\" as=\"font\" type=\"font/woff2\" crossorigin(=\"\")?>";

    /// <summary>The framework's compression wraps the response's pipe; the streamed page must come out of it whole.</summary>
    [Fact]
    public async Task AStreamedPageComesThroughCompressionWhole()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpClient client = _app.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri("/greeting", UriKind.Relative));

        request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

        using HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None);
        using Stream body = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        using BrotliStream decompressed = new(body, CompressionMode.Decompress);
        using StreamReader reader = new(decompressed, Encoding.UTF8);

        var html = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        Assert.Contains("br", response.Content.Headers.ContentEncoding);
        Assert.Contains(Greeting, html, StringComparison.Ordinal);
        Assert.EndsWith("</html>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/_ne")]
    [InlineData("/_ne/nothing-here")]
    [InlineData("/_ne/values/a/b")]
    public async Task NothingUnderTheFrameworkPrefixIsAPage(string route)
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage response = await GetAsync(route);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// The theme is the same text for every reader: the private document links it rather than carrying it, at an address its content
    /// versions, cached for good there and revalidated anywhere else.
    /// </summary>
    [Fact]
    public async Task APageLinksTheThemesStylesheetCachedForGood()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpResponseMessage page = await GetAsync("/greeting");
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var head = html[..html.IndexOf("</head>", StringComparison.Ordinal)];
        var css = WebThemeCssBuilder.Build(_app.Services.GetRequiredService<UIApplication>().Theme);

        Match link = ThemeLink().Match(head);

        Assert.True(link.Success, "The head links no theme stylesheet.");
        Assert.DoesNotContain(css, head, StringComparison.Ordinal);
        Assert.True(link.Index < head.IndexOf("<style", StringComparison.Ordinal), "The theme does not come first.");

        using HttpClient client = _app.GetTestClient();
        using HttpResponseMessage sheet = await client.GetAsync(new Uri(WebUtility.HtmlDecode(link.Groups["href"].Value), UriKind.Relative), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, sheet.StatusCode);
        Assert.Equal("text/css", sheet.Content.Headers.ContentType?.MediaType);
        Assert.True(sheet.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), sheet.Headers.CacheControl?.MaxAge);
        Assert.NotNull(sheet.Headers.ETag);
        Assert.Equal(css, await sheet.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        using HttpResponseMessage stale = await client.GetAsync(new Uri($"{WebThemeStylesheet.PublicPath}?v=stale", UriKind.Relative), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, stale.StatusCode);
        Assert.True(stale.Headers.CacheControl?.NoCache);
    }

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(?<href>/_ne/css/ui-theme\\.css\\?v=[^\"]+)\" data-ui-theme-sheet>")]
    private static partial Regex ThemeLink();

    /// <summary>A hard reload asks again even for a versioned address; the ETag answers it without the bytes.</summary>
    [Fact]
    public async Task AVersionedAssetUnderTheFrameworkPrefixRevalidates()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        WebAssetDescriptor fonts = _app.Services.GetRequiredService<IWebAssetRegistry>().GetRequired("ui-fonts.css");

        Assert.StartsWith("/_ne/", fonts.PublicPath, StringComparison.Ordinal);

        using HttpClient client = _app.GetTestClient();
        using HttpResponseMessage fresh = await client.GetAsync(new Uri(fonts.ResolveVersionedPublicPath(), UriKind.Relative), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);

        using HttpRequestMessage again = new(HttpMethod.Get, new Uri(fonts.ResolveVersionedPublicPath(), UriKind.Relative));

        again.Headers.IfNoneMatch.Add(fresh.Headers.ETag!);

        using HttpResponseMessage revalidated = await client.SendAsync(again, CancellationToken.None);

        Assert.Equal(HttpStatusCode.NotModified, revalidated.StatusCode);
    }

    /// <summary>
    /// The framework's script goes out compressed once, as the browser takes it — Brotli before Gzip — and each form opens to the
    /// very bytes of the file; a browser that takes neither gets the file itself.
    /// </summary>
    [Fact]
    public async Task AnAssetIsServedPrecompressedAsTheBrowserTakesIt()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        WebAssetDescriptor script = _app.Services.GetRequiredService<IWebAssetRegistry>().GetRequired("ui.js");
        byte[] original;

        using (Stream source = script.Open())
        using (MemoryStream copy = new())
        {
            await source.CopyToAsync(copy, TestContext.Current.CancellationToken);
            original = copy.ToArray();
        }

        using HttpClient client = _app.GetTestClient();

        Assert.Equal(original, await ReadAssetAsync(client, script, "br, gzip", "br", static body => new BrotliStream(body, CompressionMode.Decompress)));
        Assert.Equal(original, await ReadAssetAsync(client, script, "gzip", "gzip", static body => new GZipStream(body, CompressionMode.Decompress)));
        Assert.Equal(original, await ReadAssetAsync(client, script, "br;q=0, gzip", "gzip", static body => new GZipStream(body, CompressionMode.Decompress)));
        Assert.Equal(original, await ReadAssetAsync(client, script, null, null, static body => body));
    }

    private static async Task<byte[]> ReadAssetAsync(HttpClient client, WebAssetDescriptor asset, string? acceptEncoding, string? expectedEncoding, Func<Stream, Stream> open)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(asset.ResolveVersionedPublicPath(), UriKind.Relative));

        if (acceptEncoding is not null)
            _ = request.Headers.TryAddWithoutValidation("Accept-Encoding", acceptEncoding);

        using HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedEncoding is null ? [] : [expectedEncoding], response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);

        using Stream body = await response.Content.ReadAsStreamAsync(CancellationToken.None).ConfigureAwait(false);
        using Stream opened = open(body);
        using MemoryStream copy = new();

        await opened.CopyToAsync(copy, CancellationToken.None).ConfigureAwait(false);

        return copy.ToArray();
    }

    /// <summary>A cold cache met by a burst: one request renders the shape and writes it, the rest wait for that render.</summary>
    [Fact]
    public async Task RequestsMissingOneKeyTogetherRenderItOnce()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        Task<HttpResponseMessage>[] requests = new Task<HttpResponseMessage>[6];

        for (var i = 0; i < requests.Length; i++)
            requests[i] = GetAsync("/plain");

        HttpResponseMessage[] responses = await Task.WhenAll(requests);

        foreach (HttpResponseMessage response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            response.Dispose();
        }

        Assert.Equal(1, _app.Services.GetRequiredService<CountingRenderer>().ShapeRenders);
    }

    [Fact]
    public async Task SoftNavigationFetchIsServedSameOriginAndSignalsIssuedSession()
    {
        await WebTestHostStart.StartAsync(_app, SessionId);

        using HttpClient client = _app.GetTestClient();

        using (HttpRequestMessage plainFetch = new(HttpMethod.Get, new Uri("/plain", UriKind.Relative)))
        {
            plainFetch.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
            plainFetch.Headers.Add("Sec-Fetch-Dest", "empty");

            using HttpResponseMessage rejected = await client.SendAsync(plainFetch, CancellationToken.None);
            Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        }

        using (HttpRequestMessage crossSite = new(HttpMethod.Get, new Uri("/plain", UriKind.Relative)))
        {
            crossSite.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
            crossSite.Headers.Add("Sec-Fetch-Dest", "empty");
            crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
            crossSite.Headers.Add(WebEndpointRouteBuilderExtensions.SoftNavigationHeader, "1");

            using HttpResponseMessage rejected = await client.SendAsync(crossSite, CancellationToken.None);
            Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        }

        using (HttpRequestMessage sameOrigin = new(HttpMethod.Get, new Uri("/plain", UriKind.Relative)))
        {
            sameOrigin.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionId}");
            sameOrigin.Headers.Add("Sec-Fetch-Dest", "empty");
            sameOrigin.Headers.Add("Sec-Fetch-Site", "same-origin");
            sameOrigin.Headers.Add(WebEndpointRouteBuilderExtensions.SoftNavigationHeader, "1");

            using HttpResponseMessage accepted = await client.SendAsync(sameOrigin, CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.False(accepted.Headers.Contains(WebEndpointRouteBuilderExtensions.SessionIssuedHeader));
            Assert.True(accepted.Headers.Contains(WebEndpointRouteBuilderExtensions.MetadataHeader));
            Assert.True(accepted.Headers.Contains(WebEndpointRouteBuilderExtensions.StylesHeader));
            Assert.True(accepted.Headers.Contains(WebEndpointRouteBuilderExtensions.ModulesHeader));

            var html = await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("data-ui-tooltip-placement=\"top\"", html, StringComparison.Ordinal);
            Assert.Contains("rel=\"modulepreload\"", html, StringComparison.Ordinal);
            Assert.Contains("/_ne/words/", html, StringComparison.Ordinal);
        }

        using HttpRequestMessage withoutCookie = new(HttpMethod.Get, new Uri("/plain", UriKind.Relative));
        withoutCookie.Headers.Add("Sec-Fetch-Dest", "empty");
        withoutCookie.Headers.Add("Sec-Fetch-Site", "same-origin");
        withoutCookie.Headers.Add(WebEndpointRouteBuilderExtensions.SoftNavigationHeader, "1");

        using HttpResponseMessage issued = await client.SendAsync(withoutCookie, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.True(issued.Headers.Contains(WebEndpointRouteBuilderExtensions.SessionIssuedHeader));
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

    /// <summary>The framework's renderer, counting the shape renders and slowing them so a burst of requests overlaps one.</summary>
    internal sealed class CountingRenderer(IWebViewRenderer inner) : IWebViewRenderer
    {
        private int _shapeRenders;

        public int ShapeRenders => Volatile.Read(ref _shapeRenders);

        public WebRenderResult Render(UIViewResolution resolution, IWebRenderValues? values = null)
        {
            if (values is null && resolution.Route.Route == "/plain")
            {
                _ = Interlocked.Increment(ref _shapeRenders);
                Thread.Sleep(200);
            }

            return inner.Render(resolution, values);
        }

        public void RenderComponent(WebRenderContext parent, UIComponentId componentId)
            => inner.RenderComponent(parent, componentId);
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<GreetingView, GreetingController>("/greeting");
            _ = application.Route<PlainView>("/plain");
        }
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddStandardRenderers();

            _ = services.AddSingleton(provider => new CountingRenderer(new WebViewRenderer(provider.GetRequiredService<IWebRendererRegistry>(), provider.GetRequiredService<UIApplication>())));
            _ = services.AddSingleton<IWebViewRenderer>(provider => provider.GetRequiredService<CountingRenderer>());
        }
    }

    private sealed class GreetingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-response.greeting";

        public override string Title => "Greeting & welcome";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(GreetingController.Title)));
    }

    private sealed partial class GreetingController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Title { get; set; }

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            Title = Greeting;

            return Task.CompletedTask;
        }
    }

    private sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shell-response.plain";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("plain"));
    }
}
