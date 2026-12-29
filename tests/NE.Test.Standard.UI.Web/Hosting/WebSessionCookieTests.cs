using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The session cookie's name: the application's own unless a client key names one, since a browser keeps one set of cookies per
/// host whatever the port, and two applications under one name sign each other out.
/// </summary>
public sealed class WebSessionCookieTests : IAsyncDisposable
{
    private readonly List<WebApplication> _apps = [];

    [Fact]
    public async Task TwoApplicationsOnOneHostWriteCookiesOfTheirOwn()
    {
        WebApplication home = await StartAsync<PlainUIStartup>("NE.Home.Web");
        WebApplication demo = await StartAsync<PlainUIStartup>("DemoApp.Web");

        Assert.Equal("ne.ui.session.ne.home.web", await ReadSetCookieNameAsync(home));
        Assert.Equal("ne.ui.session.demoapp.web", await ReadSetCookieNameAsync(demo));
    }

    [Fact]
    public async Task AClientKeyNamesTheCookieAsItIs()
    {
        WebApplication app = await StartAsync<NamedUIStartup>("NE.Home.Web");

        Assert.Equal(NamedUIStartup.Key, await ReadSetCookieNameAsync(app));
    }

    /// <summary>
    /// A client key carrying a cookie prefix of its own is refused as the endpoints are mapped: over HTTP it would go out without
    /// <c>Secure</c>, which the browser refuses to keep, and every attach would reload; over HTTPS the cookie takes <c>__Host-</c> anyway.
    /// </summary>
    [Fact]
    public async Task AClientKeyWithACookiePrefixIsRefusedAtStartup()
    {
        InvalidOperationException host = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync<HostPrefixedUIStartup>("NE.Home.Web"));
        InvalidOperationException secure = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync<SecurePrefixedUIStartup>("NE.Home.Web"));

        Assert.Contains(HostPrefixedUIStartup.Key, host.Message, StringComparison.Ordinal);
        Assert.Contains(SecurePrefixedUIStartup.Key, secure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Outside Development, a cookie written over plain HTTP is logged once: behind a proxy that ends TLS without forwarded headers it
    /// goes out without <c>Secure</c> or <c>__Host-</c>, and nothing else would say so.
    /// </summary>
    [Theory]
    [InlineData("Production", false, 1)]
    [InlineData("Production", true, 0)]
    [InlineData("Development", false, 0)]
    public async Task ACookieOverPlainHttpIsLoggedOnceOutsideDevelopment(string environment, bool https, int warnings)
    {
        WebApplication app = await StartAsync<PlainUIStartup>("NE.Home.Web");
        UIApplication application = app.Services.GetRequiredService<UIApplication>();
        RecordingLogger<WebSessionCookie> logger = new();
        WebSessionCookie cookie = new(application, new HostingEnvironment { EnvironmentName = environment }, logger);

        for (var i = 0; i < 2; i++)
        {
            DefaultHttpContext http = new();

            http.Request.IsHttps = https;
            cookie.Write(http, application.Sessions, "secret");
        }

        Assert.Equal(warnings, logger.Warnings.Count);
    }

    [Theory]
    [InlineData("NE.Home.Web", "ne.ui.session.ne.home.web")]
    [InlineData("My App (Beta)", "ne.ui.session.my-app--beta-")]
    [InlineData("Caf\u00e9_2-x;y", "ne.ui.session.caf-_2-x-y")]
    [InlineData("", "ne.ui.session")]
    [InlineData(null, "ne.ui.session")]
    public void TheApplicationsNameBecomesACookieToken(string? applicationName, string expected)
        => Assert.Equal(expected, WebSessionCookie.NameFor(applicationName));

    private async Task<WebApplication> StartAsync<TStartup>(string applicationName)
        where TStartup : UIStartupBase, new()
    {
        WebApplication app = WebTestHostStart.Build<TestWebStartup<TStartup>, TStartup>(options: new WebApplicationOptions { ApplicationName = applicationName, EnvironmentName = "Production" });

        _apps.Add(app);

        await WebTestHostStart.StartAsync(app).ConfigureAwait(true);

        return app;
    }

    /// <summary>The name of the session cookie a first page load is handed.</summary>
    private static async Task<string> ReadSetCookieNameAsync(WebApplication app)
    {
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri("/page", UriKind.Relative), CancellationToken.None).ConfigureAwait(true);

        _ = response.EnsureSuccessStatusCode();

        return response.Headers.GetValues("Set-Cookie").Select(static cookie => cookie.Split('=')[0]).Single();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (WebApplication app in _apps)
            await WebTestHostStart.StopAndDisposeAsync(app).ConfigureAwait(false);
    }

    private class PlainUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<PlainView>("/page");
    }

    private sealed class NamedUIStartup : PlainUIStartup
    {
        public const string Key = "home.session";

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            base.ConfigureApplication(application);

            _ = application.ConfigureSessions(static options => options.ClientKey = Key);
        }
    }

    private sealed class HostPrefixedUIStartup : PlainUIStartup
    {
        public const string Key = "__Host-home.session";

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            base.ConfigureApplication(application);

            _ = application.ConfigureSessions(static options => options.ClientKey = Key);
        }
    }

    private sealed class SecurePrefixedUIStartup : PlainUIStartup
    {
        public const string Key = "__secure-home.session";

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            base.ConfigureApplication(application);

            _ = application.ConfigureSessions(static options => options.ClientKey = Key);
        }
    }

    private sealed class TestWebStartup<TStartup> : WebStartupBase<TStartup>
        where TStartup : UIStartupBase, new()
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.session-cookie.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent().AddChild(new TextComponent().SetTitle("Page"));
    }
}
