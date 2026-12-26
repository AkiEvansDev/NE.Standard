using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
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
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// <c>IdentitySource.Claims</c> behind the stock cookie handler: the principal the host signs in is the session's identity at the
/// page render and at the hub attach, a principal gone or changed reaches the next request, a host's sign-out ends the session its open
/// pages act under, and the default source ignores it.
/// </summary>
public sealed partial class WebClaimsIdentityTests : IAsyncDisposable
{
    private const string SignInPath = "/account/sign-in";
    private const string SignOutPath = "/account/sign-out";
    private const string EndSessionPath = "/account/end-session";
    private const string AdminText = "admin-area";
    private const string SignInText = "sign-in-page";
    private const string ForbiddenText = "forbidden-page";
    private const string Anonymous = "anonymous";

    private static readonly Uri BaseAddress = new("http://localhost/");

    private readonly TempDirectory _folder = new("ne.test.claims-identity");
    private readonly CookieContainer _cookies = new();
    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private string SessionCookie => WebTestHostStart.SessionCookieName(App);

    [Fact]
    public async Task APageRenderSeesTheSignedInUser()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin", "member");

        var html = await GetPageAsync("/whoami");

        Assert.Contains(Describe("alice", "admin", "member"), html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoleRestrictedPageIsServedToTheRole()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin");

        var html = await GetPageAsync("/admin");

        Assert.Contains(AdminText, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoleRestrictedPageIsForbiddenWithoutTheRole()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("bob", "member");

        var html = await GetPageAsync("/admin");

        Assert.Contains(ForbiddenText, html, StringComparison.Ordinal);
        Assert.DoesNotContain(AdminText, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoleRestrictedPageSendsAnAnonymousReaderToSignIn()
    {
        await StartAsync<ClaimsUIStartup>();

        var html = await GetPageAsync("/admin");

        Assert.Contains(SignInText, html, StringComparison.Ordinal);
        Assert.DoesNotContain(AdminText, html, StringComparison.Ordinal);
    }

    /// <summary>The attach resolves the session from the hub's own request, so the runtime and the store both hold the principal.</summary>
    [Fact]
    public async Task TheHubAttachCarriesTheSameIdentity()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin", "member");
        _ = await GetPageAsync("/whoami");

        IUserSessionContext attached = await AttachAsync("/whoami");

        Assert.Equal(ReadSessionId(), attached.SessionId);
        Assert.True(attached.IsAuthenticated);
        Assert.Equal("alice", attached.UserId);
        Assert.Equal(["admin", "member"], attached.Roles.Order(StringComparer.Ordinal));

        UserSessionState? stored = await ReadStoredSessionAsync(attached.SessionId);

        Assert.True(stored?.IsAuthenticated);
        Assert.Equal("alice", stored?.UserId);
    }

    /// <summary>The principal's absence signs the session out — in the store the command check reads, not only on the page.</summary>
    [Fact]
    public async Task SigningOutSignsTheSessionOut()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin");
        _ = await GetPageAsync("/whoami");

        var sessionId = ReadSessionId();

        await SignOutAsync();

        var html = await GetPageAsync("/whoami");
        UserSessionState? stored = await ReadStoredSessionAsync(ReadSessionId());

        Assert.Contains(Anonymous, html, StringComparison.Ordinal);
        Assert.Null(await ReadStoredSessionAsync(sessionId));
        Assert.NotNull(stored);
        Assert.False(stored.IsAuthenticated);
        Assert.Null(stored.UserId);
        Assert.Empty(stored.Roles);

        IUserSessionContext attached = await AttachAsync("/whoami");

        Assert.False(attached.IsAuthenticated);
        Assert.Contains(SignInText, await GetPageAsync("/admin"), StringComparison.Ordinal);
    }

    /// <summary>
    /// The side endpoints read the request's principal as a render does: a host's sign-out holds there at once, with the old cookie
    /// and the store still naming the user.
    /// </summary>
    [Fact]
    public async Task AHostsSignOutHoldsAtTheContentEndpointAtOnce()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin");
        _ = await GetPageAsync("/whoami");

        Assert.Equal(Describe("alice", "admin"), await GetContentAsync());

        await SignOutAsync();

        Assert.Equal(Anonymous, await GetContentAsync());
        Assert.True((await ReadStoredSessionAsync(ReadSessionId()))?.IsAuthenticated);
    }

