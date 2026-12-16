using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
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
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// An attach that finds a runtime built since the page attached — the one it held evicted, ended or lost to a restart — is answered
/// <c>fresh</c>, carrying nothing, so the page reloads rather than takes a new runtime's snapshot over what it shows; a page's first
/// attach, the render's own or a second tab's, never is.
/// </summary>
public sealed partial class WebAttachFreshTests : IAsyncDisposable
{
    private const string Reader = "fresh-reader";
    private const string Other = "fresh-other";

    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private string SessionCookie => WebTestHostStart.SessionCookieName(App);

    [Fact]
    public async Task AReconnectThatFindsTheRuntimeItHeldIsNotFresh()
    {
        await StartAsync<PerWindowStartup>();

        HubConnection first = await ConnectAsync(Reader);
        var held = ReadRuntime(await AttachAsync(first, "tab-1", runtime: null));

        await DropAsync(first);

        JsonElement reconnected = await AttachAsync(await ConnectAsync(Reader), "tab-1", held);

        Assert.False(ReadsFresh(reconnected));
        Assert.Equal(held, ReadRuntime(reconnected));
    }

    [Fact]
    public async Task AReconnectWhoseRuntimeWasEvictedIsAnsweredFreshAndSentNothing()
    {
        await StartAsync<PerWindowStartup>();

        HubConnection first = await ConnectAsync(Reader);
        var held = ReadRuntime(await AttachAsync(first, "tab-1", runtime: null));

        await DropAsync(first);
        await EvictAsync();

        (_, JsonElement reconnected) = await AttachEventuallyAsync(Reader, "tab-1", held);

        Assert.True(ReadsFresh(reconnected));
        Assert.False(ReadsReload(reconnected));
        Assert.Equal(0, reconnected.GetProperty("initialChanges").TryGetProperty("updates", out JsonElement updates) ? updates.GetArrayLength() : 0);
    }

    /// <summary>The ordinary page load: the render prepares the runtime, and the page's first attach claims it from the sequence it painted.</summary>
    [Fact]
    public async Task ThePageWhoseRenderPreparedItsRuntimeIsNeverFresh()
    {
        await StartAsync<PerWindowStartup>();

        JsonElement hydration = await RenderAsync(Reader);
        var pageId = hydration.GetProperty("pageId").GetString();

        Assert.NotNull(pageId);

        HubConnection connection = await ConnectAsync(Reader);
        JsonElement attached = await connection.InvokeAsync<JsonElement>("AttachAsync", new
        {
            ClientWindowId = "tab-1",
            Route = "/fresh",
            PageId = pageId,
            View = hydration.GetProperty("view").GetString(),
            Since = hydration.GetProperty("sequence").GetInt64()
        }, CancellationToken.None);
        var held = ReadRuntime(attached);

        Assert.False(ReadsFresh(attached));

        await DropAsync(connection);

        JsonElement reconnected = await AttachAsync(await ConnectAsync(Reader), "tab-1", held);

        Assert.False(ReadsFresh(reconnected));
        Assert.Equal(held, ReadRuntime(reconnected));
    }

    /// <summary>
    /// Under <c>PerClient</c> a second tab's first attach shares the first tab's runtime and is not fresh; once that runtime is gone,
    /// the tab that reconnects first builds the next one, and the other is fresh as well though its own attach built nothing.
    /// </summary>
    [Fact]
    public async Task UnderPerClientEveryTabThatHeldAGoneRuntimeIsFreshAndASecondTabNeverIs()
    {
        await StartAsync<PerClientStartup>();

        HubConnection firstTab = await ConnectAsync(Reader);
        HubConnection secondTab = await ConnectAsync(Reader);
        var held = ReadRuntime(await AttachAsync(firstTab, "tab-1", runtime: null));
        JsonElement second = await AttachAsync(secondTab, "tab-2", runtime: null);

        Assert.False(ReadsFresh(second));
        Assert.Equal(held, ReadRuntime(second));

        await DropAsync(firstTab);
        await DropAsync(secondTab);
        await EvictAsync();

        Assert.True(ReadsFresh((await AttachEventuallyAsync(Reader, "tab-1", held)).Result));
        Assert.True(ReadsFresh(await AttachAsync(await ConnectAsync(Reader), "tab-2", held)));
    }

