using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A page load or an attach that would move nothing but a session's last-seen time, by less than the touch resolution, writes
/// nothing: a store in a database is spared a write per navigation.
/// </summary>
public sealed class UISessionTouchTests
{
    [Fact]
    public async Task ALoadThatOnlyTouchesTheSessionWritesNothing()
    {
        WriteCountingStore store = new();
        using UITestHost testHost = CreateHost(store, TimeSpan.FromMinutes(1));

        UIViewResolution opened = await ResolveAsync(testHost, sessionId: null, UIViewRequestPhase.Open);
        var sessionId = opened.Session.SessionId;

        _ = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Open);

        Assert.Equal(0, store.Writes);

        // The attach claims the session: a real change, written.
        _ = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Attach);

        Assert.Equal(1, store.Writes);

        DateTime seen = (await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken))!.LastSeenAtUtc;

        _ = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Attach);
        _ = await ResolveAsync(testHost, sessionId, UIViewRequestPhase.Open);

        Assert.Equal(1, store.Writes);
        Assert.Equal(seen, (await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken))!.LastSeenAtUtc);
    }

    [Fact]
    public async Task ALastSeenTimeOlderThanTheResolutionIsWritten()
    {
        WriteCountingStore store = new();
        using UITestHost testHost = CreateHost(store, TimeSpan.FromMinutes(1));
        DateTime old = DateTime.UtcNow - TimeSpan.FromMinutes(2);

        await store.SaveAsync(new UserSessionState { SessionId = "known", Language = "en", CreatedAtUtc = old, LastSeenAtUtc = old }, TestContext.Current.CancellationToken);

        _ = await ResolveAsync(testHost, "known", UIViewRequestPhase.Attach);

        Assert.Equal(1, store.Writes);
        Assert.True((await store.TryGetAsync("known", TestContext.Current.CancellationToken))!.LastSeenAtUtc > old);
    }

    [Fact]
    public async Task AZeroResolutionWritesEveryLoad()
    {
        WriteCountingStore store = new();
        using UITestHost testHost = CreateHost(store, TimeSpan.Zero);

        UIViewResolution opened = await ResolveAsync(testHost, sessionId: null, UIViewRequestPhase.Open);

        _ = await ResolveAsync(testHost, opened.Session.SessionId, UIViewRequestPhase.Open);
        _ = await ResolveAsync(testHost, opened.Session.SessionId, UIViewRequestPhase.Open);

        Assert.Equal(2, store.Writes);
    }

    /// <summary>A short idle timeout keeps its precision: the last-seen time lags by at most a tenth of it.</summary>
    [Fact]
    public async Task AShortTimeoutBoundsTheLag()
    {
        WriteCountingStore store = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton<IUserSessionStore>(store);
                _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
            },
            configureApplication: static application => _ = application.ConfigureSessions(static options => options.IdleTimeout = TimeSpan.FromSeconds(10))
        );

        DateTime twoSecondsAgo = DateTime.UtcNow - TimeSpan.FromSeconds(2);

        await store.SaveAsync(new UserSessionState { SessionId = "known", Language = "en", CreatedAtUtc = twoSecondsAgo, LastSeenAtUtc = twoSecondsAgo }, TestContext.Current.CancellationToken);

        _ = await ResolveAsync(testHost, "known", UIViewRequestPhase.Attach);

        Assert.Equal(1, store.Writes);
    }

    /// <summary>An open tab's commands touch its session by the rule a load does: every time at zero, at most once a resolution else.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public async Task AnOpenTabsTrafficTouchesTheSessionByTheSameRule(int resolutionMinutes, int touches)
    {
        TouchCountingStore store = new();
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services => _ = services.AddSingleton<IUserSessionStore>(store),
            configureApplication: application => _ = application.ConfigureSessions(options => options.TouchResolution = TimeSpan.FromMinutes(resolutionMinutes))
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        CompiledUIEvent click = resolution.CompiledView.Events.All.Single(candidate => string.Equals(candidate.Command, nameof(UITestController.Click), StringComparison.Ordinal));

        for (var i = 0; i < 2; i++)
            Assert.True((await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = click.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken)).Command.Success);

        Assert.Equal(touches, store.Touches);
    }

    /// <summary>An attached tab does not bring back a session idle past its timeout: its command is refused and the session ended.</summary>
    [Fact]
    public async Task AnIdleSessionsCommandIsRefusedAndTheSessionEnded()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        await AgePastIdleTimeoutAsync(store, resolution.Handle.Session.SessionId);

        Assert.False((await ClickAsync(testHost, resolution)).Command.Success);
        Assert.Equal(0, controller.ClickCount);
        Assert.Null(await store.TryGetAsync(resolution.Handle.Session.SessionId, TestContext.Current.CancellationToken));
        Assert.True(resolution.Runtime.IsStopped);
    }

    /// <summary>Between two touches the command's own read of the store holds an idle session gone as well.</summary>
    [Fact]
    public async Task AnIdleSessionsCommandIsRefusedBetweenTouches()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.ConfigureSecurity(static security => security.DefaultPolicy = UIAuthorizationDefault.Authenticated));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        // The first command touches the session, so the next one within the resolution reads no store before it runs.
        Assert.True((await ClickAsync(testHost, resolution)).Command.Success);

        await AgePastIdleTimeoutAsync(store, resolution.Handle.Session.SessionId);

        Assert.False((await ClickAsync(testHost, resolution)).Command.Success);
        Assert.Equal(1, controller.ClickCount);
    }

    [Fact]
    public void ANegativeResolutionIsRefused()
    {
        UISessionOptions options = new() { TouchResolution = TimeSpan.FromMinutes(-1) };

        _ = Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }

    private static UITestHost CreateHost(IUserSessionStore store, TimeSpan touchResolution)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton(store);
                _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
            },
            configureApplication: application => _ = application.ConfigureSessions(options => options.TouchResolution = touchResolution)
        );

    /// <summary>Sets the stored session's last-seen time past the idle timeout, as a tab left open over a night would find it.</summary>
    private static async Task AgePastIdleTimeoutAsync(IUserSessionStore store, string sessionId)
    {
        DateTime old = DateTime.UtcNow - new UISessionOptions().IdleTimeout - TimeSpan.FromMinutes(1);

        Assert.True(await store.TryUpdateAsync(sessionId, session => session with { LastSeenAtUtc = old }, TestContext.Current.CancellationToken).ConfigureAwait(false));
    }

    private static Task<UICommandExecutionResult> ClickAsync(UITestHost testHost, RuntimeResolution resolution)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UITestController.Click)).Id, DynamicParameters = [] },
            TestContext.Current.CancellationToken
        );

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost, string? sessionId, UIViewRequestPhase phase)
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab" },
            phase,
            TestContext.Current.CancellationToken
        );

    /// <summary>A memory store counting the last-seen touches an open tab's traffic makes.</summary>
    private sealed class TouchCountingStore : DelegatingSessionStore
    {
        private int _touches;

        public int Touches => Volatile.Read(ref _touches);

        public override ValueTask<bool> TouchAsync(string sessionId, DateTime utcNow, CancellationToken cancellationToken = default)
        {
            _ = Interlocked.Increment(ref _touches);

            return Inner.TouchAsync(sessionId, utcNow, cancellationToken);
        }
    }

    /// <summary>A memory store counting the updates that wrote something — an update answering the session it was given writes nothing.</summary>
    private sealed class WriteCountingStore : DelegatingSessionStore
    {
        private int _writes;

        public int Writes => Volatile.Read(ref _writes);

        public override ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
            => Inner.TryUpdateAsync(sessionId, session =>
            {
                UserSessionState updated = update(session);

                if (!ReferenceEquals(updated, session))
                    _ = Interlocked.Increment(ref _writes);

                return updated;
            }, cancellationToken);
    }
}
