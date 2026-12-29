using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A page whose controller fails while this reader's values are rendered is answered by the error route, as a failed resolution is;
/// an address the application has not is answered by the not-found page, as a 404.
/// </summary>
public sealed partial class WebPageRenderErrorTests : IAsyncDisposable
{
    private const string SessionSecret = "render-error-session";

    private readonly WebApplication _app;

    public WebPageRenderErrorTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    [Fact]
    public async Task FailedRenderShowsTheErrorPage()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await GetAsync("/broken");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(ErrorPageView.Marker, html, StringComparison.Ordinal);
        // The runtime attaches to the page it was given, not to the address, which would build the failing controller again.
        Assert.Contains("data-ui-navigation=", html, StringComparison.Ordinal);
        Assert.Contains("&quot;route&quot;:&quot;/error&quot;", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAddressTheApplicationHasNotIsA404WithTheNotFoundPage()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage page = await GetAsync("/no-such-page");
        using HttpResponseMessage file = await GetAsync("/images/missing.jpg");

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);
        Assert.Contains("&quot;route&quot;:&quot;/not-found&quot;", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheNotFoundPageAskedForByItsOwnAddressIsFound()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await GetAsync("/not-found");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> GetAsync(string route)
    {
        using HttpClient client = _app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        return await client.GetAsync(new Uri(route, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
        => await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<BrokenView, BrokenController>("/broken");
            _ = application.ErrorView<ErrorPageView>("/error");
        }
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => services.AddStandardRenderers();
    }

    private sealed class BrokenView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-error.broken";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(BrokenController.Title)));
    }

    private sealed partial class BrokenController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Title { get; set; }

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
            => throw new InvalidOperationException("The controller cannot start.");
    }

    private sealed class ErrorPageView : UIViewBase, IUIViewDefinition
    {
        public const string Marker = "render-error-page-marker";

        public static string ViewKey => "test.render-error.error";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle(Marker));
    }
}
