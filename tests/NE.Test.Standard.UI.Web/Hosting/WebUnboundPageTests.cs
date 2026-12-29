using System;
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
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A page with a controller and nothing bound — a shell that only answers commands — renders as the same page without one does,
/// and one view on a route with a controller and on one without renders on both, whichever is asked for first.
/// </summary>
public sealed partial class WebUnboundPageTests : IAsyncDisposable
{
    private const string SessionSecret = "unbound-page-session";

    private readonly WebApplication _app;

    public WebUnboundPageTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    [Fact]
    public async Task APageWithAControllerAndNothingBoundRendersItsRegions()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var html = await GetAsync("/commands");

        Assert.Contains(UnboundView.HeaderMarker, html, StringComparison.Ordinal);
        Assert.Contains(UnboundView.ContentMarker, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneViewRendersWithAndWithoutAControllerWhicheverComesFirst()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var withController = await GetAsync("/shared-with");
        var without = await GetAsync("/shared-without");
        var withAgain = await GetAsync("/shared-with");

        Assert.Contains(SharedView.Marker, withController, StringComparison.Ordinal);
        Assert.Contains(SharedView.Marker, without, StringComparison.Ordinal);
        Assert.Contains(SharedView.Marker, withAgain, StringComparison.Ordinal);
    }

    private async Task<string> GetAsync(string route)
    {
        using HttpClient client = _app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        using HttpResponseMessage response = await client.GetAsync(new Uri(route, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);

        _ = response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
        => await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<UnboundView, CommandController>("/commands");
            _ = application.Route<SharedView, CommandController>("/shared-with");
            _ = application.Route<SharedView>("/shared-without");
        }
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => services.AddStandardRenderers();
    }

    private sealed class UnboundView : UIViewBase, IUIViewDefinition
    {
        public const string HeaderMarker = "unbound-header-marker";
        public const string ContentMarker = "unbound-content-marker";

        public static string ViewKey => "test.unbound.commands";

        protected override IVisualComponent? CreateHeader()
            => new TextComponent().SetTitle(HeaderMarker);

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle(ContentMarker);
    }

    private sealed class SharedView : UIViewBase, IUIViewDefinition
    {
        public const string Marker = "unbound-shared-marker";

        public static string ViewKey => "test.unbound.shared";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle(Marker);
    }

    private sealed partial class CommandController : UIControllerBase
    {
        [UICommand]
        public void Press() { }
    }
}
