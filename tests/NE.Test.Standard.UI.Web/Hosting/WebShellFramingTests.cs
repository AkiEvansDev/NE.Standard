using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// Who may frame a page, and what a page answers a request that is not a page load: a sibling site framing a signed-in page could
/// steer its reader's presses, and an <c>&lt;img&gt;</c> naming a page's address in another reader's content would run its controller's
/// navigation hooks as that reader.
/// </summary>
public sealed class WebShellFramingTests : IAsyncDisposable
{
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    [Fact]
    public async Task APageMayBeFramedByItsOwnOriginAlone()
    {
        await StartAsync(static _ => { });

        using HttpResponseMessage response = await SendAsync("/page");

        Assert.Equal("SAMEORIGIN", Header(response, "X-Frame-Options"));
        Assert.Equal("frame-ancestors 'self'", Header(response, "Content-Security-Policy"));
    }

    /// <summary>The host's own list is the whole rule: the legacy header can name no other origin, so it is left out.</summary>
    [Fact]
    public async Task AHostsListOfAncestorsReplacesTheOwnOrigin()
    {
        await StartAsync(static options => options.FrameAncestors = "'self' https://partner.example");

        using HttpResponseMessage response = await SendAsync("/page");

        Assert.Null(Header(response, "X-Frame-Options"));
        Assert.Equal("frame-ancestors 'self' https://partner.example", Header(response, "Content-Security-Policy"));
    }

    /// <summary>
    /// A host's own policy, sent from middleware ahead of the framework's, stands beside the framing rule — a browser enforces each
    /// policy header on its own, so the host's <c>script-src</c> still holds on the page — and its own <c>X-Frame-Options</c> stays.
    /// </summary>
    [Theory]
    [InlineData(null, "frame-ancestors 'self'")]
    [InlineData("'self' https://partner.example", "frame-ancestors 'self' https://partner.example")]
    public async Task AHostsOwnPolicyStandsBesideTheFramingRule(string? ancestors, string framing)
    {
        await StartAsync(options => options.FrameAncestors = ancestors, static app => _ = app.Use(static (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = "script-src 'self'";
            context.Response.Headers.XFrameOptions = "DENY";

            return next(context);
        }));

        using HttpResponseMessage response = await SendAsync("/page");

        Assert.Equal(["script-src 'self'", framing], response.Headers.GetValues("Content-Security-Policy"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
    }

    /// <summary>Where the host names who may frame a page, a frame another site asks for is a page load: the browser holds it to the list.</summary>
    [Theory]
    [InlineData("same-site")]
    [InlineData("cross-site")]
    public async Task AFrameFromAnotherSiteLoadsWhereTheHostNamesWhoMayFrame(string fetchSite)
    {
        await StartAsync(static options => options.FrameAncestors = "https://partner.example");

        using HttpResponseMessage response = await SendAsync("/navigated", "iframe", fetchSite);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, App.Services.GetRequiredService<FramingProbe>().Navigated);
        Assert.Equal("frame-ancestors https://partner.example", Header(response, "Content-Security-Policy"));
    }

    [Fact]
    public async Task FramingLeftToTheHostSendsNothing()
    {
        await StartAsync(static options => options.RestrictFraming = false);

        using HttpResponseMessage response = await SendAsync("/page");

        Assert.Null(Header(response, "X-Frame-Options"));
        Assert.Null(Header(response, "Content-Security-Policy"));
    }

    /// <summary>
    /// A page fetched as anything but a document is answered <c>404</c> before its session or controller is touched; a request that
    /// does not say what it is fetched as is a page load.
    /// </summary>
    [Theory]
    [InlineData("image", HttpStatusCode.NotFound)]
    [InlineData("script", HttpStatusCode.NotFound)]
    [InlineData("empty", HttpStatusCode.NotFound)]
    [InlineData("object", HttpStatusCode.NotFound)]
    [InlineData("document", HttpStatusCode.OK)]
    [InlineData(null, HttpStatusCode.OK)]
    public async Task OnlyADocumentRunsAPagesHooks(string? destination, HttpStatusCode expected)
    {
        await StartAsync(static _ => { });

        using HttpResponseMessage response = await SendAsync("/navigated?x=1", destination);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1 : 0, App.Services.GetRequiredService<FramingProbe>().Navigated);
        Assert.Equal(expected == HttpStatusCode.OK, response.Headers.Contains("Set-Cookie"));
    }

    /// <summary>A frame is a page load where the page may be framed by whoever asks: its own origin's frame, or any where the host lets others.</summary>
    [Theory]
    [InlineData(true, "same-origin", HttpStatusCode.OK)]
    [InlineData(true, "same-site", HttpStatusCode.NotFound)]
    [InlineData(true, "cross-site", HttpStatusCode.NotFound)]
    [InlineData(false, "same-site", HttpStatusCode.OK)]
    public async Task AFrameIsAPageLoadWhereThePageMayBeFramed(bool restrictFraming, string fetchSite, HttpStatusCode expected)
    {
        await StartAsync(options => options.RestrictFraming = restrictFraming);

        using HttpResponseMessage response = await SendAsync("/navigated", "iframe", fetchSite);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1 : 0, App.Services.GetRequiredService<FramingProbe>().Navigated);
    }

    /// <summary>Starts the application, the host's own middleware — <paramref name="pipeline"/> — ahead of the framework's.</summary>
    private async Task StartAsync(Action<WebEndpointOptions> configure, Action<WebApplication>? pipeline = null)
    {
        _app = WebTestHostStart.Build<FramingWebStartup, FramingUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" },
            services: collection =>
            {
                _ = collection.Configure(configure);
                _ = collection.AddSingleton<FramingProbe>();
            },
            pipeline: pipeline
        );
        await WebTestHostStart.StartAsync(_app).ConfigureAwait(true);
    }

    /// <summary>A request as a browser sends it, saying what it fetches the page as and where it comes from where given.</summary>
    private async Task<HttpResponseMessage> SendAsync(string path, string? destination = null, string? fetchSite = null)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(path, UriKind.Relative));

        if (destination is not null)
            _ = request.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", destination);

        if (fetchSite is not null)
            _ = request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    private static string? Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? string.Join(", ", values) : null;

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>How many times the controller heard a navigation.</summary>
    internal sealed class FramingProbe
    {
        private int _navigated;

        public int Navigated => Volatile.Read(ref _navigated);

        public void Navigate()
            => Interlocked.Increment(ref _navigated);
    }

    private sealed class FramingUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<FramingView>("/page");
            _ = application.Route<FramingView, FramingController>("/navigated");
        }
    }

    private sealed class FramingWebStartup : WebStartupBase<FramingUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class FramingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.framing.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Framed"));
    }

    private sealed class FramingController(FramingProbe probe) : UIControllerBase
    {
        protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            probe.Navigate();

            return Task.CompletedTask;
        }
    }
}
