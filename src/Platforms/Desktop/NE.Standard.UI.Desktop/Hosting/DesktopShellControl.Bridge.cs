using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Files;

namespace NE.Standard.UI.Desktop.Hosting;

public sealed partial class DesktopShellControl
{
    private static readonly JsonSerializerOptions BridgeJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string BuildDesktopBridgeScript(bool includeLocalTransfers, bool initiallyVisible)
    {
        var initialVisibleLiteral = initiallyVisible ? "true" : "false";
        var includeTransfersLiteral = includeLocalTransfers ? "true" : "false";

        return $$"""
            (() => {
                if (window !== window.top) return;
                const webview = window.chrome?.webview;
                if (!webview) return;

                let nextId = 0;
                const pageEpoch = typeof crypto?.randomUUID === "function"
                    ? crypto.randomUUID()
                    : `${Date.now()}-${Math.random()}`;
                const pending = new Map();
                const notificationClicks = new Map();

                window.__neDesktopVisible = {{initialVisibleLiteral}};

                webview.addEventListener("message", event => {
                    const data = typeof event.data === "string" ? JSON.parse(event.data) : event.data;
                    if (!data || typeof data !== "object") return;

                    if (data.type === "desktop-visibility") {
                        const next = Boolean(data.visible);
                        if (window.__neDesktopVisible !== next) {
                            window.__neDesktopVisible = next;
                            document.dispatchEvent(new Event("visibilitychange"));
                        }
                        return;
                    }

                    if (data.type === "notification-clicked" && data.pageEpoch === pageEpoch && typeof data.pageNotificationId === "number") {
                        const onClick = notificationClicks.get(data.pageNotificationId);
                        if (onClick) {
                            notificationClicks.delete(data.pageNotificationId);
                            onClick();
                        }
                        return;
                    }

                    if (data.type === "notification-closed" && data.pageEpoch === pageEpoch && typeof data.pageNotificationId === "number") {
                        notificationClicks.delete(data.pageNotificationId);
                        return;
                    }

                    if (data.type === "confirm-close" && typeof data.requestId === "number") {
                        webview.postMessage(JSON.stringify({ type: "confirm-close-ack", requestId: data.requestId }));
                        const runtime = window.__neStandardUIRuntime;
                        if (!runtime || typeof runtime.confirmCloseAsync !== "function") {
                            const allowClose = window.dispatchEvent(new Event("beforeunload", { cancelable: true })) !== false;
                            webview.postMessage(JSON.stringify({ type: "confirm-close-reply", requestId: data.requestId, allowClose }));
                            return;
                        }
                        Promise.resolve(runtime.confirmCloseAsync()).then(
                            allowClose => webview.postMessage(JSON.stringify({ type: "confirm-close-reply", requestId: data.requestId, allowClose: Boolean(allowClose) })),
                            () => webview.postMessage(JSON.stringify({ type: "confirm-close-reply", requestId: data.requestId, allowClose: true }))
                        );
                        return;
                    }

                    if (typeof data.requestId !== "number") return;
                    const waiter = pending.get(data.requestId);
                    if (!waiter) return;
                    pending.delete(data.requestId);
                    if (data.error) waiter.reject(new Error(data.error));
                    else waiter.resolve(data);
                });

                window.__neDesktopShowNotification = (request, onClick) => new Promise(resolve => {
                    const requestId = ++nextId;
                    if (typeof onClick === "function")
                        notificationClicks.set(requestId, onClick);

                    pending.set(requestId, {
                        resolve: data => {
                            if (!data.handled) notificationClicks.delete(requestId);
                            resolve(Boolean(data.handled));
                        },
                        reject: () => {
                            notificationClicks.delete(requestId);
                            resolve(false);
                        }
                    });

                    try {
                        webview.postMessage(JSON.stringify({
                            type: "system-notification",
                            requestId,
                            pageEpoch,
                            title: request?.title ?? "",
                            body: request?.body ?? null,
                            tag: request?.tag ?? "",
                            bringTo: typeof request?.bringTo === "string" ? request.bringTo : null,
                            silent: Boolean(request?.silent),
                            requireInteraction: Boolean(request?.requireInteraction)
                        }));
                    } catch {
                        pending.delete(requestId);
                        notificationClicks.delete(requestId);
                        resolve(false);
                    }
                });

                if ({{includeTransfersLiteral}}) {
                    if (typeof webview.postMessageWithAdditionalObjects === "function") {
                        window.__neDesktopUploadFiles = files => new Promise((resolve, reject) => {
                            const list = Array.from(files ?? []);
                            if (list.length === 0) {
                                resolve(null);
                                return;
                            }
                            const requestId = ++nextId;
                            const meta = list.map(f => ({ name: f.name ?? "", type: f.type ?? "" }));
                            pending.set(requestId, {
                                resolve: data => resolve(data.handled && data.selectionId ? { selectionId: data.selectionId } : null),
                                reject
                            });
                            try {
                                webview.postMessageWithAdditionalObjects(JSON.stringify({ type: "local-upload", requestId, files: meta }), list);
                            } catch {
                                pending.delete(requestId);
                                resolve(null);
                            }
                        });
                    }

                    window.__neDesktopDownloadFile = (requestPath, fileName) => new Promise(resolve => {
                        let url;
                        try {
                            url = new URL(requestPath, window.location.href);
                        } catch {
                            resolve(false);
                            return;
                        }
                        if (url.origin !== window.location.origin) {
                            resolve(false);
                            return;
                        }
                        const prefix = "/_ne/files/";
                        if (!url.pathname.startsWith(prefix)) {
                            resolve(false);
                            return;
                        }
                        const token = url.pathname.slice(prefix.length);
                        if (!token || token.includes("/")) {
                            resolve(false);
                            return;
                        }
                        const requestId = ++nextId;
                        pending.set(requestId, {
                            resolve: data => resolve(Boolean(data.handled)),
                            reject: () => resolve(false)
                        });
                        webview.postMessage(JSON.stringify({ type: "local-download", requestId, url: url.href, token: decodeURIComponent(token), fileName: fileName ?? "" }));
                    });
                }
            })();
            """;
    }

