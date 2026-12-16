using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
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
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A page goes to another runtime of its route — its address differing in a parameter the route keys runtimes by — over the
/// connection it holds: the attach that says so leaves the held runtime and is answered with the other's whole state, never
/// <c>fresh</c>; an address of another route is loaded instead, and without the word an attach to another runtime is refused.
/// An address the reader may not see is never attached in place: a refusal loads the page, which shows what the server renders there.
/// </summary>
public sealed partial class WebRuntimeSwitchTests : IAsyncDisposable
{
    private const string Reader = "switch-reader";
    private const string OtherReader = "switch-other-reader";

    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private SwitchProbe Probe => App.Services.GetRequiredService<SwitchProbe>();

    [Fact]
    public async Task APageGoesToAnotherRuntimeOfItsRouteOverTheConnectionItHolds()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        JsonElement toBob = await AttachAsync(connection, "/chat", "bob", ann, switchRuntime: true);
        var bob = ReadRuntime(toBob);

        Assert.NotEqual(ann, bob);
        Assert.False(ReadsFlag(toBob, "fresh"));
        Assert.False(ReadsFlag(toBob, "reload"));
        Assert.Contains("chat:bob", toBob.GetRawText(), StringComparison.Ordinal);

        // Back: the runtime left is kept for its retention, as after a page load, and found again.
        JsonElement back = await AttachAsync(connection, "/chat", "ann", bob, switchRuntime: true);

