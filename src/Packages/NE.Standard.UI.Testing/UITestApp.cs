using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Services;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Startup;

namespace NE.Standard.UI.Testing;

/// <summary>An application booted from its own startup with no platform under it, whose pages a test opens and drives.</summary>
/// <remarks>
/// The scheduler is parked: nothing flushes a runtime but <see cref="UIClientPage.FlushAsync"/> and an effect pushed outside a command,
/// which goes out behind what the state holds, so a test reads what a command answered and what waits for the flush apart. Framework-agnostic: a failed expectation is the test's to assert, and a
/// misuse — a component that is not there, a press on a disabled button — throws <see cref="InvalidOperationException"/>.
/// </remarks>
public sealed class UITestApp : IAsyncDisposable, IDisposable
{
    private readonly UITestBuiltHost _built;
    private int _pages;

    private UITestApp(UITestBuiltHost built, UITestClient client)
    {
        _built = built;
        Client = client;
    }

    /// <summary>Gets the application's services, the fakes the test registered included.</summary>
    public IServiceProvider Services => _built.Services;

    /// <summary>Gets the built application: its routes, options and translator.</summary>
    public UIApplication Application => _built.Application;

    internal IUIHost Host => _built.Host;

    internal UITestClient Client { get; }

    /// <summary>Gets or sets whether <see cref="OpenAsync(string, Action{UITestSession}?, CancellationToken)"/> accepts views with unresolved binding warnings.</summary>
    /// <remarks>False by default so broken bindings fail the test immediately; advisory compile warnings never refuse.</remarks>
    public bool AllowsCompileWarnings { get; set; }

    /// <summary>Boots <typeparamref name="TStartup"/> in-process with optional fake service and application overrides.</summary>
    public static UITestApp Create<TStartup>(Action<IServiceCollection>? configureServices = null, Action<UIApplicationBuilder>? configureApplication = null)
        where TStartup : UIStartupBase, new()
    {
        UITestClient client = new();

        UITestBuiltHost built = UITestHostBuilder.Build<TStartup>(
            services => AddClient(services, client),
            services =>
            {
                // Over whatever the startup registered for a platform: the pages are the platform here.
                _ = services.RemoveAll<IUIUpdateSink>();
                _ = services.RemoveAll<IUIDownloadStager>();
                _ = services.RemoveAll<IUIUploadService>();
                _ = services.RemoveAll<IUIContentAddressResolver>();
                AddClient(services, client);

                configureServices?.Invoke(services);
                ObserveSessionStore(services);
            },
            configureApplication
        );

        return new UITestApp(built, client);
    }

    private static void ObserveSessionStore(IServiceCollection services)
    {
        ServiceDescriptor? existing = services.LastOrDefault(static descriptor => descriptor.ServiceType == typeof(IUserSessionStore));

        if (existing is null || existing.ImplementationType == typeof(UserSessionMemoryStore))
            return;

        _ = services.RemoveAll<IUserSessionStore>();
        services.Add(new ServiceDescriptor(
            typeof(IUserSessionStore),
            provider =>
            {
                IUserSessionStore resolved = ResolveDescriptorInstance(provider, existing, out var ownsInstance);
                return new UITestSessionStoreObserver(resolved, ownsInstance);
            },
            existing.Lifetime
        ));
    }