    private async Task GrantNotificationPermissionsAsync(CoreWebView2 core)
    {
        await core.Profile
            .SetPermissionStateAsync(CoreWebView2PermissionKind.Notifications, Host.BrowserBaseUri.GetLeftPart(UriPartial.Authority), CoreWebView2PermissionState.Allow)
            .ConfigureAwait(true);

        if (!DesktopWebHost.MatchesOrigin(Host.BaseUri, Host.BrowserBaseUri))
        {
            await core.Profile
                .SetPermissionStateAsync(CoreWebView2PermissionKind.Notifications, Host.BaseUri.GetLeftPart(UriPartial.Authority), CoreWebView2PermissionState.Allow)
                .ConfigureAwait(true);
        }
    }

    private void PostVisibilityState(bool visible)
        => PostBridgeObject(new VisibilityBridgeMessage("desktop-visibility", visible));

    private void PostBridgeObject<T>(T payload)
    {
        if (TryGetLiveCoreWebView2() is not { } core)
            return;

        try
        {
            core.PostWebMessageAsJson(JsonSerializer.Serialize(payload, BridgeJsonOptions));
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException)
        {
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            if (!Uri.TryCreate(e.Source, UriKind.Absolute, out Uri? sourceUri) || !IsSameOrigin(sourceUri))
                return;

            var message = e.TryGetWebMessageAsString();
            if (string.IsNullOrWhiteSpace(message))
                return;

            using JsonDocument doc = JsonDocument.Parse(message);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out JsonElement typeProp))
                return;

            var type = typeProp.GetString();
            if (string.Equals(type, "theme", StringComparison.Ordinal))
            {
                HandleThemeMessage(root);
                return;
            }

            if (!root.TryGetProperty("requestId", out JsonElement idProp)
                || !idProp.TryGetInt32(out var requestId)
                || requestId <= 0)
            {
                return;
            }

