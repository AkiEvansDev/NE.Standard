using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// What one socket can make the server do: an attach presenting no session the store holds is answered with a reload rather than
/// a session nobody can present, a connection attaches to one page, and its calls are held to a budget.
/// </summary>
public sealed partial class WebHubBoundsTests : IAsyncDisposable
{
    private const string SessionSecret = "bounds-session";
    private const string LargeRoute = "/large";

    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private string SessionCookie => WebTestHostStart.SessionCookieName(App);

    [Fact]
    public async Task AnAttachWithNoCookieIsAnsweredWithReloadAndBuildsNothing()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync(secret: null);

        for (var i = 0; i < 3; i++)
            Assert.True(ReadsReload(await AttachAsync(connection, $"tab-{i}")));

        Assert.Equal(0, App.Services.GetRequiredService<BoundsProbe>().ControllersBuilt);
    }

    /// <summary>
    /// The page a restart left with a cookie naming no session: its attach asks for a reload, the reload's render writes a new key,
    /// and the attach under it goes through — so the page reloads once, not in a loop.
    /// </summary>
    [Fact]
    public async Task AnAttachWhoseSessionIsGoneReloadsOnceAndThePageAttachesUnderTheKeyItsRenderWrote()
    {
        await StartAsync();

        const string Gone = "restarted-away";

        Assert.True(ReadsReload(await AttachAsync(await ConnectAsync(Gone), "tab-1")));

        using HttpResponseMessage reloaded = await SendAsync("/navigated", Gone);
        var written = ReadSetCookie(reloaded);

        Assert.NotNull(written);
        Assert.NotEqual(Gone, written);
        Assert.False(ReadsReload(await AttachAsync(await ConnectAsync(written), "tab-1")));
        Assert.True(App.Services.GetRequiredService<BoundsProbe>().ControllersBuilt > 0);
    }

    [Fact]
    public async Task AConnectionAttachedToOnePageIsRefusedAnotherAndMayAttachToItsOwnAgain()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        HubConnection connection = await ConnectAsync(SessionSecret);

        Assert.False(ReadsReload(await AttachAsync(connection, "tab-1")));

        _ = await Assert.ThrowsAsync<HubException>(() => AttachAsync(connection, "tab-2"));

        // What a full resync or a lost staged value does: the same tab, the same page, on the same connection.
        Assert.False(ReadsReload(await AttachAsync(connection, "tab-1")));
        Assert.Equal(1, App.Services.GetRequiredService<BoundsProbe>().ControllersBuilt);
    }

    /// <summary>
    /// A resync loop on one socket: each full attach stages the page's large value again, and lets go of the one its last attach
    /// staged, so the connection holds one snapshot's values however often it attaches, and none once it closes.
    /// </summary>
    [Fact]
    public async Task ReattachesOfOneConnectionHoldOneSnapshotsStagedValues()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        HubConnection connection = await ConnectAsync(SessionSecret);
        WebValueStagingStore store = App.Services.GetRequiredService<WebValueStagingStore>();

        for (var i = 0; i < 10; i++)
            Assert.Contains("valueToken", (await AttachAsync(connection, "tab-1", LargeRoute)).GetRawText(), StringComparison.Ordinal);

        Assert.Equal(1, store.Count);

        await connection.StopAsync(CancellationToken.None);

        Stopwatch waited = Stopwatch.StartNew();

        while (store.Count != 0)
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), "The closed connection's staged value was never let go.");

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task CallsPastTheConnectionsBudgetFailAloneAndGoOnOnceItRefills()
    {
        ManualTime time = new();

        await StartAsync(services =>
        {
            _ = services.AddSingleton<TimeProvider>(time);
            _ = services.Configure<UIHubOptions>(static options =>
            {
                options.MaxCallsPerSecond = 1;
                options.MaxCallBurst = 3;
            });
        });

        HubConnection connection = await ConnectAsync(secret: null);

        for (var i = 0; i < 3; i++)
            await SetThemeAsync(connection);

        HubException limited = await Assert.ThrowsAsync<HubException>(() => SetThemeAsync(connection));

        Assert.Contains("Too many calls", limited.Message, StringComparison.Ordinal);

        // Another connection has its own budget, and this one goes on as the budget refills.
        await SetThemeAsync(await ConnectAsync(secret: null));

        time.Advance(TimeSpan.FromSeconds(1));
        await SetThemeAsync(connection);

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task NavigationParametersPastClientValueLimitsAreRefusedAtHub()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, SessionSecret);

        HubConnection connection = await ConnectAsync(SessionSecret);
        Dictionary<string, object?> wide = Enumerable.Range(0, 80).ToDictionary(static i => $"p{i}", static i => (object?)i);
        Dictionary<string, object?> nested = new() { ["items"] = Enumerable.Range(0, 80).Cast<object?>().ToArray() };

        _ = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = "tab-1", Route = "/navigated", Parameters = wide }, CancellationToken.None)
        );
        _ = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = "tab-1", Route = "/navigated", Parameters = nested }, CancellationToken.None)
        );
    }

    [Fact]
    public async Task SessionHandoverKeysPerSessionAreCappedAtNewestEight()
    {
        await StartAsync();

        WebSessionKeys keys = App.Services.GetRequiredService<WebSessionKeys>();
        UISessionSecret[] secrets = new UISessionSecret[10];
        var issued = new string[10];

        for (var i = 0; i < issued.Length; i++)
        {
            secrets[i] = UISessionSecret.New();
            issued[i] = keys.Issue(secrets[i], "bound-session");
        }

        UISessionSecret otherSecret = UISessionSecret.New();
        var other = keys.Issue(otherSecret, "other-session");

        Assert.Null(keys.Redeem(issued[0], "bound-session"));
        Assert.Null(keys.Redeem(issued[1], "bound-session"));

        for (var i = 2; i < issued.Length; i++)
            Assert.Equal(secrets[i].Value, keys.Redeem(issued[i], "bound-session"));

        Assert.Equal(otherSecret.Value, keys.Redeem(other, "other-session"));
    }

    private static Task SetThemeAsync(HubConnection connection)
        => connection.InvokeAsync("SetThemeAsync", new { Theme = "light" }, CancellationToken.None);

    private static bool ReadsReload(JsonElement result)
        => result.TryGetProperty("reload", out JsonElement reload) && reload.GetBoolean();

    private async Task StartAsync(Action<IServiceCollection>? configureServices = null)
    {
        _app = WebTestHostStart.Build<BoundsWebStartup, BoundsUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" },
            beforeStartup: collection =>
            {
                _ = collection.AddSingleton<BoundsProbe>();

                // Ahead of the framework's own registrations, which only add what is missing.
                configureServices?.Invoke(collection);
            }
        );
        await WebTestHostStart.StartAsync(_app).ConfigureAwait(true);
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string? secret)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(path, UriKind.Relative));

        if (secret is not null)
            request.Headers.Add("Cookie", $"{SessionCookie}={secret}");

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    private string? ReadSetCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies))
            return null;

        var prefix = $"{SessionCookie}=";
        var cookie = cookies.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));

        return cookie?[prefix.Length..].Split(';')[0];
    }

    private async Task<HubConnection> ConnectAsync(string? secret)
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, secret);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static async Task<JsonElement> AttachAsync(HubConnection connection, string clientWindowId, string route = "/navigated")
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = clientWindowId, Route = route }, CancellationToken.None).ConfigureAwait(true);

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>A clock that stands still until a test moves it.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private long _ticks = TimeSpan.TicksPerDay;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
            => Interlocked.Read(ref _ticks);

        public void Advance(TimeSpan by)
            => Interlocked.Add(ref _ticks, by.Ticks);
    }

    /// <summary>How many controllers the host built: a runtime nobody can reach again is one built for nothing.</summary>
    internal sealed class BoundsProbe
    {
        private int _controllersBuilt;

        public int ControllersBuilt => Volatile.Read(ref _controllersBuilt);

        public void ControllerBuilt()
            => Interlocked.Increment(ref _controllersBuilt);
    }

    private sealed class BoundsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.ConfigureSecurity(static security => security.MaxClientValueElements = 64);
            _ = application.Route<BoundsView, BoundsController>("/navigated");
            _ = application.Route<LargeView, LargeController>(LargeRoute);
        }
    }

    private sealed class BoundsWebStartup : WebStartupBase<BoundsUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class BoundsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.bounds.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Bounds"));
    }

    /// <summary>A page whose one value is past the hub's threshold, so every attach's snapshot stages it.</summary>
    private sealed class LargeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.bounds.large";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(LargeController.Document)));
    }

    private sealed partial class LargeController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Document { get; set; }

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            Document = new string('x', 100 * 1024);

            return Task.CompletedTask;
        }
    }

    private sealed class BoundsController : UIControllerBase
    {
        public BoundsController(BoundsProbe probe)
        {
            ArgumentNullException.ThrowIfNull(probe);

            probe.ControllerBuilt();
        }
    }
}