    /// <summary>Under an authenticated default policy the signed-out request is refused outright, a value as any side request.</summary>
    [Fact]
    public async Task UnderAnAuthenticatedPolicyAHostsSignOutRefusesAValue()
    {
        await StartAsync<ClaimsAuthenticatedUIStartup>();
        await SignInAsync("alice", "admin");
        _ = await GetPageAsync("/whoami");

        using (HttpResponseMessage staged = await StageValueAsync())
            Assert.Equal(HttpStatusCode.OK, staged.StatusCode);

        await SignOutAsync();

        using HttpResponseMessage refused = await StageValueAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    /// <summary>The page that first sees the principal issues a new id, so an id held while anonymous never carries the identity.</summary>
    [Fact]
    public async Task TheFirstSignedInPageRotatesTheSessionId()
    {
        await StartAsync<ClaimsUIStartup>();
        _ = await GetPageAsync("/whoami");

        var anonymousId = ReadSessionId();

        await SignInAsync("alice", "admin");

        var html = await GetPageAsync("/whoami");
        var signedInId = ReadSessionId();
        UserSessionState? stored = await ReadStoredSessionAsync(signedInId);

        Assert.Contains(Describe("alice", "admin"), html, StringComparison.Ordinal);
        Assert.NotEqual(anonymousId, signedInId);
        Assert.Null(await ReadStoredSessionAsync(anonymousId));
        Assert.True(stored?.IsAuthenticated);
        Assert.False(stored?.PendingIdRotation);
    }

    /// <summary>
    /// A host's sign-out ends the UI session too, through <c>EndUISessionAsync</c>: a page's connection keeps the principal it connected
    /// with and a command is checked against the store, so without it an open page goes on acting as the user who signed out.
    /// </summary>
    [Fact]
    public async Task AHostsSignOutEndsTheSessionItsOpenPagesActUnder()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin");

        var html = await GetPageAsync("/whoami");
        var sessionId = ReadSessionId();
        HubConnection connection = await ConnectAttachedAsync("/whoami");
        JsonElement before = await PingAsync(connection, html);

        using (HttpResponseMessage ended = await SendAsync(HttpMethod.Post, EndSessionPath))
            Assert.Equal(HttpStatusCode.OK, ended.StatusCode);

        Assert.True(before.GetProperty("command").GetProperty("success").GetBoolean());
        _ = await Assert.ThrowsAsync<HubException>(() => PingAsync(connection, html));
        Assert.Null(await ReadStoredSessionAsync(sessionId));
    }

    /// <summary>Roles are read from the principal on every request, so one taken away in the provider is gone on the next.</summary>
    [Fact]
    public async Task ARoleTakenAwayByTheProviderIsGoneOnTheNextRequest()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin", "member");

        Assert.Contains(AdminText, await GetPageAsync("/admin"), StringComparison.Ordinal);

        await SignInAsync("alice", "member");

