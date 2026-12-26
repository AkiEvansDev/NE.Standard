using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Server.Hosting;

internal sealed partial class WebUIHub : Hub
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Debug, Message = "Web UI SignalR connection opened '{ConnectionId}'.")]
        public static partial void ConnectionOpened(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 2, Level = LogLevel.Debug, Message = "Web UI SignalR connection closed '{ConnectionId}'.")]
        public static partial void ConnectionClosed(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 3, Level = LogLevel.Debug, Message = "Web UI SignalR connection closed '{ConnectionId}' with exception.")]
        public static partial void ConnectionClosedWithException(ILogger logger, Exception exception, string connectionId);

        [LoggerMessage(EventId = 4, Level = LogLevel.Debug, Message = "Attaching web UI route '{Route}' for tab '{ClientWindowId}' and connection '{ConnectionId}'.")]
        public static partial void Attaching(ILogger logger, string route, string clientWindowId, string connectionId);

        [LoggerMessage(EventId = 5, Level = LogLevel.Debug, Message = "Attached web UI route '{Route}' for tab '{ClientWindowId}', connection '{ConnectionId}', runtime '{HasRuntime}', in {ElapsedMs:F1} ms with {ChangeCount} initial change(s).")]
        public static partial void Attached(ILogger logger, string route, string clientWindowId, string connectionId, bool hasRuntime, double elapsedMs, int changeCount);

        [LoggerMessage(EventId = 6, Level = LogLevel.Debug, Message = "Detached web UI SignalR connection '{ConnectionId}'.")]
        public static partial void Detached(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 7, Level = LogLevel.Debug, Message = "Web UI SignalR connection '{ConnectionId}' did not have an attached runtime.")]
        public static partial void DetachSkipped(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 8, Level = LogLevel.Debug, Message = "Stored theme '{Theme}' on connection '{ConnectionId}'s session.")]
        public static partial void ThemeStored(ILogger logger, string theme, string connectionId);

        [LoggerMessage(EventId = 9, Level = LogLevel.Debug, Message = "Theme '{Theme}' was not stored: connection '{ConnectionId}' presented no stored session.")]
        public static partial void ThemeNotStored(ILogger logger, string theme, string connectionId);

        [LoggerMessage(EventId = 10, Level = LogLevel.Information, Message = "Web UI route '{Route}' presented view '{PageView}' where the compile is '{View}': the page reloads.")]
        public static partial void ViewChanged(ILogger logger, string route, string pageView, string view);

        [LoggerMessage(EventId = 11, Level = LogLevel.Debug, Message = "Stored language '{Language}' on connection '{ConnectionId}'s session.")]
        public static partial void LanguageStored(ILogger logger, string language, string connectionId);

        [LoggerMessage(EventId = 12, Level = LogLevel.Debug, Message = "Language '{Language}' was not stored: connection '{ConnectionId}' presented no stored session.")]
        public static partial void LanguageNotStored(ILogger logger, string language, string connectionId);

        [LoggerMessage(EventId = 13, Level = LogLevel.Debug, Message = "Stored theme colours on connection '{ConnectionId}'s session.")]
        public static partial void ThemeColorsStored(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 14, Level = LogLevel.Debug, Message = "Theme colours were not stored: connection '{ConnectionId}' presented no stored session.")]
        public static partial void ThemeColorsNotStored(ILogger logger, string connectionId);

        [LoggerMessage(EventId = 15, Level = LogLevel.Warning, Message = "An attach to route '{Route}' was refused: connection '{ConnectionId}' is already attached to another page.")]
        public static partial void SecondAttachRefused(ILogger logger, string route, string connectionId);

        [LoggerMessage(EventId = 16, Level = LogLevel.Information, Message = "Web UI route '{Route}' for tab '{ClientWindowId}' found a runtime built since the page attached: the page reloads.")]
        public static partial void RuntimeFresh(ILogger logger, string route, string clientWindowId);

        [LoggerMessage(EventId = 17, Level = LogLevel.Debug, Message = "Connection '{ConnectionId}' left its runtime for another of route '{Route}'.")]
        public static partial void RuntimeSwitched(ILogger logger, string connectionId, string route);

        [LoggerMessage(EventId = 18, Level = LogLevel.Debug, Message = "Connection '{ConnectionId}' asked to go to route '{Route}', which is not its page's: the page loads it.")]
        public static partial void SwitchRefused(ILogger logger, string connectionId, string route);

        [LoggerMessage(EventId = 19, Level = LogLevel.Warning, Message = "Connection '{ConnectionId}' could not go to route '{Route}' in place: the page loads it.")]
        public static partial void SwitchFailed(ILogger logger, Exception exception, string connectionId, string route);

        [LoggerMessage(EventId = 20, Level = LogLevel.Debug, Message = "Web UI SignalR connection '{ConnectionId}' closed prematurely without close handshake.")]
        public static partial void ConnectionClosedPrematurely(ILogger logger, string connectionId);
    }

    private const string HandleContextItemKey = "NE.Standard.UI.Web.Handle";
    private const string SessionIdContextItemKey = "NE.Standard.UI.Web.SessionId";

    // Shared: an answer that carries nothing but the reload.
    private static readonly UIHubAttachResult ReloadResult = new()
    {
        InitialChanges = ServerChangeSet.Empty,
        Reload = true
    };

    // What one ask for words may carry: a page asks per frame for the keys its table lacked, never a whole dictionary.
    private const int MaxTranslateKeys = 256;
    private const int MaxTranslateKeyLength = 512;

    private readonly IUIHost _host;
    private readonly IServerViewInitBindingsProvider? _initBindings;
    private readonly IServerThemeColorsStylesheet? _themeColorsCss;
    private readonly UIApplication _application;
    private readonly WebSessionCookie _sessionCookie;
    private readonly IUserSessionStore _sessions;
    private readonly WebValueStagingStore _stagedValues;
    private readonly WebOutgoingValues _outgoing;
    private readonly WebRuntimeStamps _stamps;
    private readonly WebUIMetrics _metrics;
    private readonly IEnumerable<IUIStringsSource> _packageStrings;
    private readonly ILogger<WebUIHub> _logger;

    public WebUIHub(IUIHost host, UIApplication application, WebSessionCookie sessionCookie, IUserSessionStore sessions, WebValueStagingStore stagedValues, WebOutgoingValues outgoing, WebRuntimeStamps stamps, WebUIMetrics metrics, IEnumerable<IUIStringsSource> packageStrings, ILogger<WebUIHub> logger, IServerViewInitBindingsProvider? initBindings = null, IServerThemeColorsStylesheet? themeColorsCss = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(sessionCookie);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(stagedValues);
        ArgumentNullException.ThrowIfNull(outgoing);
        ArgumentNullException.ThrowIfNull(stamps);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(packageStrings);
        ArgumentNullException.ThrowIfNull(logger);

        _host = host;
        _initBindings = initBindings;
        _themeColorsCss = themeColorsCss;
        _application = application;
        _sessionCookie = sessionCookie;
        _sessions = sessions;
        _stagedValues = stagedValues;
        _outgoing = outgoing;
        _stamps = stamps;
        _metrics = metrics;
        _packageStrings = packageStrings;
        _logger = logger;
    }

    public override Task OnConnectedAsync()
    {
        Log.ConnectionOpened(_logger, Context.ConnectionId);
        _metrics.ConnectionOpened();

        return base.OnConnectedAsync();
    }

    public async Task<UIHubAttachResult> AttachAsync(UIHubAttachRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ClientWindowId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Route);

        UIHubAttachResult result;

        try
        {
            result = await AttachOrSwitchAsync(request).ConfigureAwait(false);
        }
        catch when (!Context.ConnectionAborted.IsCancellationRequested)
        {
            _metrics.Attached("failed");
            throw;
        }

        _metrics.Attached(result.Reload ? "reload" : result.Fresh ? "fresh" : "attached");

        return result;
    }

    private async Task<UIHubAttachResult> AttachOrSwitchAsync(UIHubAttachRequest request)
    {
        if (!request.SwitchRuntime)
            return await AttachCoreAsync(request).ConfigureAwait(false);

        // A page going to another runtime still shows the one it leaves: an address that cannot be attached — refused, a runtime that
        // fails to start — is loaded instead, and the page shows what the server renders there, never the runtime it left as the other.
        try
        {
            return await AttachCoreAsync(request).ConfigureAwait(false);
        }
        catch (Exception exception) when (!Context.ConnectionAborted.IsCancellationRequested)
        {
            Log.SwitchFailed(_logger, exception, Context.ConnectionId, request.Route);

            return ReloadResult;
        }
    }

    private async Task<UIHubAttachResult> AttachCoreAsync(UIHubAttachRequest request)
    {
        var route = UIRoutePath.Normalize(request.Route);
        var started = Stopwatch.GetTimestamp();

        Log.Attaching(_logger, route, request.ClientWindowId, Context.ConnectionId);

        UINavigationRequest navigation = new()
        {
            Route = route,
            Parameters = request.Parameters
        };

        UserSessionInitData session = CreateSession(request.ClientWindowId, request.TimeZone);

        // No session the store holds (none presented, an unknown one, one gone idle, a store emptied by a restart): one issued here
        // could never reach the browser, whose cookie only a page load writes — so the page reloads, and its render issues one.
        UIViewResolution? view = await _host.ResolvePresentedViewAsync(navigation, session, Context.ConnectionAborted).ConfigureAwait(false);

        if (view is null)
            return ReloadResult;

        Context.Items[SessionIdContextItemKey] = view.Session.SessionId;

        // A page of another compile — the code changed under it — holds ids that address nothing here: reloaded, not fed updates.
        if (request.View is not null && !string.Equals(request.View, view.View.Fingerprint, StringComparison.Ordinal))
        {
            Log.ViewChanged(_logger, route, request.View, view.View.Fingerprint);

            return ReloadResult;
        }

        // A page going to another runtime leaves the one it holds, as a closing connection does: within one route on an identity change,
        // or across routes once the page has fetched the new route's markup. An address that resolved to another route since is loaded.
        if (request.SwitchRuntime && TryGetHandle(out UIHandle? held) && !_host.NamesRuntimeOf(held, view, request.ClientWindowId))
        {
            var maySwitch = request.CrossRoute
                ? MaySwitchRoute(held, view, route, request.ClientWindowId)
                : IsRouteOf(held, view, request.ClientWindowId);

            if (!maySwitch)
            {
                Log.SwitchRefused(_logger, Context.ConnectionId, route);

                return ReloadResult;
            }

            LeaveRuntime();

            Log.RuntimeSwitched(_logger, Context.ConnectionId, route);
        }

        // One connection is one page: it attaches again to the runtime it holds (a full resync, a lost staged value), never to
        // another, which would leave the first kept for its whole retention.
        if (!MayAttach(view, request.ClientWindowId))
        {
            Log.SecondAttachRefused(_logger, route, Context.ConnectionId);

            throw new InvalidOperationException($"Web UI connection '{Context.ConnectionId}' is already attached to another page.");
        }

        // Checked before AttachRuntimeAsync builds a replacement: an orphan runtime planted under the tab's key here would block
        // Rekey(pageId -> windowId) on the reload that follows and discard the newly rendered SSR runtime.
        if (!request.SwitchRuntime && request.Runtime is not null && view.HasController && !_host.HoldsRuntime(view, request.ClientWindowId, request.Runtime))
        {
            Log.RuntimeFresh(_logger, route, request.ClientWindowId);

            return new UIHubAttachResult
            {
                InitialChanges = ServerChangeSet.Empty,
                Fresh = true
            };
        }

        // The resolved navigation, not the requested one: a controller must see the route it's actually running, redirects included.
        RuntimeResolution runtime = await _host.AttachRuntimeAsync(
            view,
            new UIInstance()
            {
                Id = Context.ConnectionId,
                WindowId = request.ClientWindowId,
                Navigation = view.Navigation,
                PageId = request.PageId,
                StartsFromSnapshot = true,
                ClientState = request.ClientState?.ToClientState() ?? UIClientState.Unreported
            },
            Context.ConnectionAborted
        ).ConfigureAwait(false);

        if (runtime.Runtime is not null)
            Context.Items[HandleContextItemKey] = runtime.Handle;

        try
        {
            // Before the snapshot: what the runtime pushes from here on names it, as everything the page's earlier runtimes pushed names them.
            if (runtime.RuntimeId is not null)
                _stamps.Remember(runtime.Handle, runtime.RuntimeId);

            // Evicted in the narrow window since HoldsRuntime: detach this connection so no fresh runtime stays pinned, and ask for reload.
            if (!request.SwitchRuntime && request.Runtime is not null && runtime.RuntimeId is not null && !string.Equals(request.Runtime, runtime.RuntimeId, StringComparison.Ordinal))
            {
                LeaveRuntime();
                Log.RuntimeFresh(_logger, route, request.ClientWindowId);

                return new UIHubAttachResult
                {
                    InitialChanges = ServerChangeSet.Empty,
                    Fresh = true
                };
            }

            // Gone after a restart cleared the cache while this page stayed open: rendered again, so its values are re-sent as on a load.
            IReadOnlyList<int> initBindingIds = _initBindings is null
                ? WebInitialChanges.FromView(view.View)
                : await _initBindings.GetInitBindingIdsAsync(view, Context.ConnectionAborted).ConfigureAwait(false);

            // The snapshot also marks this connection's starting point: nothing queued before it is pushed to it, everything after it is.
            ServerChangeSet initialChanges = runtime.Runtime is null
                ? ServerChangeSet.Empty
                : await runtime.Runtime.BuildAttachChangesAsync(Context.ConnectionId, WebInitialChanges.ToBindingIds(initBindingIds), request.Since, Context.ConnectionAborted).ConfigureAwait(false);

            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);

            Log.Attached(_logger, route, request.ClientWindowId, Context.ConnectionId, runtime.Runtime is not null, elapsed.TotalMilliseconds, initialChanges.Updates.Length);

            return new UIHubAttachResult
            {
                InitialChanges = _outgoing.StageAttach(initialChanges, runtime.Handle.Session.SessionId, Context.ConnectionId),
                Runtime = runtime.RuntimeId,
                RetentionMilliseconds = (long)_application.Persistence.DisconnectedRetention.TotalMilliseconds
            };
        }
        catch
        {
            if (runtime.Runtime is not null)
                LeaveRuntime();

            throw;
        }
    }

    /// <summary>Whether this connection may attach: one holding no handle may, one holding a handle only to that handle's runtime from its tab.</summary>
    private bool MayAttach(UIViewResolution view, string clientWindowId)
        => !TryGetHandle(out UIHandle? held) || _host.NamesRuntimeOf(held, view, clientWindowId);

    /// <summary>Whether the view resolved for an attach from the held page's tab is of the held page's route, with a controller.</summary>
    private static bool IsRouteOf(UIHandle held, UIViewResolution view, string clientWindowId)
        => string.Equals(held.Instance.WindowId, clientWindowId, StringComparison.Ordinal)
            && view.Route.ControllerType is not null
            && string.Equals(UIRoutePath.Normalize(held.Instance.Navigation.Route), UIRoutePath.Normalize(view.Navigation.Route), StringComparison.Ordinal);

    /// <summary>Whether a cross-route soft navigation from the held tab resolved to the route its fetched markup already shows.</summary>
    private static bool MaySwitchRoute(UIHandle held, UIViewResolution view, string requestedRoute, string clientWindowId)
        => string.Equals(held.Instance.WindowId, clientWindowId, StringComparison.Ordinal)
            && string.Equals(UIRoutePath.Normalize(view.Navigation.Route), requestedRoute, StringComparison.Ordinal);

    /// <summary>
    /// Lets go of the runtime this connection holds as its closing does — its staged values, its handle — the connection staying open
    /// for the next. The background commands the page raised there end once it attaches to the other runtime (the host's page stays).
    /// </summary>
    private void LeaveRuntime()
    {
        if (TryGetHandle(out UIHandle? current))
            Context.Items[SessionIdContextItemKey] = current.Session.SessionId;

        _ = ReleaseRuntime();
        _ = Context.Items.Remove(HandleContextItemKey);
    }

    /// <summary>
    /// What this connection holds of its runtime, let go of — its staged values, its attach — whether the page goes to another runtime
    /// or its connection closes; answers whether a runtime was detached. A background command the page raised keeps running: it lives on
    /// the page's stay on the runtime, which a page attaching again from the same window takes back.
    /// </summary>
    private bool ReleaseRuntime()
    {
        _stagedValues.ReleaseAttach(Context.ConnectionId);

        return _host.DetachRuntime(Context.ConnectionId);
    }

    /// <summary>The handle the attach left on this connection, if it attached.</summary>
    private bool TryGetHandle([NotNullWhen(true)] out UIHandle? handle)
    {
        handle = Context.Items.TryGetValue(HandleContextItemKey, out var value) ? value as UIHandle : null;

        return handle is not null;
    }

    /// <summary>
    /// Reads the session the shell render already issued — the held handle's, where this connection attached already; the hub cannot
    /// write a cookie, so it only ever presents one.
    /// </summary>
    /// <remarks>
    /// The connection is the one the hub's own request describes: the transport's, over the page's origin. The handle's session first, as
    /// <see cref="ReadLiveSessionIdAsync"/> reads it: a sign-in moved it to an id the cookie this connection started with does not name,
    /// and a resync or a switch on the connection would otherwise be answered with a reload.
    /// </remarks>
    private UserSessionInitData CreateSession(string clientWindowId, string? timeZone)
    {
        HttpContext? http = Context.GetHttpContext();

        return new UserSessionInitData
        {
            SessionId = ResolveConnectionSessionId(http),
            ConnectionId = Context.ConnectionId,
            ClientWindowId = clientWindowId,
            Credential = Context.User?.Identity?.IsAuthenticated == true ? Context.User.Identity.Name : null,
            Principal = Context.User,
            Connection = http is null ? UIConnectionInfo.Unknown : WebClientRequest.ReadConnection(http),
            Languages = http is null ? [] : WebClientRequest.ReadLanguages(http),
            TimeZone = timeZone
        };
    }

    /// <summary>The live session id held on this connection, remembered across controller-less routes, or read from the request cookie.</summary>
    private string? ResolveConnectionSessionId(HttpContext? http)
        => TryGetHandle(out UIHandle? held)
            ? held.Session.SessionId
            : Context.Items.TryGetValue(SessionIdContextItemKey, out var stored) && stored is string sessionId
                ? sessionId
                : ReadSessionId(http);

    /// <summary>The session the page's cookie names, or none where the connection has no request or the request no cookie.</summary>
    private string? ReadSessionId(HttpContext? http)
        => http is null ? null : WebClientRequest.ReadSessionId(http, _sessionCookie);

    /// <summary>Zero-work liveness probe used by the client after sleep or network changes to detect half-open sockets immediately.</summary>
    public Task PingAsync()
    {
        Context.ConnectionAborted.ThrowIfCancellationRequested();

        return Task.CompletedTask;
    }

    /// <summary>Records what the page reports of itself — on screen or not, its notification permission — on its connection.</summary>
    /// <remarks>What the client says: it steers whether a notification shows on the screen or the system's, never what is allowed.</remarks>
    public Task ReportClientStateAsync(UIHubClientStateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        UIClientState state = request.ToClientState();

        // A page with no controller holds no handle, and nothing reads what it reports.
        if (TryGetHandle(out UIHandle? handle))
            _host.ReportClientState(handle, state);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Records the theme the client moved to, so the next page render starts in it; written straight to the
    /// session store since a page with no controller has no runtime.
    /// </summary>
    public async Task SetThemeAsync(UIHubSetThemeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Theme);

        UIThemeMode? mode = request.Theme switch
        {
            "light" => UIThemeMode.Light,
            "dark" => UIThemeMode.Dark,
            "auto" => null,
            _ => throw new InvalidOperationException($"Theme '{request.Theme}' is not light, dark or auto.")
        };

        var sessionId = await ReadLiveSessionIdAsync().ConfigureAwait(false);
        UserSessionState? written = sessionId is null
            ? null
            : await _sessions.SetThemeModeAsync(sessionId, mode, Context.ConnectionAborted).ConfigureAwait(false);

        if (written is null)
        {
            // No session to remember it in; the theme still applies for as long as the page lives.
            Log.ThemeNotStored(_logger, request.Theme, Context.ConnectionId);
            return;
        }

        Log.ThemeStored(_logger, request.Theme, Context.ConnectionId);

        await ApplyStoredSessionAsync(written).ConfigureAwait(false);
    }

    /// <summary>
    /// The session the page's cookie names — its handle's, where it attached — where the store holds it and it has not gone idle: the
    /// reading every other one of the session makes, so a page's own switch cannot bring back an unclaimed session past its short timeout.
    /// </summary>
    /// <remarks>The handle's first: a sign-in moved it to an id the cookie this connection started with does not name.</remarks>
    private async ValueTask<string?> ReadLiveSessionIdAsync()
    {
        var sessionId = ResolveConnectionSessionId(Context.GetHttpContext());

        if (string.IsNullOrWhiteSpace(sessionId))
            return null;

        UserSessionState? stored = await _sessions.TryGetAsync(sessionId, Context.ConnectionAborted).ConfigureAwait(false);

        return stored is null || stored.IsIdle(_application.Sessions, DateTime.UtcNow) ? null : sessionId;
    }

    /// <summary>
    /// Makes a session the page stored its connection's — its controller told, where it has one — and reaches the session's other
    /// pages, which follow as the page did.
    /// </summary>
    private async Task ApplyStoredSessionAsync(UserSessionState written)
    {
        if (TryGetHandle(out UIHandle? handle))
            await _host.ApplySessionChangeAsync(handle, written, Context.ConnectionAborted).ConfigureAwait(false);
        else
            await _host.ReachSessionAsync(written, Context.ConnectionAborted).ConfigureAwait(false);
    }

    /// <summary>
    /// Records the colours the page moved to, so the next page render starts in them, and answers the stylesheet they make — the
    /// one a render of the session carries.
    /// </summary>
    /// <remarks>Answered whether or not a session stored them: the page wears them for as long as it lives, as it does a theme.</remarks>
    public async Task<UIHubThemeColorsResult> SetThemeColorsAsync(UIHubSetThemeColorsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.Colors?.Validate();

        var sessionId = await ReadLiveSessionIdAsync().ConfigureAwait(false);
        UserSessionState? written = sessionId is null
            ? null
            : await _sessions.SetThemeColorsAsync(sessionId, request.Colors, Context.ConnectionAborted).ConfigureAwait(false);

        if (written is null)
        {
            Log.ThemeColorsNotStored(_logger, Context.ConnectionId);
        }
        else
        {
            Log.ThemeColorsStored(_logger, Context.ConnectionId);

            await ApplyStoredSessionAsync(written).ConfigureAwait(false);
        }

        return new UIHubThemeColorsResult
        {
            Css = _themeColorsCss?.BuildColorsCss(_application.Theme, request.Colors) ?? string.Empty
        };
    }

    /// <summary>Switches the session to a language the translator lists and answers where its words are.</summary>
    /// <remarks>
    /// The next page renders in it. With a controller, this page's session is refreshed and the controller told as a command would;
    /// without one it switches all the same, as the theme does. Either way the session's other pages under a controller follow.
    /// </remarks>
    public async Task<UIHubLanguageResult> SetLanguageAsync(UIHubSetLanguageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Language);

        EnsureTranslatesInto(request.Language);

        var sessionId = await ReadLiveSessionIdAsync().ConfigureAwait(false);
        UserSessionState? written = sessionId is null
            ? null
            : await _sessions.SetLanguageAsync(sessionId, request.Language, Context.ConnectionAborted).ConfigureAwait(false);

        if (written is null)
        {
            // The page still switches for as long as it lives; the next render reads the session, which never heard of it.
            Log.LanguageNotStored(_logger, request.Language, Context.ConnectionId);
        }
        else
        {
            Log.LanguageStored(_logger, request.Language, Context.ConnectionId);

            await ApplyStoredSessionAsync(written).ConfigureAwait(false);
        }

        WebWordsAsset words = WebWordsEndpoint.Resolve(_application, request.Language, _packageStrings);

        return new UIHubLanguageResult
        {
            Language = words.Language,
            Href = words.Href
        };
    }

    private void EnsureTranslatesInto(string language)
    {
        if (!_application.Translator.HasLanguage(language))
            throw new InvalidOperationException($"Language '{language}' is not one the application translates into.");
    }

    /// <summary>
    /// Answers the words a page's table lacked — a translator that cannot list them all, or a prefixed key missing where missing
    /// words are reported — with each key's plural forms; bounded per call, for a language the translator lists.
    /// </summary>
    public Task<UIHubTranslateResult> TranslateAsync(UIHubTranslateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Language);
        ArgumentNullException.ThrowIfNull(request.Keys);

        EnsureTranslatesInto(request.Language);

        if (request.Keys.Length > MaxTranslateKeys)
            throw new InvalidOperationException($"A page asks for at most {MaxTranslateKeys} words at a time.");

        ITranslator translator = _application.Translator;
        UIWordTable table = translator.ListWords(request.Language);
        Dictionary<string, string> words = [with(StringComparer.Ordinal)];

        foreach (var key in request.Keys)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > MaxTranslateKeyLength)
                continue;

            // Asked for by name, so looked up as a key whatever the prefixes; a miss is recorded where missing words are reported.
            if (translator.Translate(request.Language, key, null) is { } text && !string.Equals(text, key, StringComparison.Ordinal))
                words[key] = text;

            AddPluralForms(translator, table, request.Language, key, words);
        }

        return Task.FromResult(new UIHubTranslateResult
        {
            Language = request.Language,
            Words = words
        });
    }

    /// <summary>
    /// The key's plural forms the translator has: read off its listing, and probed one by one only where it cannot list them all — a
    /// probe, since a form the language does not use is no missing word.
    /// </summary>
    private static void AddPluralForms(ITranslator translator, UIWordTable table, string language, string key, Dictionary<string, string> words)
    {
        for (UIPluralCategory category = UIPluralCategory.Zero; category <= UIPluralCategory.Other; category++)
        {
            var form = UIPluralRules.FormKey(key, category);

            if (table.Words.TryGetValue(form, out var listed))
                words[form] = listed;
            else if (!table.Complete && translator.TryTranslate(language, form, out var text))
                words[form] = text;
        }
    }

    public async Task<UICommandExecutionResult> ProcessEventAsync(UIHubCommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        UIHandle handle = RequireHandle();
        UICommandRequest command = CreateCommandRequest(handle, request);

        command.Validate();

        // The connection's token for an awaited command, which fails with it; a background one keeps the page's stay on the runtime instead.
        UICommandExecutionResult result = await _host
            .ProcessEventAsync(handle, command, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return _outgoing.Stage(result, handle.Session.SessionId, [Context.ConnectionId]);
    }

    /// <summary>The command as the runtime takes it, its keys taken out of the staged value that carried them where they were too large.</summary>
    private UICommandRequest CreateCommandRequest(UIHandle handle, UIHubCommandRequest request)
    {
        var parameters = request.DynamicParameters;

        // Staged by this session; one that expired or is not its own fails the command rather than run it with no keys.
        if (request.DynamicParametersToken is not null && !_stagedValues.TryTakeParameters(handle.Session.SessionId, request.DynamicParametersToken, _application.Security.MaxClientValueElements, out parameters))
            throw new InvalidOperationException("The staged command keys were not found; they may have expired.");

        if (request.SettledComponents is { Length: > 0 } settled && settled.Length > _application.Security.MaxClientValueElements)
            throw new InvalidOperationException("The command names more settled components than the application allows.");

        return new UICommandRequest { EventId = request.EventId, Action = request.Action, DynamicParameters = parameters, RequestId = request.RequestId, SettlesValue = request.SettlesValue, SettledComponents = request.SettledComponents };
    }

    /// <summary>A page holding unsaved work asks before it leaves: answered with what its controller does about it, never pushed.</summary>
    public async Task<UICommandExecutionResult> RequestLeaveAsync(UIHubLeaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        UIHandle handle = RequireHandle();

        UICommandExecutionResult result = await _host
            .RequestLeaveAsync(handle, request.Target, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return _outgoing.Stage(result, handle.Session.SessionId, [Context.ConnectionId]);
    }

    /// <summary>
    /// The reader went back or forward to another entry of this page's route: its controller hears the entry's parameters on the same
    /// runtime, answered and never pushed. Counted in the connection's call budget as every call is.
    /// </summary>
    public async Task<UICommandExecutionResult> NavigateInPlaceAsync(UIHubAddressRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        UIHandle handle = RequireHandle();

        UICommandExecutionResult result = await _host
            .NavigateInPlaceAsync(handle, request.Parameters, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return _outgoing.Stage(result, handle.Session.SessionId, [Context.ConnectionId]);
    }

    /// <summary>The handle the attach left on this connection; a connection that never attached has none to act on.</summary>
    private UIHandle RequireHandle()
        => TryGetHandle(out UIHandle? handle) ? handle : throw new InvalidOperationException($"Web UI connection '{Context.ConnectionId}' is not attached.");

    public async Task<ServerChangeSet> ProcessChangeSetAsync(UIHubChangeSetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Updates);

        UIHandle handle = RequireHandle();

        // Every update is read and every token checked before any token is taken: a token spends once, and a batch failing on its
        // last field must not have burnt its first ones' staged values.
        UIPropertyAddress[] addresses = new UIPropertyAddress[request.Updates.Length];
        HashSet<string>? tokens = null;

        for (var i = 0; i < addresses.Length; i++)
        {
            addresses[i] = ReadAddress(handle, request.Updates[i]);

            // Two updates naming one token would pass the check and then fail on the second take, the first's value spent.
            if (request.Updates[i].ValueToken is string token && !(tokens ??= [with(StringComparer.Ordinal)]).Add(token))
                throw new InvalidOperationException("A staged value is taken once; the change set names it twice.");
        }

        ClientValueUIUpdate[] updates = new ClientValueUIUpdate[addresses.Length];

        for (var i = 0; i < updates.Length; i++)
            updates[i] = CreateClientValueUpdate(handle, request.Updates[i], addresses[i]);

        ServerChangeSet changes = await _host
            .ProcessChangeSetAsync(handle, new ClientChangeSet { Updates = updates }, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return _outgoing.Stage(changes, handle.Session.SessionId, [Context.ConnectionId]);
    }

    /// <summary>The field an update names, once its staged value, if it has one, is known to be there for the taking.</summary>
    private UIPropertyAddress ReadAddress(UIHandle handle, UIHubValueChangeRequest update)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentException.ThrowIfNullOrWhiteSpace(update.PropertyName);

        if (update.ValueToken is not null && !_stagedValues.Holds(handle.Session.SessionId, update.ValueToken))
            throw new InvalidOperationException("The staged value was not found; it may have expired.");

        // The keys of the rows the field stands in, as the page reads them off the field; the runtime takes those its binding reads.
        return new UIPropertyAddress(new UIComponentId(update.ComponentId), update.PropertyName, update.DynamicParameters);
    }

    private ClientValueUIUpdate CreateClientValueUpdate(UIHandle handle, UIHubValueChangeRequest update, UIPropertyAddress address)
    {
        UISecurityOptions security = _application.Security;
        object? value;

        if (update.ValueToken is null)
        {
            value = update.Value is JsonElement element
                ? ObjectToInferredTypesConverter.ToInferredValue(element, security.MaxClientValueElements, security.MaxClientValueDepth)
                : null;
        }
        else if (!_stagedValues.TryTake(handle.Session.SessionId, update.ValueToken, security.MaxClientValueElements, security.MaxClientValueDepth, out value))
        {
            // A large value was staged beside the hub by this session; one that expired or is not its own is a failed update, not null.
            throw new InvalidOperationException("The staged value was not found; it may have expired.");
        }

        return new ClientValueUIUpdate
        {
            Address = address,
            Value = value
        };
    }

    public async Task<ServerChangeSet> RequestItemWindowAsync(UIHubItemWindowRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        UIHandle handle = RequireHandle();

        ServerChangeSet changes = await _host
            .RequestItemWindowAsync(handle, CreateItemWindowRequest(request), Context.ConnectionAborted)
            .ConfigureAwait(false);

        return _outgoing.Stage(changes, handle.Session.SessionId, [Context.ConnectionId]);
    }

    /// <summary>
    /// Reads the anchor by name; the wire carries the four fields flat since an anchor is a union of one meaningful member.
    /// </summary>
    private static UIItemWindowClientRequest CreateItemWindowRequest(UIHubItemWindowRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Anchor);

        if (!Enum.TryParse(request.Anchor, ignoreCase: true, out UIItemAnchorKind kind) || !Enum.IsDefined(kind))
            throw new InvalidOperationException($"Item window anchor '{request.Anchor}' is not supported.");

        UIItemAnchor anchor = kind switch
        {
            UIItemAnchorKind.Start => UIItemAnchor.Start,
            UIItemAnchorKind.End => UIItemAnchor.End,
            UIItemAnchorKind.Offset => UIItemAnchor.At(request.Offset),
            UIItemAnchorKind.Before => UIItemAnchor.Before(request.Key ?? throw new InvalidOperationException("A 'Before' anchor needs an item key.")),
            UIItemAnchorKind.After => UIItemAnchor.After(request.Key ?? throw new InvalidOperationException("An 'After' anchor needs an item key.")),
            _ => throw new UnreachableException()
        };

        return new UIItemWindowClientRequest
        {
            ComponentId = new UIComponentId(request.ComponentId),
            DynamicParameters = request.DynamicParameters ?? [],
            Anchor = anchor,
            // Not clamped: the runtime refuses a count past the bound, as on every host, and a view cannot declare one (its compile refuses it).
            Count = request.Count,
            Mode = request.Extend ? UIItemWindowMode.Extend : UIItemWindowMode.Replace
        };
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        Log.ConnectionClosed(_logger, Context.ConnectionId);
        _metrics.ConnectionClosed();

        if (exception is not null)
        {
            if (IsExpectedTransportDisconnect(exception))
                Log.ConnectionClosedPrematurely(_logger, Context.ConnectionId);
            else
                Log.ConnectionClosedWithException(_logger, exception, Context.ConnectionId);
        }

        if (ReleaseRuntime())
            Log.Detached(_logger, Context.ConnectionId);
        else
            Log.DetachSkipped(_logger, Context.ConnectionId);

        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    private static bool IsExpectedTransportDisconnect(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is WebSocketException { WebSocketErrorCode: WebSocketError.ConnectionClosedPrematurely }
                or ConnectionResetException
                or OperationCanceledException)
            {
                return true;
            }
        }

        return false;
    }
}