        Assert.Equal(ann, ReadRuntime(back));
        Assert.False(ReadsFlag(back, "fresh"));
    }

    [Fact]
    public async Task WithoutTheWordAnAttachToAnotherRuntimeIsStillRefused()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        _ = await Assert.ThrowsAsync<HubException>(() => AttachAsync(connection, "/chat", "bob", ann, switchRuntime: false));
    }

    [Fact]
    public async Task AnAddressOfAnotherRouteIsLoadedAndTheHeldRuntimeStays()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        Assert.True(ReadsFlag(await AttachAsync(connection, "/other", "bob", ann, switchRuntime: true), "reload"));

        JsonElement again = await AttachAsync(connection, "/chat", "ann", ann, switchRuntime: false);

        Assert.Equal(ann, ReadRuntime(again));
        Assert.False(ReadsFlag(again, "fresh"));
    }

    [Fact]
    public async Task ACrossRouteSoftSwitchLeavesTheHeldRuntimeAndAttachesToTheFetchedRoute()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        JsonElement renderedOther = await RenderAsync("/other?with=bob");
        var pageId = renderedOther.GetProperty("pageId").GetString();
        JsonElement toOther = await AttachCrossRouteAsync(connection, "/other", "bob", pageId, ann);
        var otherRuntime = ReadRuntime(toOther);

        Assert.NotEqual(ann, otherRuntime);
        Assert.False(ReadsFlag(toOther, "reload"));
        Assert.False(ReadsFlag(toOther, "fresh"));
        await WaitForLeftAsync("ann");
        Assert.Contains("chat:bob", toOther.GetRawText(), StringComparison.Ordinal);

        // Navigating across to a controller-less route detaches cleanly while keeping the connection open for the next route.
        JsonElement toStatic = await AttachCrossRouteAsync(connection, "/sign-in", with: null, pageId: null, otherRuntime);

        Assert.False(ReadsFlag(toStatic, "reload"));
        await WaitForLeftAsync("bob");

        JsonElement backToAnn = await AttachCrossRouteAsync(connection, "/chat", "ann", pageId: null, runtime: null);

        Assert.Equal(ann, ReadRuntime(backToAnn));
        Assert.False(ReadsFlag(backToAnn, "reload"));
    }

    private async Task WaitForLeftAsync(string expected)
    {
        for (var attempt = 0; attempt < 50 && !Probe.Left.Contains(expected); attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Contains(expected, Probe.Left);
    }

    [Fact]
    public async Task AnAddressNamingTheHeldRuntimeAttachesToItAgain()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        Assert.Equal(ann, ReadRuntime(await AttachAsync(connection, "/chat", "ann", ann, switchRuntime: true)));
    }

    /// <summary>
    /// A switch the connection dropped under is attached again on the new connection, which holds no runtime to leave: the page
    /// presents the runtime it held, and still takes the other's state rather than reloading as a page whose runtime is gone would.
    /// </summary>
    [Fact]
    public async Task ASwitchOnAConnectionThatHoldsNothingYetAttachesWithoutAReload()
    {
        await StartAsync();

        var ann = ReadRuntime(await AttachAsync(await ConnectAsync(), "/chat", "ann", runtime: null, switchRuntime: false));

        JsonElement reconnected = await AttachAsync(await ConnectAsync(), "/chat", "bob", ann, switchRuntime: true);

        Assert.False(ReadsFlag(reconnected, "fresh"));
        Assert.NotEqual(ann, ReadRuntime(reconnected));
        Assert.True(ReadsFlag(await AttachAsync(await ConnectAsync(), "/chat", "carol", ann, switchRuntime: false), "fresh"));
    }

    [Fact]
    public async Task ThePageNamesTheParametersItsRouteKeysRuntimesBy()
    {
        await StartAsync();

        Assert.Equal("[\"with\"]", (await RenderAsync("/chat?with=ann")).GetProperty("identity").GetRawText());
        Assert.Equal("[]", (await RenderAsync("/other")).GetProperty("identity").GetRawText());
    }

    /// <summary>A view filter turning the reader away from an id by sending them to another route: the page loads, the held runtime stays.</summary>
    [Fact]
    public async Task AnIdAFilterTurnsAwayToAnotherRouteIsLoadedAndNothingIsBuiltForIt()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        JsonElement refused = await AttachAsync(connection, "/chat", SwitchAccessFilter.TurnedAway, ann, switchRuntime: true);

        AssertLoadedWithNothingShown(refused);
        await AssertStillHoldsAsync(connection, ann);
        Assert.DoesNotContain(SwitchAccessFilter.TurnedAway, Probe.Built);
        Assert.Empty(Probe.Left);
    }

    /// <summary>Authorization refusing an id: the page loads, and the reader is sent to sign in by the page render as on any load.</summary>
    [Fact]
    public async Task AnIdAuthorizationRefusesIsLoadedAndNothingIsBuiltForIt()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        JsonElement refused = await AttachAsync(connection, "/chat", SwitchAccessFilter.Unauthorized, ann, switchRuntime: true);

        AssertLoadedWithNothingShown(refused);
        await AssertStillHoldsAsync(connection, ann);
        Assert.DoesNotContain(SwitchAccessFilter.Unauthorized, Probe.Built);
    }

    /// <summary>A filter sending the reader from a hidden id to one they may see on the same route: attached to that one, never the hidden.</summary>
    [Fact]
    public async Task AnIdAFilterRedirectsWithinTheRouteAttachesToTheAllowedOne()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));
        var bob = ReadRuntime(await AttachAsync(connection, "/chat", "bob", ann, switchRuntime: true));

        JsonElement redirected = await AttachAsync(connection, "/chat", SwitchAccessFilter.Hidden, bob, switchRuntime: true);

        Assert.Equal(ann, ReadRuntime(redirected));
        Assert.Contains("chat:ann", redirected.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(SwitchAccessFilter.Hidden, redirected.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(SwitchAccessFilter.Hidden, Probe.Built);
    }

    /// <summary>
    /// A controller refusing an id as it starts: the page loads, so it shows what the server renders there and never the runtime it
    /// left as the other; the connection holds nothing after it, and nothing is kept for the id.
    /// </summary>
    [Fact]
    public async Task AnIdWhoseControllerFailsToStartIsLoadedAndTheConnectionHoldsNothing()
    {
        await StartAsync();

        HubConnection connection = await ConnectAsync();
        var ann = ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false));

        AssertLoadedWithNothingShown(await AttachAsync(connection, "/chat", SwitchController.Broken, ann, switchRuntime: true));

        // Nothing held: an attach to any runtime of the session is the connection's first again, and the runtime left is kept for it.
        JsonElement afterwards = await AttachAsync(connection, "/chat", "ann", runtime: null, switchRuntime: false);

        Assert.Equal(ann, ReadRuntime(afterwards));

        // Not kept: going there again starts it again, and fails again.
        AssertLoadedWithNothingShown(await AttachAsync(connection, "/chat", SwitchController.Broken, ann, switchRuntime: true));
        Assert.Equal(2, Probe.Built.Count(built => built == SwitchController.Broken));
    }

    /// <summary>Runtimes are the session's: another reader's connection, presenting this reader's runtime and tab, reaches only its own.</summary>
    [Fact]
    public async Task AnotherSessionNeverReachesThisSessionsRuntimeBySwitching()
    {
        await StartAsync();
        await WebTestHostStart.SeedSessionAsync(App, OtherReader);

        var ann = ReadRuntime(await AttachAsync(await ConnectAsync(), "/chat", "ann", runtime: null, switchRuntime: false));

        HubConnection other = await ConnectAsync(OtherReader);

        // This reader's runtime presented by the other: not theirs, so nothing of it — a page whose runtime is gone reloads.
        Assert.True(ReadsFlag(await AttachAsync(other, "/chat", "ann", runtime: ann, switchRuntime: false), "fresh"));

        var bob = ReadRuntime(await AttachAsync(other, "/chat", "bob", runtime: null, switchRuntime: true));
        JsonElement toAnn = await AttachAsync(other, "/chat", "ann", bob, switchRuntime: true);

        Assert.NotEqual(ann, bob);
        Assert.NotEqual(ann, ReadRuntime(toAnn));
        Assert.NotEqual(ann, ReadRuntime(await AttachAsync(await ConnectAsync(OtherReader), "/chat", "ann", ann, switchRuntime: true)));
        Assert.Equal(2, Probe.Built.Count(built => built == "ann"));
    }

    private static void AssertLoadedWithNothingShown(JsonElement answer)
    {
        Assert.True(ReadsFlag(answer, "reload"));
        Assert.False(answer.TryGetProperty("runtime", out JsonElement runtime) && runtime.ValueKind == JsonValueKind.String);
        Assert.Equal(0, answer.GetProperty("initialChanges").TryGetProperty("updates", out JsonElement updates) && updates.ValueKind == JsonValueKind.Array ? updates.GetArrayLength() : 0);
    }

    /// <summary>The connection still holds <paramref name="runtime"/>: attaching it again is answered with it, and another without the word is refused.</summary>
    private static async Task AssertStillHoldsAsync(HubConnection connection, string runtime)
    {
        _ = await Assert.ThrowsAsync<HubException>(() => AttachAsync(connection, "/chat", "bob", runtime, switchRuntime: false)).ConfigureAwait(true);
        Assert.Equal(runtime, ReadRuntime(await AttachAsync(connection, "/chat", "ann", runtime, switchRuntime: false).ConfigureAwait(true)));
    }

    private static bool ReadsFlag(JsonElement result, string name)
        => result.TryGetProperty(name, out JsonElement flag) && flag.GetBoolean();

    private static string ReadRuntime(JsonElement result)
        => result.GetProperty("runtime").GetString() ?? throw new InvalidOperationException("The attach named no runtime.");

    private async Task StartAsync()
    {
        _app = WebTestHostStart.Build<SwitchWebStartup, SwitchUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" }
        );

        await WebTestHostStart.StartAsync(_app, Reader).ConfigureAwait(true);
    }

    private async Task<JsonElement> RenderAsync(string address)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(address, UriKind.Relative));

        request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(App)}={Reader}");

        using HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
        Match match = HydrationRegex().Match(await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(true));

        Assert.True(match.Success, "The page carries no hydration block.");

        return JsonElement.Parse(match.Groups["json"].Value);
    }

    private async Task<HubConnection> ConnectAsync(string reader = Reader)
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, reader);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static async Task<JsonElement> AttachAsync(HubConnection connection, string route, string with, string? runtime, bool switchRuntime)
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new
        {
            ClientWindowId = "tab-1",
            Route = route,
            Runtime = runtime,
            Parameters = new Dictionary<string, object?> { ["with"] = with },
            SwitchRuntime = switchRuntime
        }, CancellationToken.None).ConfigureAwait(true);

    private static async Task<JsonElement> AttachCrossRouteAsync(HubConnection connection, string route, string? with, string? pageId, string? runtime)
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new
        {
            ClientWindowId = "tab-1",
            Route = route,
            PageId = pageId,
            Runtime = runtime,
            Parameters = with is null ? null : new Dictionary<string, object?> { ["with"] = with },
            SwitchRuntime = true,
            CrossRoute = true
        }, CancellationToken.None).ConfigureAwait(true);

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);
    }

    [GeneratedRegex("<script type=\"application/json\" data-ui-hydration>(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex HydrationRegex();

    /// <summary>The ids whose runtime started, and the ones a page left, as the controllers report them.</summary>
    private sealed class SwitchProbe
    {
        public ConcurrentQueue<string> Built { get; } = new();

        public ConcurrentQueue<string> Left { get; } = new();
    }

    /// <summary>Turns a reader away from some ids of the chat: to another route, by refusing them, or to an id they may see.</summary>
    private sealed class SwitchAccessFilter : IUIViewFilter
    {
        public const string TurnedAway = "turned-away";
        public const string Unauthorized = "unauthorized";
        public const string Hidden = "hidden";

        public Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
        {
            switch (ReadWith(context.Navigation))
            {
                case TurnedAway:
                    context.Redirect(new UINavigationRequest { Route = "/other" });
                    return Task.CompletedTask;
                case Unauthorized:
                    throw new UnauthorizedAccessException("The reader may not see this conversation.");
                case Hidden:
                    context.Redirect(new UINavigationRequest { Route = "/chat", Parameters = new Dictionary<string, object?> { ["with"] = "ann" } });
                    return Task.CompletedTask;
                default:
                    return next();
            }
        }
    }

    private static string? ReadWith(UINavigationRequest navigation)
        => navigation.Parameters is not null && navigation.Parameters.TryGetValue("with", out var with) ? with?.ToString() : null;

    private sealed class SwitchUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application
                .Route<SwitchView, SwitchController>("/chat", static route => route.Identity("with"))
                .Route<SwitchView, SwitchController>("/other")
                .SignInView<SignInView>("/sign-in")
                .AddViewFilter(new SwitchAccessFilter());
    }

    private sealed class SwitchWebStartup : WebStartupBase<SwitchUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddStandardRenderers();
            _ = services.AddSingleton<SwitchProbe>();
        }
    }

    private sealed class SwitchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switch.page";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(SwitchController.Title)));
    }

    private sealed class SignInView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switch.sign-in";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("Sign in"));
    }

    private sealed partial class SwitchController(SwitchProbe probe) : UIControllerBase
    {
        public const string Broken = "broken";

        [RecursiveMember]
        public partial string Title { get; set; } = "Chat";

        protected override Task OnInitializeAsync(CancellationToken cancellationToken)
        {
            var with = ReadWith(Context.Handle.Instance.Navigation) ?? string.Empty;

            probe.Built.Enqueue(with);

            if (with == Broken)
                throw new InvalidOperationException("The conversation cannot start.");

            Title = $"chat:{with}";

            return Task.CompletedTask;
        }

        protected override Task OnDetachedAsync(CancellationToken cancellationToken)
        {
            probe.Left.Enqueue(ReadWith(Context.Handle.Instance.Navigation) ?? string.Empty);

            return Task.CompletedTask;
        }
    }
}