        Assert.Contains(ForbiddenText, await GetPageAsync("/admin"), StringComparison.Ordinal);
        Assert.Contains(Describe("alice", "member"), await GetPageAsync("/whoami"), StringComparison.Ordinal);
    }

    /// <summary>A session ended in the store does not sign out a reader whose principal is still authenticated: claims are the authority.</summary>
    [Fact]
    public async Task AnEndedSessionKeepsThePrincipalsIdentity()
    {
        await StartAsync<ClaimsUIStartup>();
        await SignInAsync("alice", "admin");
        _ = await GetPageAsync("/whoami");

        var sessionId = ReadSessionId();

        await App.Services.GetRequiredService<IUserSessionStore>().RemoveAsync(sessionId, TestContext.Current.CancellationToken);

        var html = await GetPageAsync("/whoami");

        Assert.Contains(Describe("alice", "admin"), html, StringComparison.Ordinal);
        Assert.NotEqual(sessionId, ReadSessionId());
    }

    /// <summary>Under the default source the application signs users in itself, so the host's principal signs nobody in.</summary>
    [Fact]
    public async Task UnderTheSessionSourceThePrincipalIsIgnored()
    {
        await StartAsync<SessionUIStartup>();
        await SignInAsync("alice", "admin");

        var html = await GetPageAsync("/whoami");

        Assert.Contains(Anonymous, html, StringComparison.Ordinal);
        Assert.Contains(SignInText, await GetPageAsync("/admin"), StringComparison.Ordinal);

        IUserSessionContext attached = await AttachAsync("/whoami");

        Assert.False(attached.IsAuthenticated);
        Assert.Null(attached.UserId);
    }

    /// <summary>
    /// With the framework's endpoints behind ASP.NET authorization the same cookie passes the host's gate and reaches the session;
    /// only a pipeline with authorization after routing can gate the endpoint at all.
    /// </summary>
    [Fact]
    public async Task TheHostsAuthorizationGateSeesTheSameCookie()
    {
        await StartAsync<ClaimsUIStartup>(requireAuthorization: true);

        using (HttpResponseMessage refused = await SendAsync(HttpMethod.Get, "/whoami"))
        {
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            Assert.Contains(CookieAuthenticationDefaults.LoginPath.Value!, refused.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        await SignInAsync("alice", "admin");

        Assert.Contains(Describe("alice", "admin"), await GetPageAsync("/whoami"), StringComparison.Ordinal);

        IUserSessionContext attached = await AttachAsync("/whoami");

        Assert.Equal("alice", attached.UserId);
    }

    /// <summary>
    /// A host as an application writes one: cookie authentication, then routing, authentication and authorization by hand ahead of
    /// the framework's map, so the endpoints the map adds run with <c>HttpContext.User</c> already set.
    /// </summary>
    private async Task StartAsync<TStartup>(bool requireAuthorization = false)
        where TStartup : UIStartupBase, new()
    {
        WebApplication app = WebTestHostStart.Build<TestWebStartup<TStartup>, TStartup>(
            services: collection =>
            {
                _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path);
                _ = collection.Configure<WebEndpointOptions>(options => options.RequireAuthorization = requireAuthorization);
                _ = collection.AddSingleton<AttachProbe>();
                _ = collection.AddSingleton<IUIContentProvider, WhoAmIContent>();

                _ = collection.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
                _ = collection.AddAuthorization();

                // Keys in memory: the default ring is written to the user's profile, which a test has no business leaving behind.
                _ = collection.AddDataProtection().UseEphemeralDataProtectionProvider();
            }
        );

        _app = app;

        // By hand after routing (Build routes): left to the host, both run ahead of it and authorization never sees an endpoint.
        _ = app.UseAuthentication();
        _ = app.UseAuthorization();

        _ = app.MapPost(SignInPath, static (string user, string? roles) => Results.SignIn(CreatePrincipal(user, roles), authenticationScheme: CookieAuthenticationDefaults.AuthenticationScheme));
        _ = app.MapPost(SignOutPath, static () => Results.SignOut(authenticationSchemes: [CookieAuthenticationDefaults.AuthenticationScheme]));
        _ = app.MapPost(EndSessionPath, static async (HttpContext http) =>
        {
            await http.EndUISessionAsync().ConfigureAwait(false);

            return Results.SignOut(authenticationSchemes: [CookieAuthenticationDefaults.AuthenticationScheme]);
        });

        await WebTestHostStart.StartAsync(app).ConfigureAwait(false);
    }

    private static ClaimsPrincipal CreatePrincipal(string user, string? roles)
    {
        ClaimsIdentity identity = new(CookieAuthenticationDefaults.AuthenticationScheme);

        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user));
        identity.AddClaim(new Claim(ClaimTypes.Name, user));

        foreach (var role in (roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries))
            identity.AddClaim(new Claim(ClaimTypes.Role, role));

        return new ClaimsPrincipal(identity);
    }

    private async Task SignInAsync(string user, params string[] roles)
    {
        var path = $"{SignInPath}?user={Uri.EscapeDataString(user)}&roles={Uri.EscapeDataString(string.Join(',', roles))}";

        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, path).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task SignOutAsync()
    {
        using HttpResponseMessage response = await SendAsync(HttpMethod.Post, SignOutPath).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<string> GetPageAsync(string route)
    {
        using HttpResponseMessage response = await SendAsync(HttpMethod.Get, route).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<string> GetContentAsync()
    {
        using HttpResponseMessage response = await SendAsync(HttpMethod.Get, "/_ne/content/whoami").ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private Task<HttpResponseMessage> StageValueAsync()
        => SendAsync(HttpMethod.Post, "/_ne/values", new StringContent("1", Encoding.UTF8, "application/json"));

    /// <summary>Sends a request as a browser would: with the cookies held, keeping whatever the response sets or clears.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(method, new Uri(path, UriKind.Relative)) { Content = content };

        var cookies = _cookies.GetCookieHeader(BaseAddress);

        if (cookies.Length > 0)
            request.Headers.Add("Cookie", cookies);

        HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None).ConfigureAwait(false);

        if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookies))
        {
            foreach (var setCookie in setCookies)
                _cookies.SetCookies(BaseAddress, setCookie);
        }

        return response;
    }

    /// <summary>Attaches a route over a real SignalR client and answers the session the attach gave the runtime.</summary>
    private async Task<IUserSessionContext> AttachAsync(string route)
    {
        _ = await ConnectAttachedAsync(route).ConfigureAwait(false);

        return App.Services.GetRequiredService<AttachProbe>().Session ?? throw new InvalidOperationException("The attach did not reach the controller.");
    }

    /// <summary>A real SignalR client attached to a route, carrying the cookies held.</summary>
    private async Task<HubConnection> ConnectAttachedAsync(string route)
    {
        TestServer server = App.GetTestServer();
        AttachProbe probe = App.Services.GetRequiredService<AttachProbe>();
        var cookies = _cookies.GetCookieHeader(BaseAddress);

        // Long polling: the test server has no WebSocket upgrade, and each poll carries the same cookies a browser's would.
        HubConnection connection = WebTestHostStart.CreateConnection(App, headers =>
        {
            if (cookies.Length > 0)
                headers["Cookie"] = cookies;
        });

        _connections.Add(connection);
        probe.Session = null;

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(false);

        JsonElement result = await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = $"tab-{Guid.NewGuid():N}", Route = route }, CancellationToken.None).ConfigureAwait(false);

        Assert.Equal(JsonValueKind.Object, result.ValueKind);

        return connection;
    }

    /// <summary>Presses the page's one button over its connection, its event id read off the page's metadata.</summary>
    private async Task<JsonElement> PingAsync(HubConnection connection, string html)
    {
        var eventId = await ReadEventIdAsync(html).ConfigureAwait(false);
        return await connection.InvokeAsync<JsonElement>("ProcessEventAsync", new { EventId = eventId }, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<int> ReadEventIdAsync(string html)
    {
        Match external = MetadataRefPattern().Match(html);

        if (external.Success)
        {
            using HttpClient client = App.GetTestClient();
            var json = await client.GetStringAsync(new Uri(external.Groups[1].Value, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("e")[0][0].GetInt32();
        }

        return int.Parse(EventIdPattern().Match(html).Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("data-ui-metadata-ref=\"([^\"]+)\"")]
    private static partial Regex MetadataRefPattern();

    [GeneratedRegex("\"eventId\":(\\d+)")]
    private static partial Regex EventIdPattern();

    /// <summary>The id of the session the cookie's secret opens.</summary>
    private string ReadSessionId()
        => UISessionSecret.ToSessionId(_cookies.GetCookies(BaseAddress)[SessionCookie]?.Value ?? throw new InvalidOperationException("No session cookie was issued."));

    private ValueTask<UserSessionState?> ReadStoredSessionAsync(string sessionId)
        => App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(sessionId, CancellationToken.None);

    private static string Describe(IUserSessionContext session)
        => session.IsAuthenticated ? Describe(session.UserId, [.. session.Roles.Order(StringComparer.Ordinal)]) : Anonymous;

    private static string Describe(string? user, params string[] roles)
        => $"user {user} roles {string.Join(',', roles)}";

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);

        _folder.Dispose();
    }

    /// <summary>The session the last attach handed the controller's runtime.</summary>
    internal sealed class AttachProbe
    {
        public IUserSessionContext? Session { get; set; }
    }

    /// <summary>Answers who the content endpoint was asked by.</summary>
    private sealed class WhoAmIContent : IUIContentProvider
    {
        public Task<UIContent?> ResolveAsync(UIContentRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            return Task.FromResult<UIContent?>(new UIContent
            {
                Content = new MemoryStream(Encoding.UTF8.GetBytes(Describe(request.Session))),
                ContentType = "text/plain"
            });
        }
    }

    private abstract class TestUIStartup : UIStartupBase
    {
        protected abstract UIIdentitySource IdentitySource { get; }

        protected virtual UIAuthorizationDefault DefaultPolicy => UIAuthorizationDefault.Anonymous;

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.ConfigureSecurity(security =>
            {
                security.IdentitySource = IdentitySource;
                security.DefaultPolicy = DefaultPolicy;
            });

            _ = application.Route<WhoAmIView, WhoAmIController>("/whoami");
            _ = application.Route<AdminView>("/admin");

            _ = application.SignInView<SignInView>("/sign-in");
            _ = application.ForbiddenView<ForbiddenView>("/forbidden");
        }
    }

    private sealed class ClaimsUIStartup : TestUIStartup
    {
        protected override UIIdentitySource IdentitySource => UIIdentitySource.Claims;
    }

    private sealed class ClaimsAuthenticatedUIStartup : TestUIStartup
    {
        protected override UIIdentitySource IdentitySource => UIIdentitySource.Claims;

        protected override UIAuthorizationDefault DefaultPolicy => UIAuthorizationDefault.Authenticated;
    }

    private sealed class SessionUIStartup : TestUIStartup
    {
        protected override UIIdentitySource IdentitySource => UIIdentitySource.Session;
    }

    private sealed class TestWebStartup<TStartup> : WebStartupBase<TStartup>
        where TStartup : UIStartupBase, new()
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class WhoAmIView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.claims-identity.whoami";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(WhoAmIController.Identity)))
                .AddChild(new ButtonComponent().OnClick(nameof(WhoAmIController.Ping)));
    }

    private sealed partial class WhoAmIController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Identity { get; set; }

        /// <summary>A press that does nothing but run: refused, it never does.</summary>
        [UICommand]
        public void Ping()
        {
        }

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            Identity = Describe(Context.Handle.Session);

            return Task.CompletedTask;
        }

        protected override Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            Context.Services.GetRequiredService<AttachProbe>().Session = Context.Handle.Session;

            return Task.CompletedTask;
        }
    }

    [UIAuthorize("admin")]
    private sealed class AdminView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.claims-identity.admin";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle(AdminText));
    }

    private sealed class SignInView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.claims-identity.sign-in";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle(SignInText));
    }

    private sealed class ForbiddenView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.claims-identity.forbidden";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle(ForbiddenText));
    }
}
