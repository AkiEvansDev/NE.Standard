using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A session's switch reaches a page through its runtime's send queue, behind what was queued for the page before it: the page that
/// switched and the session's other page alike.
/// </summary>
public sealed class UISessionReachOrderTests
{
    private const string First = "/reach-order-first";
    private const string Second = "/reach-order-second";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSwitchGoesOutBehindAPushQueuedForThePage(bool ownPage)
    {
        HoldingSink sink = new();
        using UITestHost testHost = CreateHost(sink);
        var session = await OpenAsync(testHost);

        RuntimeResolution other = await AttachAsync(testHost, session, First, "tab-1");
        RuntimeResolution switching = await AttachAsync(testHost, session, Second, "tab-2");
        RuntimeResolution held = ownPage ? switching : other;

        sink.HoldNext();

        Task push = held.Runtime!.SendEffectsToAsync([held.Handle], [new ShowNotificationEffect("held")], TestContext.Current.CancellationToken);

        await sink.Held.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        CompiledUIEvent switchEvent = UITestHostFactory.GetEvent(switching.Runtime!.View, nameof(UISessionReachTestController.SwitchToRussian));
        Task<UICommandExecutionResult> command = testHost.Host.ProcessEventAsync(switching.Handle, new UICommandRequest { EventId = switchEvent.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken);

        // Long enough for a send that skips the queue to reach the sink while the push ahead of it is still held.
        await WaitUntilAsync(() => held.Handle.Session.Language == "ru");
        await Task.Delay(200, TestContext.Current.CancellationToken);

        sink.Open();

        await push.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _ = await command.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => sink.EffectsTo(held.Handle).Length == 2);

        ClientEffect[] effects = sink.EffectsTo(held.Handle);

        _ = Assert.IsType<ShowNotificationEffect>(effects[0]);
        _ = Assert.IsType<SetLanguageEffect>(effects[1]);
    }

    private static UITestHost CreateHost(HoldingSink sink)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddTransient(static _ => new UISessionReachTestController());
                _ = services.AddSingleton<IUserSessionStore, UserSessionMemoryStore>();
                _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
                _ = services.AddSingleton<IUIUpdateSink>(sink);
            },
            configureApplication: static application =>
            {
                _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerWindow);
                _ = application.Route<UISessionReachFirstView, UISessionReachTestController>(First, static route => route.AllowAnonymous());
                _ = application.Route<UISessionReachSecondView, UISessionReachTestController>(Second, static route => route.AllowAnonymous());
                _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["page"] = "Page" },
                    ["ru"] = new Dictionary<string, string> { ["page"] = "Страница" }
                });
            }
        );

    private static async Task<string> OpenAsync(UITestHost testHost)
        => (await ResolveAsync(testHost, sessionId: null, First, UIViewRequestPhase.Open).ConfigureAwait(false)).Session.SessionId;

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost, string? sessionId, string route, UIViewRequestPhase phase)
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = route },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab" },
            phase,
            TestContext.Current.CancellationToken
        );

    private static async Task<RuntimeResolution> AttachAsync(UITestHost testHost, string sessionId, string route, string tab)
    {
        UIViewResolution view = await ResolveAsync(testHost, sessionId, route, UIViewRequestPhase.Attach).ConfigureAwait(false);

        return await testHost.Host.AttachRuntimeAsync(view, tab, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var started = Stopwatch.GetTimestamp();

        while (!condition())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "The condition was never met.");

            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Records the effects each page is pushed, in the order they reach it; the next push after <see cref="HoldNext"/> waits until <see cref="Open"/>.</summary>
    private sealed class HoldingSink : IUIUpdateSink
    {
        private readonly Lock _sync = new();
        private readonly List<(UIHandle Handle, ClientEffect Effect)> _pushed = [];
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _holdNext;

        /// <summary>Completes once the held push waits at the gate.</summary>
        public Task Held => _held.Task;

        public void HoldNext()
        {
            lock (_sync)
                _holdNext = true;
        }

        public void Open()
            => _ = _gate.TrySetResult();

        public ClientEffect[] EffectsTo(UIHandle handle)
        {
            lock (_sync)
                return [.. _pushed.Where(entry => entry.Handle.Instance.Id == handle.Instance.Id).Select(static entry => entry.Effect)];
        }

        public Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public async Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
        {
            bool hold;

            lock (_sync)
            {
                hold = _holdNext;
                _holdNext = false;
            }

            if (hold)
            {
                _ = _held.TrySetResult();
                await _gate.Task.ConfigureAwait(false);
            }

            lock (_sync)
            {
                foreach (ClientEffect effect in result.Command.Effects)
                    _pushed.Add((handle, effect));
            }
        }
    }
}