    [Fact]
    public async Task AFreshReconnectLeavesNoOrphanRuntimeToBlockTheReloadsPreparedRuntime()
    {
        await StartAsync<PerWindowStartup>();

        HubConnection tabOne = await ConnectAsync(Reader);
        var heldOne = ReadRuntime(await AttachAsync(tabOne, "tab-1", runtime: null));

        await DropAsync(tabOne);
        await EvictAsync();

        (HubConnection reconnecting, JsonElement freshReconnect) = await AttachEventuallyAsync(Reader, "tab-1", heldOne);
        Assert.True(ReadsFresh(freshReconnect));

        // While the reconnecting socket is still open (before reload closes it), no adopted runtime was planted in the store,
        // so the reload prepares an SSR runtime under pageId (instead of matching an orphan via TryGetSingle) and rekeys it to tab-1.
        JsonElement reloadHydration = await RenderAsync(Reader);
        Assert.True(reloadHydration.TryGetProperty("pageId", out JsonElement pageIdElement));
        var pageId = pageIdElement.GetString();
        Assert.NotNull(pageId);

        await DropAsync(reconnecting);

        HubConnection reloadedTabOne = await ConnectAsync(Reader);
        JsonElement attachedAfterReload = await reloadedTabOne.InvokeAsync<JsonElement>("AttachAsync", new
        {
            ClientWindowId = "tab-1",
            Route = "/fresh",
            PageId = pageId,
            View = reloadHydration.GetProperty("view").GetString(),
            Since = reloadHydration.GetProperty("sequence").GetInt64()
        }, CancellationToken.None);

        Assert.False(ReadsFresh(attachedAfterReload));
        Assert.False(ReadsReload(attachedAfterReload));
        Assert.Empty(attachedAfterReload.GetProperty("initialChanges").TryGetProperty("updates", out JsonElement updates) ? updates.EnumerateArray() : []);
    }

    private static bool ReadsFresh(JsonElement result)
        => result.TryGetProperty("fresh", out JsonElement fresh) && fresh.GetBoolean();

    private static bool ReadsReload(JsonElement result)
        => result.TryGetProperty("reload", out JsonElement reload) && reload.GetBoolean();

    private static string ReadRuntime(JsonElement result)
        => result.GetProperty("runtime").GetString() ?? throw new InvalidOperationException("The attach named no runtime.");

    private async Task StartAsync<TStartup>()
        where TStartup : UIStartupBase, new()
    {
        _app = WebTestHostStart.Build<FreshWebStartup<TStartup>, TStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" }
        );

        await WebTestHostStart.StartAsync(_app, Reader).ConfigureAwait(true);
        await WebTestHostStart.SeedSessionAsync(_app, Other).ConfigureAwait(true);
    }

    /// <summary>
    /// Takes the reader's runtime away as the process cap does: another session's page needs the one runtime the process may hold, and
    /// gets it once the reader's has no page left on it.
    /// </summary>
    private async Task EvictAsync()
    {
        (HubConnection other, _) = await AttachEventuallyAsync(Other, "tab-other", runtime: null).ConfigureAwait(true);

        // Its runtime has no page left either, so the reader's next one takes its place in turn.
        await DropAsync(other).ConfigureAwait(true);
    }

    /// <summary>
    /// An attach that went through: a closed page is heard a moment after it closes, and until then its runtime is still attached, so
    /// the cap refuses a new one.
    /// </summary>
    private async Task<(HubConnection Connection, JsonElement Result)> AttachEventuallyAsync(string secret, string clientWindowId, string? runtime)
    {
        for (var attempt = 0; ; attempt++)
        {
            HubConnection connection = await ConnectAsync(secret).ConfigureAwait(true);

            try
            {
                return (connection, await AttachAsync(connection, clientWindowId, runtime).ConfigureAwait(true));
            }
            catch (HubException) when (attempt < 200)
            {
                await DropAsync(connection).ConfigureAwait(true);
                await Task.Delay(25, TestContext.Current.CancellationToken).ConfigureAwait(true);
            }
        }
    }

    private async Task<JsonElement> RenderAsync(string secret)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri("/fresh", UriKind.Relative));

        request.Headers.Add("Cookie", $"{SessionCookie}={secret}");

        using HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
        Match match = HydrationRegex().Match(await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(true));

        Assert.True(match.Success, "The page carries no hydration block.");

        return JsonElement.Parse(match.Groups["json"].Value);
    }

    private async Task<HubConnection> ConnectAsync(string secret)
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, secret);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static async Task DropAsync(HubConnection connection)
        => await connection.StopAsync(CancellationToken.None).ConfigureAwait(true);

    private static async Task<JsonElement> AttachAsync(HubConnection connection, string clientWindowId, string? runtime)
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = clientWindowId, Route = "/fresh", Runtime = runtime }, CancellationToken.None).ConfigureAwait(true);

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    [GeneratedRegex("<script type=\"application/json\" data-ui-hydration>(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex HydrationRegex();

    /// <summary>One runtime in the whole process, so a second session's page takes the reader's away.</summary>
    private abstract class FreshUIStartup : UIStartupBase
    {
        protected abstract UIRuntimeLifetime Lifetime { get; }

        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application
                .Route<FreshView, FreshController>("/fresh")
                .ConfigurePersistence(options =>
                {
                    options.Lifetime = Lifetime;
                    options.MaxRuntimesTotal = 1;
                });
    }

    private sealed class PerWindowStartup : FreshUIStartup
    {
        protected override UIRuntimeLifetime Lifetime => UIRuntimeLifetime.PerWindow;
    }

    private sealed class PerClientStartup : FreshUIStartup
    {
        protected override UIRuntimeLifetime Lifetime => UIRuntimeLifetime.PerClient;
    }

    private sealed class FreshWebStartup<TStartup> : WebStartupBase<TStartup>
        where TStartup : UIStartupBase, new()
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class FreshView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fresh.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Fresh"));
    }

    private sealed class FreshController : UIControllerBase
    {
    }
}
