using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// What the web edge does for a session: the cookie carries a secret the store never sees, under the <c>__Host-</c> prefix over HTTPS;
/// a lifetime rewrites only a key whose session still stands; a sign-in's key reaches its page as a token traded once, same origin only,
/// by the browser it was issued to; and the request's connection, languages and the browser's zone reach the session and the controller.
/// </summary>
public sealed partial class WebSessionEdgeTests : IAsyncDisposable
{
    private const string SessionSecret = "edge-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);
    private static readonly Uri BaseAddress = new("http://localhost/");

    // A loaded CI runner can hold a push past ten seconds; a push that never comes still fails, a minute later.
    private static readonly TimeSpan PushWait = TimeSpan.FromSeconds(60);

    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private string SessionCookie => WebTestHostStart.SessionCookieName(App);

    [Fact]
    public async Task AFirstLoadHandsTheClientASecretAndTheStoreOnlyItsId()
    {
        await StartAsync();

        using HttpResponseMessage response = await SendAsync("/page", secret: null);
        var secret = ReadSetCookie(response);
        IUserSessionStore store = App.Services.GetRequiredService<IUserSessionStore>();

        Assert.NotNull(secret);
        Assert.Null(await store.TryGetAsync(secret, TestContext.Current.CancellationToken));
        Assert.NotNull(await store.TryGetAsync(UISessionSecret.ToSessionId(secret), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AKnownKeyIsNotWrittenAgainWithoutALifetime()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        using HttpResponseMessage response = await SendAsync("/page", SessionSecret);

        Assert.Null(ReadSetCookie(response));
    }

    [Fact]
    public async Task WithALifetimeTheKeyIsWrittenAgainWhileItsSessionStands()
    {
        await StartAsync<LifetimeUIStartup>();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        using HttpResponseMessage response = await SendAsync("/page", SessionSecret);

        Assert.Equal(SessionSecret, ReadSetCookie(response));
    }

    /// <summary>
    /// A load that overlapped another's sign-in rotation holds the old id: its key written after the other's would put back a key
    /// whose session has ended, so it is left alone.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithALifetimeAKeyWhoseSessionMovedMeanwhileIsNotWrittenBack(bool rotated)
    {
        await StartAsync<LifetimeUIStartup>();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        IUserSessionStore store = App.Services.GetRequiredService<IUserSessionStore>();
        EdgeProbe probe = App.Services.GetRequiredService<EdgeProbe>();

        // Another tab's rotation, landing once this load has resolved its session: done (the old id gone) or still pending.
        probe.AfterOpen = () => rotated
            ? store.RemoveAsync(SessionId).AsTask()
            : store.TryUpdateAsync(SessionId, static session => session with { PendingIdRotation = true }).AsTask();

        using HttpResponseMessage response = await SendAsync("/page", SessionSecret);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(ReadSetCookie(response));
    }

    [Fact]
    public async Task TheConnectionReachesTheRenderAndTheAttach()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        EdgeProbe probe = App.Services.GetRequiredService<EdgeProbe>();

        using HttpResponseMessage response = await SendAsync("/navigated", SessionSecret, userAgent: "EdgeTest/1.0");

        UIConnectionInfo rendered = Assert.Single(probe.Connections);

        Assert.Equal("EdgeTest/1.0", rendered.UserAgent);
        Assert.Equal(BaseAddress, rendered.BaseUri);

        _ = await AttachAsync(await ConnectAsync(), "/navigated", timeZone: null);

        Assert.Equal(2, probe.Connections.Count);
        Assert.Equal(BaseAddress, probe.Connections[1].BaseUri);
        Assert.Equal(2, probe.Filtered.Count);
    }

    [Fact]
    public async Task ANewSessionSpeaksTheFirstLanguageTheBrowserAsksFor()
    {
        await StartAsync();

        using HttpResponseMessage response = await SendAsync("/page", secret: null, acceptLanguage: "fr-FR, nl;q=0.9, en;q=0.8");
        var secret = ReadSetCookie(response);

        Assert.NotNull(secret);

        UserSessionState? stored = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(UISessionSecret.ToSessionId(secret), TestContext.Current.CancellationToken);

        Assert.Equal("nl", stored?.Language);
    }

    [Fact]
    public async Task TheAttachKeepsTheBrowsersZoneOnTheSession()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        using HttpResponseMessage page = await SendAsync("/navigated", SessionSecret);
        _ = await AttachAsync(await ConnectAsync(), "/navigated", "Europe/Berlin");

        UserSessionState? stored = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(SessionId, TestContext.Current.CancellationToken);

        Assert.Equal("Europe/Berlin", stored?.TimeZone);
        Assert.Equal(new DateTime(2026, 1, 15, 13, 0, 0), App.Services.GetRequiredService<EdgeProbe>().NoonOnTheReadersClock);
    }