    private static IUserSessionStore ResolveDescriptorInstance(IServiceProvider provider, ServiceDescriptor descriptor, out bool ownsInstance)
    {
        if (descriptor.ImplementationInstance is IUserSessionStore instance)
        {
            ownsInstance = false;
            return instance;
        }

        if (descriptor.ImplementationFactory is { } factory)
        {
            ownsInstance = true;
            return (IUserSessionStore)factory(provider);
        }

        if (provider.GetService(descriptor.ImplementationType!) is IUserSessionStore existingService)
        {
            ownsInstance = false;
            return existingService;
        }

        ownsInstance = true;
        return (IUserSessionStore)ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!);
    }

    private static void AddClient(IServiceCollection services, UITestClient client)
    {
        services.TryAddSingleton<IUIUpdateSink>(client);
        services.TryAddSingleton<IUIDownloadStager>(client);
        services.TryAddSingleton<IUIUploadService>(client);
        services.TryAddSingleton<IUIContentAddressResolver>(new UIContentAddress("/_ne/content"));
    }

    /// <summary>
    /// Opens the page at <paramref name="address"/> — a route, with a query if it has one — in a new session that
    /// <paramref name="session"/> describes, or an anonymous first visit's.
    /// </summary>
    /// <remarks>
    /// Resolved through the host's real path — the view filters, the route's authorization, a refusal sent to sign in or to the
    /// forbidden page — then attached and started from the snapshot a connecting page is sent. <see cref="UIClientPage.Route"/> says
    /// where it landed.
    /// </remarks>
    public async Task<UITestPage> OpenAsync(string address, Action<UITestSession>? session = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        UITestSession described = new();

        session?.Invoke(described);

        string? sessionId = null;

        if (described.IsDescribed)
        {
            UserSessionState state = described.ToState(Application.Translator.DefaultLanguage);

            await Services.GetRequiredService<IUserSessionStore>().SaveAsync(state, cancellationToken).ConfigureAwait(false);
            sessionId = state.SessionId;
        }

        return await OpenAsync(UINavigationAddress.Parse(address), sessionId, described, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<UITestPage> OpenFromPageAsync(UINavigationRequest navigation, string sessionId, UITestSession initialSession, UINotificationPermission notificationPermission, CancellationToken cancellationToken)
    {
        UserSessionState? stored = await Services.GetRequiredService<IUserSessionStore>().TryGetAsync(sessionId, cancellationToken).ConfigureAwait(false);
        UITestSession current = UITestSession.FromCurrent(stored, initialSession, notificationPermission, Application.Security.IdentitySource == UIIdentitySource.Claims);

        return await OpenAsync(navigation, sessionId, current, cancellationToken).ConfigureAwait(false);
    }

    internal UITestSession ReadCurrentSession(InProcessUIClientTransport transport, UITestSession initialSession, UINotificationPermission notificationPermission)
    {
        var claimsIdentity = Application.Security.IdentitySource == UIIdentitySource.Claims;

        IUserSessionStore store = Services.GetRequiredService<IUserSessionStore>();

        if (store is UserSessionMemoryStore memory)
        {
            _ = memory.TryGet(transport.SessionId, out UserSessionState? stored);
            return UITestSession.FromCurrent(stored, initialSession, notificationPermission, claimsIdentity);
        }

        if (store is UITestSessionStoreObserver observer)
        {
            _ = observer.TryGetObserved(transport.SessionId, out UserSessionState? observed);
            return UITestSession.FromCurrent(observed, initialSession, notificationPermission, claimsIdentity);
        }

        return UITestSession.FromContext(transport.Session, initialSession, notificationPermission, claimsIdentity);
    }

    /// <summary>Opens a page in the session <paramref name="sessionId"/> names, or a new anonymous one.</summary>
    internal async Task<UITestPage> OpenAsync(UINavigationRequest navigation, string? sessionId, UITestSession session, CancellationToken cancellationToken)
    {
        var number = Interlocked.Increment(ref _pages);
        var instanceId = $"test-page-{number}";
        var windowId = $"test-window-{number}";

        // The one step a platform with no separate page load takes: the request that opens the view, which can also hand out a session.
        UIViewResolution view = await Host.ResolveViewAsync(
            navigation,
            new UserSessionInitData
            {
                SessionId = sessionId,
                ConnectionId = instanceId,
                ClientWindowId = windowId,
                Principal = session.ToPrincipal(Application.Security.PermissionClaimType),
                Languages = session.Language is null ? [] : [session.Language],
                TimeZone = session.TimeZone
            },
            UIViewRequestPhase.Open,
            cancellationToken
        ).ConfigureAwait(false);

        EnsureCompiledClean(view);

        UITestSession resolvedSession = UITestSession.FromContext(view.Session, session, session.NotificationPermission, Application.Security.IdentitySource == UIIdentitySource.Claims);
        InProcessUIClientTransport transport = new(Host, Services, Application, instanceId, view, Client.Remove, UINavigationAddress.Format(navigation));
        UITestPage page = new(this, transport, resolvedSession);

        // Before the attach: a controller's OnAttachedAsync may already push to the page.
        Client.Add(instanceId, page);

        try
        {
            _ = await transport.AttachRuntimeAsync(
                new UIInstance
                {
                    Id = instanceId,
                    WindowId = windowId,
                    Navigation = view.Navigation,
                    StartsFromSnapshot = true,
                    ClientState = new UIClientState(IsVisible: true, session.NotificationPermission)
                },
                cancellationToken
            ).ConfigureAwait(false);

            await page.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            Client.Remove(instanceId);
            throw;
        }

        return page;
    }

    /// <summary>
    /// Refuses a page whose view binds what names nothing, unless <see cref="AllowsCompileWarnings"/>: the server only logs it, so a test
    /// is where an application hears of it. Advice (an argument no parameter takes, a <c>Root</c> binding a row's item shadows) is
    /// only logged, as the server logs it.
    /// </summary>
    private void EnsureCompiledClean(UIViewResolution view)
    {
        if (AllowsCompileWarnings)
            return;

        UICompileWarning[] unresolved = [.. view.View.Warnings.Where(static warning => warning.Kind == UICompileWarningKind.UnresolvedBinding)];

        if (unresolved.Length > 0)
            throw new InvalidOperationException($"The view of '{view.Route.Route}' binds what names nothing ({unresolved.Length}): {string.Join(" ", unresolved.Select(static warning => warning.Message))} Fix them, or set UITestApp.AllowsCompileWarnings.");
    }

    /// <summary>Stops the host and every runtime it holds.</summary>
    public ValueTask DisposeAsync()
        => _built.Services.DisposeAsync();

    /// <summary>Stops the host and every runtime it holds.</summary>
    public void Dispose()
        => _built.Services.Dispose();
}

internal sealed class UITestSessionStoreObserver(IUserSessionStore inner, bool ownsInner) : IUserSessionStore, IAsyncDisposable, IDisposable
{
    private readonly ConcurrentDictionary<string, UserSessionState> _observed = new(StringComparer.Ordinal);

    public bool TryGetObserved(string sessionId, out UserSessionState? session)
        => _observed.TryGetValue(sessionId, out session);

    public async ValueTask<UserSessionState?> TryGetAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        UserSessionState? loaded = await inner.TryGetAsync(sessionId, cancellationToken).ConfigureAwait(false);

        if (loaded is not null)
            _observed[sessionId] = loaded;
        else
            _ = _observed.TryRemove(sessionId, out _);

        return loaded;
    }

    public async ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
    {
        await inner.SaveAsync(session, cancellationToken).ConfigureAwait(false);
        _observed[session.SessionId] = session;
    }

    public async ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
    {
        UserSessionState? captured = null;
        var updated = await inner.TryUpdateAsync(
            sessionId,
            current =>
            {
                UserSessionState next = update(current);
                captured = next;
                return next;
            },
            cancellationToken
        ).ConfigureAwait(false);

        if (updated && captured is not null)
            _observed[sessionId] = captured;
        else if (!updated)
            _ = _observed.TryRemove(sessionId, out _);

        return updated;
    }

    public async ValueTask<bool> TouchAsync(string sessionId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var touched = await inner.TouchAsync(sessionId, utcNow, cancellationToken).ConfigureAwait(false);

        if (!touched)
            _ = _observed.TryRemove(sessionId, out _);

        return touched;
    }

    public async ValueTask RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        await inner.RemoveAsync(sessionId, cancellationToken).ConfigureAwait(false);
        _ = _observed.TryRemove(sessionId, out _);
    }

    public ValueTask<IReadOnlyList<string>> FindByUserAsync(string userId, CancellationToken cancellationToken = default)
        => inner.FindByUserAsync(userId, cancellationToken);

    public async ValueTask<IReadOnlyList<string>> CleanupAsync(DateTime utcNow, UISessionOptions options, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> removed = await inner.CleanupAsync(utcNow, options, cancellationToken).ConfigureAwait(false);

        for (var i = 0; i < removed.Count; i++)
            _ = _observed.TryRemove(removed[i], out _);

        return removed;
    }

    public void Dispose()
    {
        if (ownsInner && inner is IDisposable disposable)
            disposable.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        if (!ownsInner)
            return ValueTask.CompletedTask;

        if (inner is IAsyncDisposable asyncDisposable)
            return asyncDisposable.DisposeAsync();

        if (inner is IDisposable disposable)
            disposable.Dispose();

        return ValueTask.CompletedTask;
    }
}