            if (string.Equals(type, "confirm-close-ack", StringComparison.Ordinal))
            {
                HandleConfirmCloseAck(requestId);
                return;
            }

            if (string.Equals(type, "confirm-close-reply", StringComparison.Ordinal))
            {
                HandleConfirmCloseReply(requestId, root);
                return;
            }

            if (string.Equals(type, "system-notification", StringComparison.Ordinal))
            {
                HandleSystemNotification(requestId, root);
                return;
            }

            if (Host.Options.Mode != DesktopHostMode.InProcess)
                return;

            if (string.Equals(type, "local-upload", StringComparison.Ordinal))
            {
                if (!TryReadLocalUploadCandidates(root, e.AdditionalObjects, out List<WebFileEndpoints.LocalUploadCandidate>? candidates) || candidates is null)
                {
                    PostBridgeReply(new BridgeReply(requestId, Handled: false));
                    return;
                }

                _ = HandleLocalUploadAsync(requestId, sourceUri, candidates);
            }
            else if (string.Equals(type, "local-download", StringComparison.Ordinal))
            {
                var urlText = root.TryGetProperty("url", out JsonElement urlProp) ? urlProp.GetString() : null;
                var token = root.TryGetProperty("token", out JsonElement tokenProp) ? tokenProp.GetString() : null;
                var fileName = root.TryGetProperty("fileName", out JsonElement nameProp) ? nameProp.GetString() : null;

                if (string.IsNullOrWhiteSpace(token) || !Uri.TryCreate(urlText, UriKind.Absolute, out Uri? downloadUri))
                {
                    PostBridgeReply(new BridgeReply(requestId, Handled: false));
                    return;
                }

                _ = HandleLocalDownloadAsync(requestId, sourceUri, downloadUri, token, fileName);
            }
        }
        catch
        {
            // Ignore malformed messages from page scripts.
        }
    }

    private void HandleThemeMessage(JsonElement root)
    {
        if (!root.TryGetProperty("dark", out JsonElement darkProp)
            || (darkProp.ValueKind != JsonValueKind.True && darkProp.ValueKind != JsonValueKind.False))
        {
            return;
        }

        var isDark = darkProp.GetBoolean();
        if (IsDarkTheme == isDark)
            return;

        IsDarkTheme = isDark;
        ApplyGroundColors();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleConfirmCloseAck(int requestId)
    {
        PendingCloseRequest? pendingClose = _pendingCloseConfirmation;
        if (pendingClose is not null && pendingClose.RequestId == requestId)
            _ = pendingClose.Acknowledged.TrySetResult();
    }

    private void HandleConfirmCloseReply(int requestId, JsonElement root)
    {
        var allowClose = root.TryGetProperty("allowClose", out JsonElement allowProp) && allowProp.ValueKind == JsonValueKind.True;
        PendingCloseRequest? pendingClose = _pendingCloseConfirmation;
        if (pendingClose is not null && pendingClose.RequestId == requestId && Interlocked.CompareExchange(ref _pendingCloseConfirmation, null, pendingClose) == pendingClose)
        {
            _ = pendingClose.Acknowledged.TrySetResult();
            _ = pendingClose.Completion.TrySetResult(allowClose);
        }
    }

    private void HandleSystemNotification(int requestId, JsonElement root)
    {
        var title = root.TryGetProperty("title", out JsonElement titleProp) && titleProp.ValueKind == JsonValueKind.String ? titleProp.GetString() : null;
        var body = root.TryGetProperty("body", out JsonElement bodyProp) && bodyProp.ValueKind == JsonValueKind.String ? bodyProp.GetString() : null;
        var tag = root.TryGetProperty("tag", out JsonElement tagProp) && tagProp.ValueKind == JsonValueKind.String ? tagProp.GetString() : null;
        var bringTo = root.TryGetProperty("bringTo", out JsonElement bringToProp) && bringToProp.ValueKind == JsonValueKind.String ? bringToProp.GetString() : null;
        var pageEpoch = root.TryGetProperty("pageEpoch", out JsonElement epochProp) && epochProp.ValueKind == JsonValueKind.String ? epochProp.GetString() : null;
        var silent = root.TryGetProperty("silent", out JsonElement silentProp) && silentProp.ValueKind == JsonValueKind.True;
        var requireInteraction = root.TryGetProperty("requireInteraction", out JsonElement interactionProp) && interactionProp.ValueKind == JsonValueKind.True;

        if (string.IsNullOrWhiteSpace(body))
            body = null;

        if (string.IsNullOrWhiteSpace(tag))
            tag = null;

        if (string.IsNullOrWhiteSpace(bringTo))
            bringTo = null;

        if (string.IsNullOrWhiteSpace(title) || _toastNotifier is null)
        {
            PostBridgeReply(new BridgeReply(requestId, Handled: false));
            return;
        }

        var hostNotificationId = Interlocked.Increment(ref _nextNotificationId);
        var capturedEpoch = Volatile.Read(ref _navigationEpoch);
        Uri? bringToUri = TryResolveNotificationTargetUri(bringTo);
        Action activateAction = CreateNotificationActivationAction(capturedEpoch, hostNotificationId, requestId, pageEpoch, bringToUri);
        var completed = 0;

        void NotifyActivated()
        {
            if (Interlocked.CompareExchange(ref completed, 1, 0) != 0)
                return;

            activateAction();
        }

        void NotifyDismissed()
        {
            if (Interlocked.CompareExchange(ref completed, 1, 0) != 0)
                return;

            DispatchOnUi(() =>
            {
                if (!_disposed && Volatile.Read(ref _navigationEpoch) == capturedEpoch)
                    PostBridgeObject(new NotificationEventBridgeMessage("notification-closed", hostNotificationId, requestId, pageEpoch));
            });
        }

        var shown = _toastNotifier.TryShow(title, body, tag, silent, requireInteraction, SuppressToastPopups, NotifyActivated, NotifyDismissed, out Action toastDismiss);
        PostBridgeReply(new BridgeReply(requestId, Handled: shown, NotificationId: shown ? hostNotificationId : null));

        if (!shown)
            return;

        void ActivateProgrammatically()
        {
            NotifyActivated();
            toastDismiss();
        }

        SystemNotificationShown?.Invoke(this, new DesktopNotificationShownEventArgs(title, body, tag, bringToUri?.PathAndQuery, silent, requireInteraction, ActivateProgrammatically, toastDismiss));
    }

    internal Uri? TryResolveNotificationTargetUri(string? bringTo)
    {
        if (string.IsNullOrWhiteSpace(bringTo) || !Host.IsStarted)
            return null;

        if (bringTo[0] != '/' && Uri.TryCreate(bringTo, UriKind.Absolute, out Uri? absolute))
            return IsSameOrigin(absolute) && string.IsNullOrEmpty(absolute.UserInfo) ? absolute : null;

        try
        {
            return Host.ResolveBrowserUri(bringTo);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal Action CreateNotificationActivationAction(long capturedEpoch, int hostNotificationId, int pageNotificationId, string? capturedPageEpoch, Uri? bringToUri)
        => () => DispatchOnUi(() => HandleNotificationActivatedOnUi(capturedEpoch, hostNotificationId, pageNotificationId, capturedPageEpoch, bringToUri));

    private void DispatchOnUi(Action action)
    {
        if (Dispatcher.CheckAccess())
            action();
        else
            _ = Dispatcher.InvokeAsync(action);
    }

    private void HandleNotificationActivatedOnUi(long capturedEpoch, int hostNotificationId, int pageNotificationId, string? capturedPageEpoch, Uri? bringToUri)
    {
        if (_disposed)
            return;

        WindowActivationRequested?.Invoke(this, EventArgs.Empty);

        if (Volatile.Read(ref _navigationEpoch) == capturedEpoch)
        {
            PostBridgeObject(new NotificationEventBridgeMessage("notification-clicked", hostNotificationId, pageNotificationId, capturedPageEpoch));
            return;
        }

        if (bringToUri is not null)
            NavigateToNotificationTarget(bringToUri);
    }

    private void NavigateToNotificationTarget(Uri targetUri)
    {
        if (NotificationNavigationHandler is { } handler)
        {
            handler(targetUri);
            return;
        }

        if (WebView.CoreWebView2 is { } core)
        {
            SeedLoopbackAuthCookie(core);
            core.Navigate(targetUri.AbsoluteUri);
        }
    }

    private void PostBridgeReply(BridgeReply reply)
        => PostBridgeObject(reply);

    private static bool TryReadLocalUploadCandidates(JsonElement root, IReadOnlyList<object>? additionalObjects, out List<WebFileEndpoints.LocalUploadCandidate>? candidates)
    {
        candidates = null;
        if (additionalObjects is null
            || additionalObjects.Count == 0
            || !root.TryGetProperty("files", out JsonElement filesProp)
            || filesProp.ValueKind != JsonValueKind.Array
            || filesProp.GetArrayLength() != additionalObjects.Count)
        {
            return false;
        }

        List<WebFileEndpoints.LocalUploadCandidate> resolved = [with(additionalObjects.Count)];
        var index = 0;
        foreach (JsonElement item in filesProp.EnumerateArray())
        {
            if (additionalObjects[index] is not CoreWebView2File coreFile
                || string.IsNullOrWhiteSpace(coreFile.Path)
                || !File.Exists(coreFile.Path))
            {
                return false;
            }

            var rawName = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out JsonElement nameProp) ? nameProp.GetString() : null;
            var rawType = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("type", out JsonElement typeProp) ? typeProp.GetString() : null;
            resolved.Add(new WebFileEndpoints.LocalUploadCandidate(coreFile.Path, rawName, rawType));
            index++;
        }

        candidates = resolved;
        return true;
    }

    private async Task HandleLocalUploadAsync(int requestId, Uri sourceUri, List<WebFileEndpoints.LocalUploadCandidate> candidates)
    {
        try
        {
            var sessionId = await TryResolveAuthorizedSessionIdAsync(sourceUri, CancellationToken.None).ConfigureAwait(true);
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                PostBridgeReply(new BridgeReply(requestId, Handled: false));
                return;
            }

            WebFileEndpoints.LocalUploadOutcome outcome = await WebFileEndpoints
                .RegisterLocalUploadsAsync(Host.Services, sessionId, candidates, CancellationToken.None)
                .ConfigureAwait(true);

            PostBridgeReply(new BridgeReply(requestId, Handled: outcome.Handled, SelectionId: outcome.SelectionId, Error: outcome.Error));
        }
        catch (Exception ex)
        {
            PostBridgeReply(new BridgeReply(requestId, Handled: true, Error: ex.Message));
        }
    }

    private async Task<string?> TryResolveAuthorizedSessionIdAsync(Uri pageOrigin, CancellationToken cancellationToken)
    {
        if (_disposed || WebView.CoreWebView2 is not { } core)
            return null;

        List<CoreWebView2Cookie> rawCookies = await core.CookieManager.GetCookiesAsync(pageOrigin.GetLeftPart(UriPartial.Authority)).ConfigureAwait(true);
        if (rawCookies.Count == 0)
            return null;

        List<KeyValuePair<string, string>> cookies = [with(rawCookies.Count)];
        for (var i = 0; i < rawCookies.Count; i++)
            cookies.Add(new KeyValuePair<string, string>(rawCookies[i].Name, rawCookies[i].Value));

        return await UISessionHttpContextExtensions
            .ResolveAuthorizedSessionIdFromCookiesAsync(Host.Services, pageOrigin, cookies, cancellationToken)
            .ConfigureAwait(true);
    }

    private async Task HandleLocalDownloadAsync(int requestId, Uri pageOrigin, Uri downloadUri, string token, string? fileName)
    {
        try
        {
            var sessionId = await TryResolveAuthorizedSessionIdAsync(pageOrigin, CancellationToken.None).ConfigureAwait(true);
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                PostBridgeReply(new BridgeReply(requestId, Handled: false));
                return;
            }

            IUIFileStore store = Host.Services.GetRequiredService<IUIFileStore>();
            var handled = await DeliverStagedDownloadAsync(store, sessionId, downloadUri, token, fileName, CancellationToken.None).ConfigureAwait(true);
            PostBridgeReply(new BridgeReply(requestId, Handled: handled));
        }
        catch
        {
            PostBridgeReply(new BridgeReply(requestId, Handled: false));
        }
    }

    private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (e.PermissionKind != CoreWebView2PermissionKind.Notifications)
            return;

        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? origin) || !IsSameOrigin(origin))
            return;

        e.State = CoreWebView2PermissionState.Allow;
        e.Handled = true;
    }

    private void OnNotificationReceived(object? sender, CoreWebView2NotificationReceivedEventArgs e)
    {
        if (!Uri.TryCreate(e.SenderOrigin, UriKind.Absolute, out Uri? origin) || !IsSameOrigin(origin) || _toastNotifier is null)
            return;

        e.Handled = true;
        CoreWebView2Notification webNotification = e.Notification;

        var title = webNotification.Title;
        var body = string.IsNullOrWhiteSpace(webNotification.Body) ? null : webNotification.Body;
        var tag = string.IsNullOrWhiteSpace(webNotification.Tag) ? null : webNotification.Tag;
        var silent = webNotification.IsSilent;
        var requireInteraction = webNotification.RequiresInteraction;

        if (string.IsNullOrWhiteSpace(title))
        {
            webNotification.ReportClosed();
            return;
        }

        var capturedEpoch = Volatile.Read(ref _navigationEpoch);
        var completed = 0;
        Action? toastDismissRef = null;

        void OnCloseRequested(object? closeSender, object closeArgs)
        {
            webNotification.CloseRequested -= OnCloseRequested;
            toastDismissRef?.Invoke();
        }

        void NotifyActivated()
        {
            if (Interlocked.CompareExchange(ref completed, 1, 0) != 0)
                return;

            DispatchOnUi(() =>
            {
                webNotification.CloseRequested -= OnCloseRequested;
                if (_disposed)
                    return;

                WindowActivationRequested?.Invoke(this, EventArgs.Empty);
                if (Volatile.Read(ref _navigationEpoch) == capturedEpoch)
                    webNotification.ReportClicked();

                webNotification.ReportClosed();
            });
        }

        void NotifyDismissed()
        {
            if (Interlocked.CompareExchange(ref completed, 1, 0) != 0)
                return;

            DispatchOnUi(() =>
            {
                webNotification.CloseRequested -= OnCloseRequested;
                if (!_disposed)
                    webNotification.ReportClosed();
            });
        }

        var shown = _toastNotifier.TryShow(title, body, tag, silent, requireInteraction, SuppressToastPopups, NotifyActivated, NotifyDismissed, out Action toastDismiss);
        if (!shown)
        {
            webNotification.ReportClosed();
            return;
        }

        toastDismissRef = toastDismiss;
        webNotification.ReportShown();
        webNotification.CloseRequested += OnCloseRequested;

        void ActivateProgrammatically()
        {
            NotifyActivated();
            toastDismiss();
        }

        SystemNotificationShown?.Invoke(this, new DesktopNotificationShownEventArgs(title, body, tag, bringTo: null, silent, requireInteraction, ActivateProgrammatically, toastDismiss));
    }

    private sealed record BridgeReply(int RequestId, bool Handled, string? SelectionId = null, string? Error = null, int? NotificationId = null);

    private sealed record VisibilityBridgeMessage(string Type, bool Visible);

    private sealed record ConfirmCloseBridgeMessage(string Type, int RequestId);

    private sealed record NotificationEventBridgeMessage(string Type, int NotificationId, int PageNotificationId, string? PageEpoch);

    private sealed record PendingCloseRequest(int RequestId, TaskCompletionSource Acknowledged, TaskCompletionSource<bool> Completion);
}
