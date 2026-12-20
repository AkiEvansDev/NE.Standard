using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Connections;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Shell.Runtime;

namespace NE.Standard.UI.Client;

/// <summary>
/// Represents a remote C# client session talking to an <c>NE.Standard.UI.Web</c> or <c>NE.Standard.UI.Server</c>
/// host over HTTP and SignalR.
/// </summary>
public sealed class RemoteUIClientSession : IAsyncDisposable, IDisposable
{
    private const int MaxCachedViews = 32;
    private const int MaxCachedWords = 16;
    private static readonly HttpRequestOptionsKey<bool> BypassSessionKeyGate = new("NE.Standard.UI.BypassSessionKeyGate");

    private readonly Func<HttpMessageHandler>? _handlerFactory;
    private readonly SocketsHttpHandler? _sharedSocketHandler;
    private readonly ConcurrentDictionary<string, CompiledView> _cachedViews = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CachedRemoteWordTable> _cachedWords = new(StringComparer.Ordinal);
    private readonly List<RemoteUIClientTransport> _transports = [];
    private readonly Dictionary<string, ArmedSessionRotation> _armedRotations = [with(StringComparer.Ordinal)];
    private readonly Lock _rotationSync = new();
    private Task _sessionKeyRotation = Task.CompletedTask;
    private bool _disposed;

