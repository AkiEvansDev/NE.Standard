using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

/// <summary>Describes a file to upload from a client via <see cref="RemoteUIClientTransport.UploadFilesAsync"/>.</summary>
public sealed record UIClientUploadFile(string FileName, byte[] Content, string ContentType = "application/octet-stream");

/// <summary>Describes one uploaded file returned by <c>POST /_ne/files/upload</c>.</summary>
public sealed record UIClientUploadedFileInfo(string FileId, string FileName, string ContentType, long Size);

/// <summary>Describes an upload selection returned by <c>POST /_ne/files/upload</c>.</summary>
public sealed record UIClientUploadSelection(string SelectionId, IReadOnlyList<UIClientUploadedFileInfo> Files);

/// <summary>
/// Remote implementation of <see cref="IUIClientTransport"/> talking to an <c>NE.Standard.UI.Web</c> or <c>NE.Standard.UI.Server</c>
/// host over <c>/_ne/view</c>, <c>/_ne/hub</c>, <c>/_ne/values</c>, <c>/_ne/words</c>, <c>/_ne/session/key</c> and <c>/_ne/files</c>.
/// </summary>
public sealed partial class RemoteUIClientTransport : IUIClientTransport
{
    private const string KnownViewsHeader = "X-NE-Known-Views";
    private const string KnownWordsHeader = "X-NE-Known-Words";
    private static readonly JsonSerializerOptions WireOptions = CreateWireOptions();

    private readonly RemoteUIClientSession _session;
    private readonly HubConnection _hub;
    private readonly RemoteClientTranslator _translator;
    private readonly string? _initialPageId;
    private readonly long? _initialSequence;
    private readonly ServerChangeSet _initialChanges;
    private readonly Action<RemoteUIClientTransport>? _onClose;
    private readonly InboundPushQueue _incoming;
    private readonly Lock _stateSync = new();

    private UIClientPage? _page;
    private string? _runtimeStamp;
    private string? _attachedConnectionId;
    private Task _reconnectTask = Task.CompletedTask;
    private Exception? _fatalFault;
    private bool _attached;
    private bool _closed;

    private RemoteUIClientTransport(
        RemoteUIClientSession session,
        HubConnection hub,
        InboundPushQueue incoming,
        string route,
        string? initialAddress,
        UINavigationRequest initialNavigation,
        CompiledView view,
        bool hasController,
        string language,
        UIThemeMode? themeMode,
        UIThemeColors? themeColors,
        string? initialPageId,
        long? initialSequence,
        ServerChangeSet initialChanges,
        RemoteClientTranslator translator,
        Action<RemoteUIClientTransport>? onClose)
    {
        _session = session;
        _hub = hub;
        _incoming = incoming;
        Route = route;
        InitialAddress = initialAddress;
        InitialNavigation = initialNavigation;
        View = view;
        HasController = hasController;
        Language = language;
        ThemeMode = themeMode;
        ThemeColors = themeColors;
        ClientState = new UIClientState(IsVisible: true, session.NotificationPermission);
        _initialPageId = initialPageId;
        _initialSequence = initialSequence;
        _initialChanges = initialChanges;
        _translator = translator;
        _onClose = onClose;

        _ = _hub.On<PushedServerChangeSet, string?>("ui.changes", OnServerChangesAsync);
        _ = _hub.On<PushedCommandExecutionResult, string?>("ui.commandResult", OnServerCommandResultAsync);
        _hub.Reconnected += OnReconnectedAsync;
    }

    /// <inheritdoc />
    public string InstanceId => _hub.ConnectionId ?? _session.ClientWindowId;

    /// <inheritdoc />
    public string Route { get; }

    /// <inheritdoc />
    public string? InitialAddress { get; }

    /// <inheritdoc />
    public UINavigationRequest InitialNavigation { get; }

    /// <inheritdoc />
    public CompiledView View { get; }

    /// <inheritdoc />
    public string Language { get; private set; }

    /// <inheritdoc />
    public UIThemeMode? ThemeMode { get; private set; }

    /// <inheritdoc />
    public UIThemeColors? ThemeColors { get; private set; }

    /// <inheritdoc />
    public UIClientState ClientState { get; private set; } = UIClientState.Unreported;