    /// <summary>
    /// A sign-in moves the session at once and pushes its page a token; trading it — once — hands the page the new key, and the old key
    /// opens nothing: a load presenting it is a new anonymous session.
    /// </summary>
    [Fact]
    public async Task ASignInsTokenIsTradedOnceForTheNewKey()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        IUserSessionStore store = App.Services.GetRequiredService<IUserSessionStore>();
        var eventId = await ReadEventIdAsync("/sign-in");
        HubConnection connection = await ConnectAsync();
        Task<string> pushedToken = ReceiveSessionKeyAsync(connection);

        _ = await AttachAsync(connection, "/sign-in", timeZone: null);

        JsonElement signedIn = await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None);
        var token = await pushedToken.ConfigureAwait(true);

        using HttpResponseMessage traded = await TradeAsync(token, "same-origin");
        using HttpResponseMessage again = await TradeAsync(token, "same-origin");
        using HttpResponseMessage oldKey = await SendAsync("/page", SessionSecret);

        var secret = ReadSetCookie(traded);
        var issued = ReadSetCookie(oldKey);

        Assert.True(signedIn.GetProperty("command").GetProperty("success").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, traded.StatusCode);
        Assert.NotNull(secret);
        Assert.True((await store.TryGetAsync(UISessionSecret.ToSessionId(secret), TestContext.Current.CancellationToken))?.IsAuthenticated);
        Assert.Null(await store.TryGetAsync(SessionId, TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Null(ReadSetCookie(again));
        Assert.NotNull(issued);
        Assert.NotEqual(secret, issued);
        Assert.False((await store.TryGetAsync(UISessionSecret.ToSessionId(issued), TestContext.Current.CancellationToken))?.IsAuthenticated);
    }

    /// <summary>
    /// An application decorating <see cref="IUISessions"/> still signs in at once: the page's context reaches the host itself, so the
    /// sign-in never falls back to a rotation at the next load, which a load of the old id could claim.
    /// </summary>
    [Fact]
    public async Task ASignInReachesTheHostWhereTheApplicationDecoratesItsSessions()
    {
        await StartAsync<EdgeUIStartup>(services: static services => _ = services.AddSingleton<IUISessions>(static provider => new DecoratedSessions((IUISessions)provider.GetRequiredService<IUIHost>())));
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        _ = Assert.IsType<DecoratedSessions>(App.Services.GetRequiredService<IUISessions>());

        var eventId = await ReadEventIdAsync("/sign-in");
        HubConnection connection = await ConnectAsync();
        Task<string> pushedToken = ReceiveSessionKeyAsync(connection);

        _ = await AttachAsync(connection, "/sign-in", timeZone: null);
        _ = await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None);

        using HttpResponseMessage traded = await TradeAsync(await pushedToken.ConfigureAwait(true), "same-origin");

        Assert.Equal(HttpStatusCode.NoContent, traded.StatusCode);
        Assert.Null(await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(SessionId, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// The signed-in page goes on over the connection it signed in on, whose cookie names the old id: its own theme switch is stored on the
    /// session's new id.
    /// </summary>
    [Fact]
    public async Task TheSignedInPagesSwitchReachesItsNewSession()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        var eventId = await ReadEventIdAsync("/sign-in");
        HubConnection connection = await ConnectAsync();
        Task<string> pushedToken = ReceiveSessionKeyAsync(connection);

        _ = await AttachAsync(connection, "/sign-in", timeZone: null);
        _ = await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None);

        var token = await pushedToken.ConfigureAwait(true);

        await connection.InvokeAsync("SetThemeAsync", new { Theme = "dark" }, CancellationToken.None);

        using HttpResponseMessage traded = await TradeAsync(token, "same-origin");
        UserSessionState? signedIn = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(UISessionSecret.ToSessionId(ReadSetCookie(traded)!), TestContext.Current.CancellationToken);

        Assert.Equal(UIThemeMode.Dark, signedIn?.ThemeMode);
    }

    /// <summary>A token is good for a minute: within it, it trades for its key; past it, for nothing.</summary>
    [Fact]
    public async Task ATokenPastItsMinuteTradesForNothing()
    {
        ManualTime time = new();

        await StartAsync<EdgeUIStartup>(time);

        WebSessionKeys keys = App.Services.GetRequiredService<WebSessionKeys>();
        UISessionSecret key = UISessionSecret.New();
        var token = keys.Issue(key, SessionId);

        time.Advance(WebSessionKeys.Lifetime - TimeSpan.FromSeconds(1));

        using HttpResponseMessage inTime = await TradeAsync(token, "same-origin");

        var late = keys.Issue(UISessionSecret.New(), SessionId);

        time.Advance(WebSessionKeys.Lifetime);

        using HttpResponseMessage expired = await TradeAsync(late, "same-origin");

        Assert.Equal(HttpStatusCode.NoContent, inTime.StatusCode);
        Assert.Equal(key.Value, ReadSetCookie(inTime));
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
        Assert.Null(ReadSetCookie(expired));
    }

    /// <summary>
    /// A trade from a sibling subdomain, which the session's <c>Lax</c> cookie reaches, or from another site — told by
    /// <c>Sec-Fetch-Site</c>, or by <c>Origin</c> alone where a browser sends no fetch metadata — is refused, and the token is not spent.
    /// A request carrying neither header is no browser's cross-site request, and trades as every framework POST does.
    /// </summary>
    [Theory]
    [InlineData("same-site", null, HttpStatusCode.Forbidden)]
    [InlineData("cross-site", null, HttpStatusCode.Forbidden)]
    [InlineData(null, "https://elsewhere.example", HttpStatusCode.Forbidden)]
    [InlineData(null, "https://localhost", HttpStatusCode.Forbidden)]
    [InlineData(null, "http://localhost", HttpStatusCode.NoContent)]
    [InlineData(null, null, HttpStatusCode.NoContent)]
    public async Task ATradeFromAnotherSiteIsRefused(string? fetchSite, string? origin, HttpStatusCode expected)
    {
        await StartAsync();

        var token = App.Services.GetRequiredService<WebSessionKeys>().Issue(UISessionSecret.New(), SessionId);

        using HttpResponseMessage asked = await TradeAsync(token, fetchSite, origin: origin);
        using HttpResponseMessage again = await TradeAsync(token, "same-origin");

        Assert.Equal(expected, asked.StatusCode);
        Assert.Equal(expected == HttpStatusCode.NoContent, ReadSetCookie(asked) is not null);
        Assert.Equal(expected == HttpStatusCode.NoContent ? HttpStatusCode.NotFound : HttpStatusCode.NoContent, again.StatusCode);
    }

    /// <summary>
    /// A token trades only with the cookie of the session it was issued from — the signing page's browser, which still holds it then:
    /// another browser's cookie, or none, opens nothing, and leaves the token to its own.
    /// </summary>
    [Fact]
    public async Task ATokenTradesOnlyWithTheSessionItWasIssuedFrom()
    {
        await StartAsync();

        UISessionSecret key = UISessionSecret.New();
        var token = App.Services.GetRequiredService<WebSessionKeys>().Issue(key, SessionId);

        using HttpResponseMessage another = await TradeAsync(token, "same-origin", secret: "another-browser");
        using HttpResponseMessage none = await TradeAsync(token, "same-origin", secret: null);
        using HttpResponseMessage own = await TradeAsync(token, "same-origin");

        Assert.Equal(HttpStatusCode.NotFound, another.StatusCode);
        Assert.Null(ReadSetCookie(another));
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        Assert.Equal(key.Value, ReadSetCookie(own));
    }

    /// <summary>
    /// A body not declared JSON is refused before it is read — a <c>text/plain</c> POST is one any page may send without asking — and a
    /// body past a token's size before it is parsed; neither spends the token.
    /// </summary>
    [Theory]
    [InlineData("text/plain", 0, HttpStatusCode.UnsupportedMediaType)]
    [InlineData("application/json", 2048, HttpStatusCode.RequestEntityTooLarge)]
    public async Task ATradeThatIsNoTokenIsRefused(string contentType, int padding, HttpStatusCode expected)
    {
        await StartAsync();

        var token = App.Services.GetRequiredService<WebSessionKeys>().Issue(UISessionSecret.New(), SessionId);
        var body = JsonSerializer.Serialize(new { token, padding = new string('x', padding) });

        using HttpResponseMessage refused = await TradeAsync(token, "same-origin", contentType: contentType, body: body);
        using HttpResponseMessage traded = await TradeAsync(token, "same-origin");

        Assert.Equal(expected, refused.StatusCode);
        Assert.Null(ReadSetCookie(refused));
        Assert.Equal(HttpStatusCode.NoContent, traded.StatusCode);
    }

    /// <summary>
    /// The signed-in page attaching again on its connection — a resync — is the session's new id, not the old one the connection's cookie
    /// named, which the store no longer holds: it is answered as any resync, not with a reload.
    /// </summary>
    [Fact]
    public async Task TheSignedInPageAttachesAgainOnItsConnection()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        var eventId = await ReadEventIdAsync("/sign-in");
        HubConnection connection = await ConnectAsync();
        var tab = $"tab-{Guid.NewGuid():N}";

        JsonElement attached = await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = tab, Route = "/sign-in" }, CancellationToken.None);

        _ = await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None);

        JsonElement again = await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = tab, Route = "/sign-in", Runtime = attached.GetProperty("runtime").GetString() }, CancellationToken.None);

        Assert.False(again.TryGetProperty("reload", out JsonElement reload) && reload.GetBoolean());
        Assert.False(again.TryGetProperty("fresh", out JsonElement fresh) && fresh.GetBoolean());
    }

    /// <summary>
    /// A value of the sign-in's own answer too large for the hub is staged under the new id: the page reads it with the key it trades for,
    /// which is why the client fetches it only once the trade has answered.
    /// </summary>
    [Fact]
    public async Task AStagedValueOfTheSignInsAnswerIsReadWithTheNewKey()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        var eventId = await ReadEventIdAsync("/sign-in", 1);
        HubConnection connection = await ConnectAsync();
        Task<string> pushedToken = ReceiveSessionKeyAsync(connection);
        Task<string> pushedValue = ReceiveValueTokenAsync(connection);

        _ = await AttachAsync(connection, "/sign-in", timeZone: null);

        JsonElement signedIn = await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None);
        var valueToken = ReadValueToken(signedIn.GetProperty("changes")) ?? await pushedValue.ConfigureAwait(true);

        using HttpResponseMessage traded = await TradeAsync(await pushedToken.ConfigureAwait(true), "same-origin");
        using HttpResponseMessage withOldKey = await ReadStagedValueAsync(valueToken, connection.ConnectionId!, SessionSecret);
        using HttpResponseMessage withNewKey = await ReadStagedValueAsync(valueToken, connection.ConnectionId!, ReadSetCookie(traded)!);

        Assert.Equal(HttpStatusCode.Unauthorized, withOldKey.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withNewKey.StatusCode);
        Assert.Equal(JsonSerializer.Serialize(EdgeSignInController.LargeNote), await withNewKey.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Over HTTPS the cookie goes by the <c>__Host-</c> prefix — Secure, the whole host, no Domain — so a sibling subdomain can neither
    /// set nor shadow it; a cookie under the plain name opens nothing there.
    /// </summary>
    [Fact]
    public async Task OverHttpsTheCookieGoesByTheHostPrefix()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        var prefixed = $"__Host-{SessionCookie}";

        using HttpResponseMessage plain = await SendAsync("/page", SessionSecret, https: true);
        using HttpResponseMessage named = await SendAsync("/page", SessionSecret, https: true, cookieName: prefixed);

        var written = Assert.Single(plain.Headers.GetValues("Set-Cookie"));

        Assert.StartsWith($"{prefixed}=", written, StringComparison.Ordinal);
        Assert.DoesNotContain(SessionSecret, written, StringComparison.Ordinal);
        Assert.Contains("secure", written, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", written, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", written, StringComparison.OrdinalIgnoreCase);
        Assert.False(named.Headers.Contains("Set-Cookie"));
    }

    /// <summary>
    /// A sign-in the controller makes as a page load builds its runtime is that load's to hand out: one cookie of the name, the new key,
    /// in place of the one the load was issued.
    /// </summary>
    [Fact]
    public async Task ASignInDuringAPageLoadHandsOutItsKeyAlone()
    {
        await StartAsync();

        using HttpResponseMessage response = await SendAsync("/sign-in?signIn=1", secret: null);

        var written = Assert.Single(response.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith($"{SessionCookie}=", StringComparison.Ordinal));
        UserSessionState? stored = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(UISessionSecret.ToSessionId(written[(SessionCookie.Length + 1)..].Split(';')[0]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(stored?.IsAuthenticated);
    }

    private Task StartAsync()
        => StartAsync<EdgeUIStartup>();

    /// <summary>Starts the application, its clock <paramref name="time"/> and the application's own <paramref name="services"/> after the startup's.</summary>
    private async Task StartAsync<TStartup>(TimeProvider? time = null, Action<IServiceCollection>? services = null)
        where TStartup : UIStartupBase, new()
    {
        _app = WebTestHostStart.Build<EdgeWebStartup<TStartup>, TStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" },
            beforeStartup: collection =>
            {
                if (time is not null)
                    _ = collection.AddSingleton(time);
            },
            services: collection =>
            {
                services?.Invoke(collection);

                _ = collection.AddSingleton<EdgeProbe>();
            }
        );
        await WebTestHostStart.StartAsync(_app).ConfigureAwait(true);
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string? secret, string? userAgent = null, string? acceptLanguage = null, bool https = false, string? cookieName = null)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, https ? new Uri(new Uri("https://localhost/"), path) : new Uri(path, UriKind.Relative));

        if (secret is not null)
            request.Headers.Add("Cookie", $"{cookieName ?? SessionCookie}={secret}");

        if (userAgent is not null)
            _ = request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        if (acceptLanguage is not null)
            _ = request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The secret the response writes to the session cookie, or null where it writes none.</summary>
    private string? ReadSetCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies))
            return null;

        var prefix = $"{SessionCookie}=";
        var cookie = cookies.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));

        return cookie?[prefix.Length..].Split(';')[0];
    }

    private async Task<HubConnection> ConnectAsync()
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, SessionSecret);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static async Task<JsonElement> AttachAsync(HubConnection connection, string route, string? timeZone)
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = $"tab-{Guid.NewGuid():N}", Route = route, TimeZone = timeZone }, CancellationToken.None).ConfigureAwait(true);

    /// <summary>The id of an event a page's metadata names, in the order it names them — the sign-in page's buttons.</summary>
    private async Task<int> ReadEventIdAsync(string path, int index = 0)
    {
        using HttpResponseMessage response = await SendAsync(path, SessionSecret).ConfigureAwait(true);
        var html = await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(true);
        Match external = MetadataRefPattern().Match(html);

        if (external.Success)
        {
            using HttpResponseMessage metadataResponse = await SendAsync(external.Groups[1].Value, SessionSecret).ConfigureAwait(true);
            var json = await metadataResponse.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(true);
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("e")[index][0].GetInt32();
        }

        return int.Parse(EventIdPattern().Matches(html)[index].Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("data-ui-metadata-ref=\"([^\"]+)\"")]
    private static partial Regex MetadataRefPattern();

    [GeneratedRegex("\"eventId\":(\\d+)")]
    private static partial Regex EventIdPattern();

    /// <summary>The token of the first sign-in key the connection is pushed.</summary>
    private static Task<string> ReceiveSessionKeyAsync(HubConnection connection)
    {
        TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = connection.On<JsonElement, JsonElement>("ui.commandResult", (result, runtime) =>
        {
            foreach (JsonElement effect in result.GetProperty("command").GetProperty("effects").EnumerateArray())
            {
                if (effect.GetProperty("kind").GetString() == "SessionKey")
                    _ = received.TrySetResult(effect.GetProperty("token").GetString()!);
            }
        });

        return received.Task.WaitAsync(PushWait);
    }

    /// <summary>The token of the first staged value pushed to the connection, where the sign-in's changes went out by the flush.</summary>
    private static Task<string> ReceiveValueTokenAsync(HubConnection connection)
    {
        TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = connection.On<JsonElement, JsonElement>("ui.changes", (changes, runtime) =>
        {
            if (ReadValueToken(changes) is { } token)
                _ = received.TrySetResult(token);
        });

        return received.Task.WaitAsync(PushWait);
    }

    /// <summary>The token of the first staged value a change set names, or none.</summary>
    private static string? ReadValueToken(JsonElement changes)
    {
        if (!changes.TryGetProperty("updates", out JsonElement updates))
            return null;

        foreach (JsonElement update in updates.EnumerateArray())
        {
            if (update.TryGetProperty("valueToken", out JsonElement token) && token.GetString() is { } value)
                return value;
        }

        return null;
    }

    /// <summary>Reads a staged value as the page does, for its connection, under the session cookie given.</summary>
    private async Task<HttpResponseMessage> ReadStagedValueAsync(string token, string instance, string secret)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri($"/_ne/values/{Uri.EscapeDataString(token)}?instance={Uri.EscapeDataString(instance)}", UriKind.Relative));

        request.Headers.Add("Cookie", $"{SessionCookie}={secret}");

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>
    /// Trades a token as the page does — the browser saying where the request comes from, the page's session cookie with it — or with
    /// the body and type given.
    /// </summary>
    private async Task<HttpResponseMessage> TradeAsync(string token, string? fetchSite, string? secret = SessionSecret, string? origin = null, string contentType = "application/json", string? body = null)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/_ne/session/key", UriKind.Relative))
        {
            Content = new StringContent(body ?? JsonSerializer.Serialize(new { token }), Encoding.UTF8, contentType)
        };

        if (fetchSite is not null)
            _ = request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);

        if (origin is not null)
            _ = request.Headers.TryAddWithoutValidation("Origin", origin);

        if (secret is not null)
            request.Headers.Add("Cookie", $"{SessionCookie}={secret}");

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>What the pages and the filter saw, and the work another tab lands once a load has resolved its session.</summary>
    internal sealed class EdgeProbe
    {
        public Func<Task>? AfterOpen { get; set; }

        public List<UIConnectionInfo> Connections { get; } = [];

        public List<UIConnectionInfo> Filtered { get; } = [];

        public DateTime? NoonOnTheReadersClock { get; set; }
    }

    private class EdgeUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["nl"] = new Dictionary<string, string> { ["page.title"] = "Pagina" }
            });

            _ = application.AddViewFilter<EdgeFilter>();
            _ = application.Route<EdgePlainView>("/page");
            _ = application.Route<EdgePlainView, EdgeController>("/navigated");
            _ = application.Route<EdgeSignInView, EdgeSignInController>("/sign-in");
        }
    }

    /// <summary>The same application, its cookie kept thirty days from the last page load.</summary>
    private sealed class LifetimeUIStartup : EdgeUIStartup
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            base.ConfigureApplication(application);

            _ = application.ConfigureSessions(static options => options.ClientKeyLifetime = TimeSpan.FromDays(30));
        }
    }

    private sealed class EdgeWebStartup<TStartup> : WebStartupBase<TStartup>
        where TStartup : UIStartupBase, new()
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddStandardRenderers();
            _ = services.AddSingleton<EdgeFilter>();
        }
    }

    /// <summary>Records the connection of every resolution of the controller's page, and lands another tab's work after a page load's.</summary>
    private sealed class EdgeFilter(EdgeProbe probe) : IUIViewFilter
    {
        public async Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
        {
            await next().ConfigureAwait(false);

            if (context.Route.ControllerType is not null)
                probe.Filtered.Add(context.Connection);

            if (context.Phase == UIViewRequestPhase.Open && probe.AfterOpen is { } meanwhile)
                await meanwhile().ConfigureAwait(false);
        }
    }

    private sealed class EdgePlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.edge.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Edge"));
    }

    private sealed class EdgeSignInView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.edge.sign-in";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ButtonComponent().OnClick(nameof(EdgeSignInController.SignIn)))
                .AddChild(new ButtonComponent().OnClick(nameof(EdgeSignInController.SignInWithNote)))
                .AddChild(new TextComponent().BindTitle(nameof(EdgeSignInController.Note)));
    }

    /// <summary>Signs its session in from a press, or from the navigation of the page load that builds it (<c>?signIn</c>).</summary>
    private sealed partial class EdgeSignInController : UIControllerBase
    {
        /// <summary>A note past the hub's inline size, which goes beside it staged.</summary>
        public static readonly string LargeNote = new('n', WebOutgoingValues.LargeValueBytes + 16);

        [RecursiveMember]
        public partial string? Note { get; set; }

        [UICommand]
        public Task SignIn(CancellationToken cancellationToken)
            => Context.SignInAsync("ann", cancellationToken: cancellationToken).AsTask();

        /// <summary>Signs in, and answers with a note too large for the hub.</summary>
        [UICommand]
        public async Task SignInWithNote(CancellationToken cancellationToken)
        {
            await SignIn(cancellationToken).ConfigureAwait(false);

            Note = LargeNote;
        }

        protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
            => navigation.TryGetParameter("signIn", out _) ? SignIn(cancellationToken) : Task.CompletedTask;
    }

    /// <summary>An application's own <see cref="IUISessions"/>, passing every call to the host's.</summary>
    private sealed class DecoratedSessions(IUISessions inner) : IUISessions
    {
        public Task EndSessionAsync(string sessionId, UIHandle? except = null, CancellationToken cancellationToken = default)
            => inner.EndSessionAsync(sessionId, except, cancellationToken);

        public Task<int> EndUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
            => inner.EndUserSessionsAsync(userId, cancellationToken);

        public Task<int> UpdateUserSessionsAsync(string userId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
            => inner.UpdateUserSessionsAsync(userId, update, cancellationToken);
    }

    /// <summary>A clock that stands still until a test moves it.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow()
            => _now;

        public void Advance(TimeSpan by)
            => _now += by;
    }

    private sealed class EdgeController(EdgeProbe probe) : UIControllerBase
    {
        protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            probe.Connections.Add(Context.Connection);
            probe.NoonOnTheReadersClock = Context.ToLocalTime(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc));

            return Task.CompletedTask;
        }
    }
}