    /// <summary>Initializes a new remote client session for <paramref name="baseAddress"/>.</summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "HttpClient and RemoteUIClientSession own and dispose the created HTTP handlers.")]
    public RemoteUIClientSession(Uri baseAddress, Func<HttpMessageHandler>? handlerFactory = null, HttpTransportType? transportType = null)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);

        BaseAddress = baseAddress;
        _handlerFactory = handlerFactory;
        _sharedSocketHandler = handlerFactory is null
            ? new SocketsHttpHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All
            }
            : null;
        TransportType = transportType;
        ClientWindowId = Guid.NewGuid().ToString("N");
        Cookies = new CookieContainer();
        HttpClient = new HttpClient(CreateMessageHandler(), disposeHandler: true)
        {
            BaseAddress = baseAddress
        };
    }

    /// <summary>Gets the base address of the server.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Gets the client window identifier shared across pages opened in this session window.</summary>
    public string ClientWindowId { get; }

    /// <summary>Gets the cookie container holding the session cookie across HTTP and SignalR requests.</summary>
    public CookieContainer Cookies { get; }

    /// <summary>Gets the HTTP client configured with this session's base address and cookies.</summary>
    public HttpClient HttpClient { get; }

    /// <summary>Gets the optional SignalR HTTP transport type override.</summary>
    public HttpTransportType? TransportType { get; }

    /// <summary>Gets or sets the IANA time zone identifier reported to the server when opening and attaching pages.</summary>
    public string? TimeZone { get; set; } = DefaultTimeZone();

    /// <summary>Gets or sets the initial notification permission reported when attaching pages in this session.</summary>
    public UINotificationPermission NotificationPermission { get; set; } = UINotificationPermission.Unsupported;

    private static string? DefaultTimeZone()
        => TimeZoneInfo.Local.HasIanaId
            ? TimeZoneInfo.Local.Id
            : TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var ianaId) ? ianaId : null;

    /// <summary>Opens a remote <see cref="UIClientPage"/> for <paramref name="address"/> and attaches it to the server hub.</summary>
    public async Task<UIClientPage> OpenPageAsync(string address = "/", IUIClientStorageProvider? storage = null, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        RemoteUIClientTransport transport = await RemoteUIClientTransport
            .ConnectAsync(this, address, RemoveTransport, cancellationToken)
            .ConfigureAwait(false);

        lock (_transports)
            _transports.Add(transport);

        try
        {
            UIClientPage page = new(transport, storage);
            transport.BindPage(page);
            await page.StartAsync(cancellationToken).ConfigureAwait(false);
            return page;
        }
        catch
        {
            await transport.CloseAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    internal void ArmSessionKeyRotation(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        lock (_rotationSync)
        {
            if (_disposed || _armedRotations.ContainsKey(token))
                return;

            Task previous = _sessionKeyRotation;
            TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _sessionKeyRotation = completion.Task;
            _armedRotations[token] = new ArmedSessionRotation(previous, completion);
        }
    }

    internal void CancelArmedSessionKeyRotation(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        ArmedSessionRotation? armed;
        lock (_rotationSync)
            _ = _armedRotations.Remove(token, out armed);

        if (armed is not null)
            _ = armed.Completion.TrySetResult();
    }

    internal async Task TradeSessionKeyAsync(string token, byte[] body, CancellationToken cancellationToken)
    {
        Task previous;
        TaskCompletionSource next;

        lock (_rotationSync)
        {
            if (_armedRotations.Remove(token, out ArmedSessionRotation? armed))
            {
                previous = armed.Previous;
                next = armed.Completion;
            }
            else
            {
                previous = _sessionKeyRotation;
                next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _sessionKeyRotation = next.Task;
            }
        }

        try
        {
            await previous.WaitAsync(cancellationToken).ConfigureAwait(false);
            using ByteArrayContent content = new(body);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/_ne/session/key", UriKind.Relative))
            {
                Content = content
            };
            request.Options.Set(BypassSessionKeyGate, true);

            using HttpResponseMessage response = await HttpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            _ = response.EnsureSuccessStatusCode();
        }
        finally
        {
            _ = next.TrySetResult();
        }
    }

    internal Task WaitForSessionKeyRotationAsync(CancellationToken cancellationToken)
    {
        Task pending;
        lock (_rotationSync)
            pending = _sessionKeyRotation;

        return pending.IsCompletedSuccessfully ? Task.CompletedTask : pending.WaitAsync(cancellationToken);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "DelegatingHandler owns and disposes the inner HttpMessageHandler.")]
    internal HttpMessageHandler CreateMessageHandler()
    {
        HttpMessageHandler inner = _handlerFactory is not null
            ? _handlerFactory()
            : new NonOwningSocketHandler(_sharedSocketHandler!);

        return new CookieTrackingHandler(this, Cookies, BaseAddress, inner);
    }

    internal string? GetKnownViewsHeader()
        => _cachedViews.IsEmpty ? null : string.Join(",", _cachedViews.Keys);

    internal bool TryGetCachedView(string fingerprint, [NotNullWhen(true)] out CompiledView? view)
        => _cachedViews.TryGetValue(fingerprint, out view);

    internal void CacheView(string fingerprint, CompiledView view)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            return;

        if (_cachedViews.Count >= MaxCachedViews && !_cachedViews.ContainsKey(fingerprint))
            _cachedViews.Clear();

        _cachedViews[fingerprint] = view;
    }

    internal string? GetKnownWordsHeader()
        => _cachedWords.IsEmpty ? null : string.Join(",", _cachedWords.Keys);

    internal bool TryGetCachedWords(string language, string version, [NotNullWhen(true)] out CachedRemoteWordTable? table)
        => _cachedWords.TryGetValue($"{language}:{version}", out table);

    internal void CacheWords(CachedRemoteWordTable table)
    {
        if (string.IsNullOrWhiteSpace(table.Language) || string.IsNullOrWhiteSpace(table.Version))
            return;

        var key = $"{table.Language}:{table.Version}";
        if (_cachedWords.Count >= MaxCachedWords && !_cachedWords.ContainsKey(key))
            _cachedWords.Clear();

        _cachedWords[key] = table;
    }

    private void RemoveTransport(RemoteUIClientTransport transport)
    {
        lock (_transports)
            _ = _transports.Remove(transport);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;
        ReleaseArmedRotations();

        RemoteUIClientTransport[] active;
        lock (_transports)
        {
            active = [.. _transports];
            _transports.Clear();
        }

        for (var i = 0; i < active.Length; i++)
            await active[i].CloseAsync(CancellationToken.None).ConfigureAwait(false);

        HttpClient.Dispose();
        _sharedSocketHandler?.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ReleaseArmedRotations();

        RemoteUIClientTransport[] active;
        lock (_transports)
        {
            active = [.. _transports];
            _transports.Clear();
        }

        if (active.Length == 0)
        {
            HttpClient.Dispose();
            _sharedSocketHandler?.Dispose();
            return;
        }

        _ = CloseAndDisposeAsync(active, HttpClient, _sharedSocketHandler);
    }

    private void ReleaseArmedRotations()
    {
        ArmedSessionRotation[] pending;
        lock (_rotationSync)
        {
            pending = [.. _armedRotations.Values];
            _armedRotations.Clear();
        }

        for (var i = 0; i < pending.Length; i++)
            _ = pending[i].Completion.TrySetResult();
    }

    private sealed record ArmedSessionRotation(Task Previous, TaskCompletionSource Completion);

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best-effort background close during synchronous Dispose must not fault unobserved tasks.")]
    private static async Task CloseAndDisposeAsync(RemoteUIClientTransport[] active, HttpClient httpClient, SocketsHttpHandler? sharedSocketHandler)
    {
        try
        {
            for (var i = 0; i < active.Length; i++)
            {
                try
                {
                    await active[i].CloseAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                }
            }
        }
        finally
        {
            httpClient.Dispose();
            sharedSocketHandler?.Dispose();
        }
    }

    private sealed class NonOwningSocketHandler(SocketsHttpHandler shared) : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _invoker = new(shared, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _invoker.SendAsync(request, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _invoker.Dispose();

            base.Dispose(disposing);
        }
    }

    private sealed class CookieTrackingHandler(RemoteUIClientSession session, CookieContainer cookies, Uri baseAddress, HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        private readonly Lock _sync = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri requestUri = request.RequestUri is null
                ? baseAddress
                : request.RequestUri.IsAbsoluteUri ? request.RequestUri : new Uri(baseAddress, request.RequestUri);

            if (!IsSameOrigin(baseAddress, requestUri))
                throw new InvalidOperationException($"Refusing to send session request to foreign origin '{requestUri.GetLeftPart(UriPartial.Authority)}'.");

            if (!request.Options.TryGetValue(BypassSessionKeyGate, out var bypass) || !bypass)
                await session.WaitForSessionKeyRotationAsync(cancellationToken).ConfigureAwait(false);

            lock (_sync)
            {
                var cookieHeader = cookies.GetCookieHeader(requestUri);
                if (!string.IsNullOrEmpty(cookieHeader))
                {
                    _ = request.Headers.Remove("Cookie");
                    _ = request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
                }
            }

            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookieHeaders))
            {
                lock (_sync)
                {
                    foreach (var header in setCookieHeaders)
                        cookies.SetCookies(requestUri, header);
                }
            }

            return response;
        }

        private static bool IsSameOrigin(Uri expected, Uri candidate)
            => Uri.Compare(expected, candidate, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
    }
}

internal sealed record CachedRemoteWordTable(
    string Language,
    string Version,
    FrozenDictionary<string, string> Words,
    bool Complete,
    string[] Prefixes,
    bool ReportMissing);
