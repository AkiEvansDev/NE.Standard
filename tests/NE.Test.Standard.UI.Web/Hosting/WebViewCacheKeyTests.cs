using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A render cache key is <c>{ViewKey}:{Language}:{Fingerprint}</c> — nothing else, so a session id or a theme cannot split it.
/// </summary>
public sealed class WebViewCacheKeyTests : IAsyncDisposable
{
    private const string PoisonMarker = "<div>POISON-MARKER</div>";

    private readonly string _cacheDirectory = Path.Combine(Path.GetTempPath(), $"ne.test.view-cache.{Guid.NewGuid():N}");
    private readonly WebApplication _app;

    public WebViewCacheKeyTests()
    {
        _app = WebTestHostStart.Build<WebTestCacheKeyWebStartup, WebTestCacheKeyUIStartup>(
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _cacheDirectory)
        );
    }

    [Fact]
    public async Task TwoSessionsDifferingOnlyInThemeAndIdShareTheSameCacheEntry()
    {
        (var bodyA, var bodyB) = await RunAsync(TestContext.Current.CancellationToken);

        Assert.Contains(PoisonMarker, bodyA, StringComparison.Ordinal);
        Assert.Contains(PoisonMarker, bodyB, StringComparison.Ordinal);
    }

    private async Task<(string BodyA, string BodyB)> RunAsync(CancellationToken cancellationToken)
    {
        _ = await _app.MapStandardUIWebAsync(cancellationToken).ConfigureAwait(false);
        await _app.StartAsync(cancellationToken).ConfigureAwait(false);

        IUserSessionStore sessions = _app.Services.GetRequiredService<IUserSessionStore>();
        IWebViewRenderCache cache = _app.Services.GetRequiredService<IWebViewRenderCache>();
        UIApplication application = _app.Services.GetRequiredService<UIApplication>();
        IUIHost host = _app.Services.GetRequiredService<IUIHost>();

        var language = application.Translator.DefaultLanguage;

        // The compile's fingerprint is part of the key: the same compile answers both sessions.
        UIViewResolution resolution = await host.ResolveViewAsync(
            new UINavigationRequest { Route = "/cache-key-view" },
            new UserSessionInitData(),
            UIViewRequestPhase.Open,
            cancellationToken
        ).ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;

        await sessions.SaveAsync(new UserSessionState
        {
            SessionId = "session-a",
            Language = language,
            ThemeMode = UIThemeMode.Light,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        }, cancellationToken).ConfigureAwait(false);

        await sessions.SaveAsync(new UserSessionState
        {
            SessionId = "session-b",
            Language = language,
            ThemeMode = UIThemeMode.Dark,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        }, cancellationToken).ConfigureAwait(false);

        await cache.SetRenderAsync(
            $"{WebTestCacheKeyView.ViewKey}:{language}:{resolution.View.Fingerprint}",
            new WebCachedViewRender { Html = Encoding.UTF8.GetBytes(PoisonMarker), MetadataJson = "{}"u8.ToArray() },
            cancellationToken
        ).ConfigureAwait(false);

        using HttpClient client = _app.GetTestClient();

        var bodyA = await GetAsync(client, "session-a", cancellationToken).ConfigureAwait(false);
        var bodyB = await GetAsync(client, "session-b", cancellationToken).ConfigureAwait(false);

        return (bodyA, bodyB);
    }

    private async Task<string> GetAsync(HttpClient client, string sessionId, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/cache-key-view");

        request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={sessionId}");

        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

        _ = response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync().ConfigureAwait(false);

        if (Directory.Exists(_cacheDirectory))
            Directory.Delete(_cacheDirectory, recursive: true);
    }
}
