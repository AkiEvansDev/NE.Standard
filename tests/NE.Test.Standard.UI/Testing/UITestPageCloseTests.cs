using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A test page closes as a tab does: its connection leaves the runtime, and the controller hears it go.</summary>
public sealed class UITestPageCloseTests
{
    [Fact]
    public async Task AClosedPageDetachesAndItsControllerHearsIt()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);
        UITestLifecycleController controller = page.Controller<UITestLifecycleController>();

        Assert.True(controller.HasViewers);

        await page.CloseAsync(TestContext.Current.CancellationToken);

        // The detach's hook is posted; the close returns once it has run.
        Assert.Equal([false], controller.ViewersAtDetach);
        Assert.False(controller.HasViewers);
    }

    [Fact]
    public async Task DisposingTestAppDisposesOwnedSessionStoreAndLeavesExternalInstanceAlive()
    {
        var factoryDisposed = 0;

        await using (UITestApp ownedApp = UITestApp.Create<UITestStartup>(services => _ = services.AddSingleton<IUserSessionStore>(_ => new TrackingDisposableSessionStore(() => factoryDisposed++))))
        {
            _ = await ownedApp.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, factoryDisposed);

        var externalDisposed = 0;
        using TrackingDisposableSessionStore externalStore = new(() => externalDisposed++);

        await using (UITestApp externalApp = UITestApp.Create<UITestStartup>(services => _ = services.AddSingleton<IUserSessionStore>(externalStore)))
        {
            _ = await externalApp.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, externalDisposed);
    }

    private sealed class TrackingDisposableSessionStore(Action onDispose) : IUserSessionStore, IAsyncDisposable, IDisposable
    {
        private readonly UserSessionMemoryStore _inner = new();

        public ValueTask<UserSessionState?> TryGetAsync(string sessionId, CancellationToken cancellationToken = default)
            => _inner.TryGetAsync(sessionId, cancellationToken);

        public ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
            => _inner.SaveAsync(session, cancellationToken);

        public ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
            => _inner.TryUpdateAsync(sessionId, update, cancellationToken);

        public ValueTask<bool> TouchAsync(string sessionId, DateTime utcNow, CancellationToken cancellationToken = default)
            => _inner.TouchAsync(sessionId, utcNow, cancellationToken);

        public ValueTask RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
            => _inner.RemoveAsync(sessionId, cancellationToken);

        public ValueTask<IReadOnlyList<string>> FindByUserAsync(string userId, CancellationToken cancellationToken = default)
            => _inner.FindByUserAsync(userId, cancellationToken);

        public ValueTask<IReadOnlyList<string>> CleanupAsync(DateTime utcNow, UISessionOptions options, CancellationToken cancellationToken = default)
            => _inner.CleanupAsync(utcNow, options, cancellationToken);

        public void Dispose()
            => onDispose();

        public ValueTask DisposeAsync()
        {
            onDispose();
            return ValueTask.CompletedTask;
        }
    }
}