    /// <inheritdoc />
    public ITranslator Translator => _translator;

    /// <inheritdoc />
    public bool HasController { get; }

    internal static async Task<RemoteUIClientTransport> ConnectAsync(
        RemoteUIClientSession session,
        string address,
        Action<RemoteUIClientTransport>? onClose,
        CancellationToken cancellationToken)
    {
        var requestPath = $"/_ne/view?address={Uri.EscapeDataString(address)}&windowId={Uri.EscapeDataString(session.ClientWindowId)}";
        if (!string.IsNullOrWhiteSpace(session.TimeZone))
            requestPath += $"&timeZone={Uri.EscapeDataString(session.TimeZone)}";

        using HttpRequestMessage viewRequest = new(HttpMethod.Get, new Uri(requestPath, UriKind.Relative));
        if (session.GetKnownViewsHeader() is { } knownViews)
            _ = viewRequest.Headers.TryAddWithoutValidation(KnownViewsHeader, knownViews);
        if (session.GetKnownWordsHeader() is { } knownWords)
            _ = viewRequest.Headers.TryAddWithoutValidation(KnownWordsHeader, knownWords);

        using HttpResponseMessage response = await session.HttpClient.SendAsync(viewRequest, cancellationToken).ConfigureAwait(false);
        var isJson = string.Equals(response.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase);

        if (!response.IsSuccessStatusCode && (response.StatusCode != System.Net.HttpStatusCode.NotFound || !isJson))
            _ = response.EnsureSuccessStatusCode();

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        if (bytes.Length == 0)
            _ = response.EnsureSuccessStatusCode();

        using JsonDocument doc = JsonDocument.Parse(bytes);
        JsonElement root = doc.RootElement;

        var route = root.GetProperty("route").GetString() ?? "/";
        UINavigationRequest navigation = root.GetProperty("navigation").Deserialize<UINavigationRequest>(WireOptions) ?? new UINavigationRequest { Route = route };
        var hasController = root.GetProperty("hasController").GetBoolean();
        var viewFingerprint = root.TryGetProperty("viewFingerprint", out JsonElement vfEl) && vfEl.ValueKind == JsonValueKind.String
            ? vfEl.GetString()
            : null;
        var wordsVersion = root.TryGetProperty("wordsVersion", out JsonElement wvEl) && wvEl.ValueKind == JsonValueKind.String
            ? wvEl.GetString()
            : null;
        var language = root.GetProperty("language").GetString() ?? "en";
        var defaultLanguage = root.TryGetProperty("defaultLanguage", out JsonElement defLangEl) && defLangEl.ValueKind == JsonValueKind.String
            ? defLangEl.GetString() ?? language
            : language;
        var languages = root.TryGetProperty("languages", out JsonElement langsEl) && langsEl.ValueKind == JsonValueKind.Array
            ? langsEl.Deserialize<string[]>(WireOptions) ?? [defaultLanguage, language]
            : [defaultLanguage, language];
        UIThemeMode? themeMode = root.TryGetProperty("themeMode", out JsonElement tmEl) && tmEl.ValueKind != JsonValueKind.Null
            ? tmEl.Deserialize<UIThemeMode>(WireOptions)
            : null;
        UIThemeColors? themeColors = root.TryGetProperty("themeColors", out JsonElement tcEl) && tcEl.ValueKind != JsonValueKind.Null
            ? tcEl.Deserialize<UIThemeColors>(WireOptions)
            : null;
        var pageId = root.TryGetProperty("pageId", out JsonElement pidEl) ? pidEl.GetString() : null;
        long? sequence = root.TryGetProperty("sequence", out JsonElement seqEl) && seqEl.ValueKind == JsonValueKind.Number
            ? seqEl.GetInt64()
            : null;
        ServerChangeSet initialChanges = root.TryGetProperty("changes", out JsonElement chEl)
            ? chEl.Deserialize<ServerChangeSet>(WireOptions) ?? ServerChangeSet.Empty
            : ServerChangeSet.Empty;

        RemoteClientTranslator translator = new(defaultLanguage, languages);
        if (root.TryGetProperty("words", out JsonElement wordsEl))
        {
            CachedRemoteWordTable parsedWords = RemoteClientTranslator.ParseWords(wordsEl, defaultLanguage, wordsVersion);
            session.CacheWords(parsedWords);
            translator.LoadCachedWords(parsedWords);
        }
        else if (wordsVersion is not null
            && (session.TryGetCachedWords(language, wordsVersion, out CachedRemoteWordTable? cachedWords)
                || session.TryGetCachedWords(defaultLanguage, wordsVersion, out cachedWords)))
        {
            translator.LoadCachedWords(cachedWords);
        }

        var initialAddress = root.TryGetProperty("address", out JsonElement addrEl) && addrEl.ValueKind == JsonValueKind.String
            ? addrEl.GetString()
            : address;

        CompiledView view;
        if (root.TryGetProperty("view", out JsonElement viewEl))
        {
            view = CompiledViewWireSerializer.Read(viewEl);
            if (viewFingerprint is not null)
                session.CacheView(viewFingerprint, view);
        }
        else if (viewFingerprint is not null && session.TryGetCachedView(viewFingerprint, out CompiledView? cachedView))
        {
            view = cachedView;
        }
        else
        {
            throw new JsonException("View response omitted 'view' without a cached view fingerprint.");
        }

        InboundPushQueue incoming = new();
        HubConnection hub = BuildHubConnection(session, incoming);
        RemoteUIClientTransport transport = new(
            session,
            hub,
            incoming,
            route,
            initialAddress,
            navigation,
            view,
            hasController,
            language,
            themeMode,
            themeColors,
            pageId,
            sequence,
            initialChanges,
            translator,
            onClose
        );

        try
        {
            Task startHub = hub.StartAsync(cancellationToken);
            var targetLanguage = LanguageFor(translator, language);
            HashSet<string>? candidates = transport.CollectViewWordCandidates(targetLanguage);

            await startHub.ConfigureAwait(false);
            if (candidates is { Count: > 0 })
                await transport.FetchMissingWordsCoreAsync(targetLanguage, candidates, cancellationToken).ConfigureAwait(false);

            return transport;
        }
        catch
        {
            await hub.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static string LanguageFor(RemoteClientTranslator translator, string language)
        => translator.HasLanguage(language) ? language : translator.DefaultLanguage;

    private static HubConnection BuildHubConnection(RemoteUIClientSession session, InboundPushQueue incoming)
    {
        Uri hubUri = new(session.BaseAddress, "/_ne/hub");
        HubConnectionBuilder builder = new();
        void Configure(HttpConnectionOptions options)
        {
            options.HttpMessageHandlerFactory = _ => session.CreateMessageHandler();
        }

        IHubConnectionBuilder configured = session.TransportType is { } transportType
            ? builder.WithUrl(hubUri, transportType, Configure)
            : builder.WithUrl(hubUri, Configure);

        return configured
            .WithStatefulReconnect()
            .WithAutomaticReconnect(RetentionRetryPolicy.Instance)
            .AddJsonProtocol(protocol =>
            {
                UIWireJson.Apply(protocol.PayloadSerializerOptions);
                protocol.PayloadSerializerOptions.Converters.Add(new PushedServerChangeSetJsonConverter(incoming));
                protocol.PayloadSerializerOptions.Converters.Add(new PushedCommandExecutionResultJsonConverter(incoming));
                protocol.PayloadSerializerOptions.Converters.Add(new RemoteUICommandResultJsonConverter());
                protocol.PayloadSerializerOptions.Converters.Add(new RemoteHubClientEffectJsonConverter(session));
                protocol.PayloadSerializerOptions.Converters.Add(new ObjectToInferredTypesConverter());
            })
            .Build();
    }

    private sealed class RetentionRetryPolicy : IRetryPolicy
    {
        public static RetentionRetryPolicy Instance { get; } = new();

        private static readonly TimeSpan RetentionWindow = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

        public TimeSpan? NextRetryDelay(RetryContext retryContext)
        {
            if (retryContext.ElapsedTime >= RetentionWindow)
                return null;

            if (retryContext.PreviousRetryCount == 0)
                return TimeSpan.Zero;

            var seconds = Math.Min(MaxDelay.TotalSeconds, Math.Pow(2, Math.Min(retryContext.PreviousRetryCount - 1, 5)));
            TimeSpan remaining = RetentionWindow - retryContext.ElapsedTime;

            return TimeSpan.FromSeconds(seconds) <= remaining ? TimeSpan.FromSeconds(seconds) : remaining;
        }
    }

    internal void BindPage(UIClientPage page)
        => _page = page;

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SignalR swallows Reconnected event exceptions; capture any fatal reload fault so subsequent client calls surface it.")]
    private async Task OnReconnectedAsync(string? connectionId)
    {
        if (_closed || _page is not { } page)
            return;

        string? attachedId;
        lock (_stateSync)
            attachedId = _attachedConnectionId;

        // Stateful reconnect kept the same connection id and hub handle on the server: no re-attach or full resync is needed.
        if (connectionId is not null && string.Equals(connectionId, attachedId, StringComparison.Ordinal))
            return;

        Task previous;
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_stateSync)
        {
            previous = _reconnectTask;
            _reconnectTask = gate.Task;
        }

        try
        {
            await previous.ConfigureAwait(false);
            if (_closed)
                return;

            await page.ReceivePushedAsync(new ServerChangeSet { Updates = [new ServerFullResyncUIUpdate()] }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RecordFatalFault(ex);
        }
        finally
        {
            _ = gate.TrySetResult();
        }
    }

    private async Task EnsureReadyAsync(CancellationToken cancellationToken)
    {
        Task reconnect;

        lock (_stateSync)
            reconnect = _reconnectTask;

        if (!reconnect.IsCompleted)
            await reconnect.WaitAsync(cancellationToken).ConfigureAwait(false);

        ThrowIfFaulted();
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SignalR drops unhandled hub handler exceptions; record any fault so subsequent client operations surface it.")]
    private async Task OnServerChangesAsync(PushedServerChangeSet pushed, string? runtimeStamp)
    {
        try
        {
            await pushed.Ticket.Predecessor.ConfigureAwait(false);
            if (_closed || HasFatalFault())
                return;

            if (!IsStaleStamp(runtimeStamp))
                await ApplyPushedChangesAsync(pushed.Changes).ConfigureAwait(false);
        }
        catch (Exception ex) when (!_closed)
        {
            RecordFatalFault(ex);
        }
        finally
        {
            _ = pushed.Ticket.Applied.TrySetResult();
        }
    }

    private async Task ApplyPushedChangesAsync(ServerChangeSet changes)
    {
        ServerChangeSet resolved = await ResolveStagedUpdatesAsync(changes, CancellationToken.None).ConfigureAwait(false);
        await PrefetchChangeSetWordsAsync(resolved, CancellationToken.None).ConfigureAwait(false);
        _page?.Receive(resolved);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "SignalR drops unhandled hub handler exceptions; record any fault so subsequent client operations surface it.")]
    private async Task OnServerCommandResultAsync(PushedCommandExecutionResult pushed, string? runtimeStamp)
    {
        try
        {
            await pushed.Ticket.Predecessor.ConfigureAwait(false);
            if (_closed || HasFatalFault())
            {
                CancelSessionKeyRotations(pushed.Result);
                return;
            }

            if (IsStaleStamp(runtimeStamp))
            {
                await TradeOnlySessionKeysAsync(pushed.Result, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            await ApplyPushedCommandResultAsync(pushed.Result).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CancelSessionKeyRotations(pushed.Result);
            if (!_closed)
                RecordFatalFault(ex);
        }
        finally
        {
            _ = pushed.Ticket.Applied.TrySetResult();
        }
    }

    private async Task ApplyPushedCommandResultAsync(UICommandExecutionResult result)
    {
        (UICommandExecutionResult resolved, var onlySessionKey) = await PrepareCommandResultAsync(result, CancellationToken.None).ConfigureAwait(false);
        if (onlySessionKey && resolved.Changes.Updates.Length == 0 && resolved.RequestId is null)
            return;

        _page?.Receive(resolved);
    }

    private bool HasFatalFault()
    {
        lock (_stateSync)
            return _fatalFault is not null;
    }

    internal void RecordFatalFault(Exception exception)
    {
        if (_closed)
            return;

        lock (_stateSync)
            _fatalFault ??= exception;

        _page?.CancelPendingCommands(exception);
    }

    private void ThrowIfFaulted()
    {
        Exception? fault;
        lock (_stateSync)
            fault = _fatalFault;

        if (fault is not null)
            ExceptionDispatchInfo.Capture(fault).Throw();
    }

    private bool IsStaleStamp(string? runtimeStamp)
        => runtimeStamp is not null && _runtimeStamp is not null && !string.Equals(runtimeStamp, _runtimeStamp, StringComparison.Ordinal);

    /// <inheritdoc />
    public TController Controller<TController>() where TController : class
        => throw new NotSupportedException("Controller<TController>() is only available on in-process transports.");

    /// <inheritdoc />
    public async Task<ServerChangeSet> BuildAttachChangesAsync(UIBindingId[] bindingIds, CancellationToken cancellationToken = default)
    {
        if (!_attached)
        {
            _attached = true;
            UIHubAttachResult firstAttach = await _hub.InvokeAsync<UIHubAttachResult>(
                "AttachAsync",
                new UIHubAttachRequest
                {
                    ClientWindowId = _session.ClientWindowId,
                    Route = InitialNavigation.Route,
                    Parameters = InitialNavigation.Parameters,
                    PageId = _initialPageId,
                    View = View.Fingerprint,
                    Since = _initialSequence,
                    TimeZone = _session.TimeZone,
                    ClientState = UIHubClientStateRequest.FromClientState(ClientState)
                },
                cancellationToken
            ).ConfigureAwait(false);

            if (firstAttach.Reload)
                throw new InvalidOperationException($"The server requested a page reload for '{Route}' before the hub attached; reopen the page.");

            RecordAttached(firstAttach.Runtime);
            ServerChangeSet hydrated = await ResolveStagedUpdatesAsync(_initialChanges, cancellationToken, allowResyncFallback: false).ConfigureAwait(false);
            ServerChangeSet delta = await ResolveStagedUpdatesAsync(firstAttach.InitialChanges, cancellationToken, allowResyncFallback: false).ConfigureAwait(false);
            ServerChangeSet combined = delta.Updates.Length == 0
                ? hydrated
                : hydrated.Updates.Length == 0
                    ? delta
                    : new ServerChangeSet { Updates = [.. hydrated.Updates, .. delta.Updates] };

            await PrefetchChangeSetWordsAsync(combined, cancellationToken).ConfigureAwait(false);
            return combined;
        }

        UINavigationRequest currentNav = _page?.Navigation ?? InitialNavigation;
        UIHubAttachResult resyncAttach = await InvokeResyncAttachAsync(currentNav, cancellationToken).ConfigureAwait(false);

        if (resyncAttach.Fresh)
        {
            _page?.ResetForFreshRuntime();
            _runtimeStamp = null;
            resyncAttach = await InvokeResyncAttachAsync(currentNav, cancellationToken).ConfigureAwait(false);
        }

        RecordAttached(resyncAttach.Runtime ?? _runtimeStamp);
        ServerChangeSet resynced = await ResolveStagedUpdatesAsync(resyncAttach.InitialChanges, cancellationToken, allowResyncFallback: false).ConfigureAwait(false);
        await PrefetchChangeSetWordsAsync(resynced, cancellationToken).ConfigureAwait(false);
        return resynced;
    }

    private void RecordAttached(string? runtimeStamp)
    {
        _runtimeStamp = runtimeStamp;
        lock (_stateSync)
        {
            _attachedConnectionId = _hub.ConnectionId;
            _fatalFault = null;
        }
    }

    private async Task<UIHubAttachResult> InvokeResyncAttachAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        UIHubAttachResult result = await _hub.InvokeAsync<UIHubAttachResult>(
            "AttachAsync",
            new UIHubAttachRequest
            {
                ClientWindowId = _session.ClientWindowId,
                Route = navigation.Route,
                Parameters = navigation.Parameters,
                View = View.Fingerprint,
                Runtime = _runtimeStamp,
                TimeZone = _session.TimeZone,
                ClientState = UIHubClientStateRequest.FromClientState(ClientState)
            },
            cancellationToken
        ).ConfigureAwait(false);

        if (result.Reload)
            throw new InvalidOperationException($"The server requested a page reload for '{navigation.Route}'; reopen the page.");

        return result;
    }

    private static JsonSerializerOptions CreateWireOptions()
    {
        JsonSerializerOptions options = UIWireJson.CreateOptions();
        options.Converters.Add(new RemoteUICommandResultJsonConverter());
        options.Converters.Add(new UIHubClientEffectJsonConverter());
        options.Converters.Add(new ObjectToInferredTypesConverter());
        return options;
    }

    private sealed record InboundPushTicket(Task Predecessor, TaskCompletionSource Applied);

    private sealed class InboundPushQueue
    {
        private readonly Lock _sync = new();
        private Task _tail = Task.CompletedTask;

        public Task Tail
        {
            get
            {
                lock (_sync)
                    return _tail;
            }
        }

        public InboundPushTicket Enqueue()
        {
            TaskCompletionSource applied = new(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sync)
            {
                Task predecessor = _tail;
                _tail = applied.Task;
                return new InboundPushTicket(predecessor, applied);
            }
        }
    }

    private sealed record PushedServerChangeSet(ServerChangeSet Changes, InboundPushTicket Ticket);

    private sealed record PushedCommandExecutionResult(UICommandExecutionResult Result, InboundPushTicket Ticket);

    private sealed class PushedServerChangeSetJsonConverter(InboundPushQueue incoming) : JsonConverter<PushedServerChangeSet>
    {
        public override PushedServerChangeSet? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            ServerChangeSet changes = JsonSerializer.Deserialize<ServerChangeSet>(ref reader, options) ?? ServerChangeSet.Empty;
            return new PushedServerChangeSet(changes, incoming.Enqueue());
        }

        public override void Write(Utf8JsonWriter writer, PushedServerChangeSet value, JsonSerializerOptions options)
            => JsonSerializer.Serialize(writer, value.Changes, options);
    }

    private sealed class PushedCommandExecutionResultJsonConverter(InboundPushQueue incoming) : JsonConverter<PushedCommandExecutionResult>
    {
        public override PushedCommandExecutionResult? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            UICommandExecutionResult result = JsonSerializer.Deserialize<UICommandExecutionResult>(ref reader, options)
                ?? throw new JsonException("Pushed command execution result was null.");
            return new PushedCommandExecutionResult(result, incoming.Enqueue());
        }

        public override void Write(Utf8JsonWriter writer, PushedCommandExecutionResult value, JsonSerializerOptions options)
            => JsonSerializer.Serialize(writer, value.Result, options);
    }

    private sealed class RemoteHubClientEffectJsonConverter(RemoteUIClientSession session) : JsonConverter<ClientEffect>
    {
        private readonly UIHubClientEffectJsonConverter _inner = new();

        public override ClientEffect? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            ClientEffect? effect = _inner.Read(ref reader, typeToConvert, options);
            if (effect is UISessionKeyWireEffect sessionKey)
                session.ArmSessionKeyRotation(sessionKey.Token);

            return effect;
        }

        public override void Write(Utf8JsonWriter writer, ClientEffect value, JsonSerializerOptions options)
            => _inner.Write(writer, value, options);
    }

    private sealed class RemoteUICommandResultJsonConverter : JsonConverter<UICommandResult>
    {
        public override UICommandResult? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return null;

            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            JsonElement root = doc.RootElement;

            var success = !root.TryGetProperty("success", out JsonElement successEl)
                || successEl.ValueKind != JsonValueKind.False;

            var error = root.TryGetProperty("error", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.String
                ? errEl.GetString()
                : null;

            ClientEffect[]? effects = root.TryGetProperty("effects", out JsonElement effectsEl) && effectsEl.ValueKind == JsonValueKind.Array
                ? effectsEl.Deserialize<ClientEffect[]>(options)
                : null;

            return success
                ? UICommandResult.Ok(effects)
                : UICommandResult.Fail(error ?? "Command failed.", effects);
        }

        public override void Write(Utf8JsonWriter writer, UICommandResult value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteBoolean("success", value.Success);
            writer.WritePropertyName("effects");
            JsonSerializer.Serialize(writer, value.Effects, options);
            if (value.Error is not null)
                writer.WriteString("error", value.Error);
            writer.WriteEndObject();
        }
    }
}
