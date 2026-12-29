using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

public sealed partial class RemoteUIClientTransport
{
    private const int LargeValueBytes = 8 * 1024;

    /// <inheritdoc />
    public async Task<UICommandExecutionResult> ProcessEventAsync(UICommandRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        string? parametersToken = null;
        var dynamicParameters = request.DynamicParameters;

        if (dynamicParameters.Length > 0)
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(dynamicParameters, WireOptions);
            if (json.Length > LargeValueBytes)
            {
                parametersToken = await StageClientValueAsync(json, cancellationToken).ConfigureAwait(false);
                dynamicParameters = [];
            }
        }

        UICommandExecutionResult raw = await _hub.InvokeAsync<UICommandExecutionResult>(
            "ProcessEventAsync",
            new UIHubCommandRequest
            {
                EventId = request.EventId,
                Action = request.Action,
                DynamicParameters = dynamicParameters,
                DynamicParametersToken = parametersToken,
                RequestId = request.RequestId,
                SettlesValue = request.SettlesValue,
                SettledComponents = request.SettledComponents
            },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        (UICommandExecutionResult resolved, _) = await PrepareCommandResultAsync(raw, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    /// <inheritdoc />
    public async Task<ServerChangeSet> ProcessChangeSetAsync(ClientChangeSet changeSet, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changeSet);

        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        UIHubValueChangeRequest[] updates = new UIHubValueChangeRequest[changeSet.Updates.Length];
        List<(int Index, ClientValueUIUpdate Update, Task<string> TokenTask)>? stagedTasks = null;

        for (var i = 0; i < changeSet.Updates.Length; i++)
        {
            if (changeSet.Updates[i] is not ClientValueUIUpdate update)
                throw new InvalidOperationException($"Unsupported client update type '{changeSet.Updates[i].GetType().Name}'.");

            if (IsDefinitelyInline(update.Value))
            {
                updates[i] = new UIHubValueChangeRequest
                {
                    ComponentId = update.Address.Component.Id.Value,
                    PropertyName = update.Address.Property.Name,
                    DynamicParameters = update.Address.Component.DynamicParameters,
                    Value = JsonSerializer.SerializeToElement(update.Value, WireOptions)
                };
                continue;
            }

            var json = JsonSerializer.SerializeToUtf8Bytes(update.Value, WireOptions);
            if (json.Length > LargeValueBytes)
            {
                (stagedTasks ??= []).Add((i, update, StageClientValueAsync(json, cancellationToken)));
            }
            else
            {
                updates[i] = new UIHubValueChangeRequest
                {
                    ComponentId = update.Address.Component.Id.Value,
                    PropertyName = update.Address.Property.Name,
                    DynamicParameters = update.Address.Component.DynamicParameters,
                    Value = JsonSerializer.Deserialize<JsonElement>(json)
                };
            }
        }

        if (stagedTasks is not null)
        {
            for (var i = 0; i < stagedTasks.Count; i++)
            {
                (var index, ClientValueUIUpdate update, Task<string> tokenTask) = stagedTasks[i];
                var token = await tokenTask.ConfigureAwait(false);
                updates[index] = new UIHubValueChangeRequest
                {
                    ComponentId = update.Address.Component.Id.Value,
                    PropertyName = update.Address.Property.Name,
                    DynamicParameters = update.Address.Component.DynamicParameters,
                    ValueToken = token
                };
            }
        }

        ServerChangeSet raw = await _hub.InvokeAsync<ServerChangeSet>(
            "ProcessChangeSetAsync",
            new UIHubChangeSetRequest { Updates = updates },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        ServerChangeSet resolved = await ResolveStagedUpdatesAsync(raw, cancellationToken).ConfigureAwait(false);
        await PrefetchChangeSetWordsAsync(resolved, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    private static bool IsDefinitelyInline(object? value)
        => value is null or bool or int or long or double or float or decimal or Guid
            || (value is string text && text.Length <= (LargeValueBytes / 4));

    /// <inheritdoc />
    public async Task<ServerChangeSet> RequestItemWindowAsync(UIItemWindowClientRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        ServerChangeSet raw = await _hub.InvokeAsync<ServerChangeSet>(
            "RequestItemWindowAsync",
            new UIHubItemWindowRequest
            {
                ComponentId = request.ComponentId.Value,
                DynamicParameters = request.DynamicParameters,
                Anchor = request.Anchor.Kind.ToString(),
                Offset = request.Anchor.Offset,
                Key = request.Anchor.Key,
                Count = request.Count,
                Extend = request.Mode == UIItemWindowMode.Extend
            },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        ServerChangeSet resolved = await ResolveStagedUpdatesAsync(raw, cancellationToken).ConfigureAwait(false);
        await PrefetchChangeSetWordsAsync(resolved, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    /// <inheritdoc />
    public async Task<UICommandExecutionResult> NavigateInPlaceAsync(IReadOnlyDictionary<string, object?>? parameters, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        UICommandExecutionResult raw = await _hub.InvokeAsync<UICommandExecutionResult>(
            "NavigateInPlaceAsync",
            new UIHubAddressRequest { Parameters = parameters },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        (UICommandExecutionResult resolved, _) = await PrepareCommandResultAsync(raw, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    /// <inheritdoc />
    public async Task<UICommandExecutionResult> RequestLeaveAsync(string target, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);

        if (!Navigation.UIRoutePath.IsLocal(target))
            throw new ArgumentException("A leave names an address of this site.", nameof(target));

        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        if (!HasController)
            return new UICommandExecutionResult { Command = UICommandResult.Ok([new NavigateEffect(target)]), Changes = ServerChangeSet.Empty };

        UICommandExecutionResult raw = await _hub.InvokeAsync<UICommandExecutionResult>(
            "RequestLeaveAsync",
            new UIHubLeaveRequest { Target = target },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        (UICommandExecutionResult resolved, _) = await PrepareCommandResultAsync(raw, cancellationToken).ConfigureAwait(false);
        return resolved;
    }

    /// <inheritdoc />
    public async Task<ServerChangeSet> FlushAsync(CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);
        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
        return ServerChangeSet.Empty;
    }

    /// <inheritdoc />
    public async Task ReportClientStateAsync(UIClientState state, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        ClientState = state;
        await _hub.InvokeAsync(
            "ReportClientStateAsync",
            new UIHubClientStateRequest
            {
                Visible = state.IsVisible,
                NotificationPermission = state.NotificationPermission
            },
            cancellationToken
        ).ConfigureAwait(false);

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public bool SessionHolds(ClientEffect effect)
        => UISessionSettings.Holds(effect, Language, ThemeMode, ThemeColors);

    /// <inheritdoc />
    public async Task ApplySettingAsync(ClientEffect setting, CancellationToken cancellationToken = default)
    {
        await EnsureReadyAsync(cancellationToken).ConfigureAwait(false);

        switch (setting)
        {
            case SetLanguageEffect language:
                UIHubLanguageResult langResult = await _hub.InvokeAsync<UIHubLanguageResult>(
                    "SetLanguageAsync",
                    new UIHubSetLanguageRequest { Language = language.Language },
                    cancellationToken
                ).ConfigureAwait(false);

                await FetchWordsAsync(langResult.Href, langResult.Language, cancellationToken).ConfigureAwait(false);
                Language = langResult.Language;
                break;

            case SetThemeEffect theme:
                var themeName = theme.Mode switch
                {
                    UIThemeMode.Light => "light",
                    UIThemeMode.Dark => "dark",
                    _ => "auto"
                };

                await _hub.InvokeAsync(
                    "SetThemeAsync",
                    new UIHubSetThemeRequest { Theme = themeName },
                    cancellationToken
                ).ConfigureAwait(false);

                ThemeMode = theme.Mode;
                break;

            case SetThemeColorsEffect colors:
                _ = await _hub.InvokeAsync<UIHubThemeColorsResult>(
                    "SetThemeColorsAsync",
                    new UIHubSetThemeColorsRequest { Colors = colors.Colors },
                    cancellationToken
                ).ConfigureAwait(false);

                ThemeColors = colors.Colors;
                break;

            default:
                break;
        }

        await DrainIncomingAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Uploads one or more files to <c>POST /_ne/files/upload</c> and returns the stored selection descriptor.</summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "MultipartFormDataContent owns and disposes its added HttpContent parts.")]
    public async Task<UIClientUploadSelection> UploadFilesAsync(IReadOnlyList<UIClientUploadFile> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        using MultipartFormDataContent multipart = new();
        for (var i = 0; i < files.Count; i++)
        {
            UIClientUploadFile file = files[i];
            ByteArrayContent part = new(file.Content);
            part.Headers.ContentType = MediaTypeHeaderValue.Parse(file.ContentType);
            multipart.Add(part, "files", file.FileName);
        }

        using HttpResponseMessage response = await _session.HttpClient
            .PostAsync(new Uri("/_ne/files/upload", UriKind.Relative), multipart, cancellationToken)
            .ConfigureAwait(false);

        _ = response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<UIClientUploadSelection>(json, WireOptions)
            ?? throw new InvalidOperationException("Upload response was empty.");
    }

    /// <summary>Downloads a file from a framework download effect URL (<c>/_ne/files/{token}</c>) and records it on the page.</summary>
    public async Task<UIClientDownload> DownloadFileAsync(DownloadFileEffect effect, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(effect);

        using HttpResponseMessage response = await _session.HttpClient
            .GetAsync(RequireFrameworkPath(effect.RequestPath), cancellationToken)
            .ConfigureAwait(false);

        _ = response.EnsureSuccessStatusCode();

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? effect.FileName
            ?? "download";

        UIClientDownload download = new(fileName, contentType, bytes);
        _page?.Receive(download);
        return download;
    }

    private static Uri RequireFrameworkPath(string path)
        => !string.IsNullOrWhiteSpace(path) && path.StartsWith("/_ne/", StringComparison.Ordinal)
            ? new Uri(path, UriKind.Relative)
            : throw new InvalidOperationException($"Refusing non-framework request path '{path}'.");

    /// <inheritdoc />
    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        if (_closed)
            return;

        _closed = true;
        _hub.Reconnected -= OnReconnectedAsync;
        _page?.CancelPendingCommands(new OperationCanceledException("The client page closed before the background command completed."));
        _onClose?.Invoke(this);
        await _hub.DisposeAsync().ConfigureAwait(false);
    }

    private async Task DrainIncomingAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task tail = _incoming.Tail;
            if (tail.IsCompleted)
                break;

            await tail.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        ThrowIfFaulted();
        await FlushQueuedWordRequestsAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(UICommandExecutionResult Result, bool OnlySessionKey)> PrepareCommandResultAsync(UICommandExecutionResult raw, CancellationToken cancellationToken)
    {
        ClientEffect[] effects = raw.Command.Effects;
        var sawSessionKey = false;

        try
        {
            // Rotate the session cookie BEFORE resolving staged tokens: SignInAsync replaced the old session id in the server store.
            for (var i = 0; i < effects.Length; i++)
            {
                if (effects[i] is UISessionKeyWireEffect sessionKey)
                {
                    sawSessionKey = true;
                    await TradeSessionKeyAsync(sessionKey.Token, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch
        {
            CancelSessionKeyRotations(raw);
            throw;
        }

        ServerChangeSet changes = await ResolveStagedUpdatesAsync(raw.Changes, cancellationToken).ConfigureAwait(false);
        if (effects.Length == 0)
        {
            await PrefetchChangeSetWordsAsync(changes, cancellationToken).ConfigureAwait(false);
            return (ReferenceEquals(changes, raw.Changes) ? raw : raw with { Changes = changes }, false);
        }

        List<ClientEffect> filtered = [with(effects.Length)];

        for (var i = 0; i < effects.Length; i++)
        {
            switch (effects[i])
            {
                case UISessionKeyWireEffect:
                    break;

                case UIStoredLanguageWireEffect storedLanguage:
                    await FetchWordsAsync(storedLanguage.Href, storedLanguage.Language, cancellationToken).ConfigureAwait(false);
                    Language = storedLanguage.Language;
                    filtered.Add(new SetLanguageEffect(storedLanguage.Language));
                    break;

                case UIStoredThemeColorsWireEffect storedColors:
                    ThemeColors = storedColors.Colors;
                    filtered.Add(new SetThemeColorsEffect(storedColors.Colors));
                    break;

                case SetThemeEffect { Stored: true } storedTheme:
                    ThemeMode = storedTheme.Mode;
                    filtered.Add(storedTheme);
                    break;

                default:
                    filtered.Add(effects[i]);
                    break;
            }
        }

        await PrefetchChangeSetWordsAsync(changes, cancellationToken).ConfigureAwait(false);
        await PrefetchEffectsWordsAsync(filtered, cancellationToken).ConfigureAwait(false);

        UICommandResult command = raw.Command.Success
            ? UICommandResult.Ok([.. filtered])
            : UICommandResult.Fail(raw.Command.Error!, [.. filtered]);

        return (raw with { Command = command, Changes = changes }, sawSessionKey && filtered.Count == 0);
    }

    private static readonly TimeSpan StagedValueTimeout = TimeSpan.FromSeconds(30);

    private async Task<ServerChangeSet> ResolveStagedUpdatesAsync(ServerChangeSet changes, CancellationToken cancellationToken, bool allowResyncFallback = true)
    {
        List<(int Index, Task<ServerUIUpdate?> FetchTask)>? pending = null;

        for (var i = 0; i < changes.Updates.Length; i++)
        {
            switch (changes.Updates[i])
            {
                case ServerValueUIUpdate { ValueToken: { } token } staged:
                    (pending ??= []).Add((i, ResolveStagedValueUpdateAsync(staged, token, allowResyncFallback, cancellationToken)));
                    break;

                case ServerCollectionChangeUIUpdate { ItemsToken: { } itemsToken } stagedCollection:
                    (pending ??= []).Add((i, ResolveStagedCollectionUpdateAsync(stagedCollection, itemsToken, allowResyncFallback, cancellationToken)));
                    break;

                default:
                    break;
            }
        }

        if (pending is null)
            return changes;

        ServerUIUpdate[] resolved = [.. changes.Updates];
        for (var i = 0; i < pending.Count; i++)
        {
            (var index, Task<ServerUIUpdate?> fetchTask) = pending[i];
            ServerUIUpdate? resolvedUpdate = await fetchTask.ConfigureAwait(false);

            if (resolvedUpdate is null)
            {
                return new ServerChangeSet
                {
                    Updates = [new ServerFullResyncUIUpdate()]
                };
            }

            resolved[index] = resolvedUpdate;
        }

        return new ServerChangeSet { Updates = resolved };
    }

    private async Task<ServerUIUpdate?> ResolveStagedValueUpdateAsync(ServerValueUIUpdate staged, string token, bool allowResyncFallback, CancellationToken cancellationToken)
    {
        var bytes = await TryFetchStagedBytesAsync(token, allowResyncFallback, cancellationToken).ConfigureAwait(false);
        if (bytes is null)
            return null;

        using JsonDocument doc = JsonDocument.Parse(bytes);
        var value = ObjectToInferredTypesConverter.ToInferredValue(doc.RootElement);
        return new ServerValueUIUpdate
        {
            Address = staged.Address,
            Value = value,
            Content = staged.Content,
            ExceptInstanceId = staged.ExceptInstanceId
        };
    }

    private async Task<ServerUIUpdate?> ResolveStagedCollectionUpdateAsync(ServerCollectionChangeUIUpdate stagedCollection, string itemsToken, bool allowResyncFallback, CancellationToken cancellationToken)
    {
        var bytes = await TryFetchStagedBytesAsync(itemsToken, allowResyncFallback, cancellationToken).ConfigureAwait(false);
        if (bytes is null)
            return null;

        ServerCollectionItemChange[] items = JsonSerializer.Deserialize<ServerCollectionItemChange[]>(bytes, WireOptions) ?? [];
        return new ServerCollectionChangeUIUpdate
        {
            Action = stagedCollection.Action,
            Component = stagedCollection.Component,
            Items = items,
            Trimmed = stagedCollection.Trimmed
        };
    }

    private async Task<byte[]?> TryFetchStagedBytesAsync(string token, bool allowResyncFallback, CancellationToken cancellationToken)
    {
        var path = $"/_ne/values/{Uri.EscapeDataString(token)}?instance={Uri.EscapeDataString(InstanceId)}";
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(StagedValueTimeout);

        try
        {
            using HttpResponseMessage response = await _session.HttpClient.GetAsync(new Uri(path, UriKind.Relative), timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                if (!allowResyncFallback)
                    _ = response.EnsureSuccessStatusCode();

                return null;
            }

            return await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException) when (allowResyncFallback)
        {
            return null;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            if (!allowResyncFallback)
                throw new HttpRequestException($"Timed out fetching staged value '{token}'.", ex);

            return null;
        }
    }

    private const int GzipStagedValueThresholdBytes = 16 * 1024;

    private async Task<string> StageClientValueAsync(byte[] json, CancellationToken cancellationToken)
    {
        var compressed = TryCompressGzip(json);
        using ByteArrayContent content = new(compressed ?? json);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        if (compressed is not null)
            content.Headers.ContentEncoding.Add("gzip");

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(StagedValueTimeout);

        using HttpResponseMessage response = await _session.HttpClient
            .PostAsync(new Uri("/_ne/values", UriKind.Relative), content, timeoutCts.Token)
            .ConfigureAwait(false);

        _ = response.EnsureSuccessStatusCode();

        var responseBytes = await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(responseBytes);
        return doc.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Value staging endpoint returned no token.");
    }

    private static byte[]? TryCompressGzip(byte[] json)
    {
        if (json.Length <= GzipStagedValueThresholdBytes)
            return null;

        using MemoryStream output = new();

        using (GZipStream gzip = new(output, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(json, 0, json.Length);

        return output.Length < json.Length ? output.ToArray() : null;
    }

    private Task TradeSessionKeyAsync(string token, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { token }, WireOptions);
        return _session.TradeSessionKeyAsync(token, body, cancellationToken);
    }

    private async Task TradeOnlySessionKeysAsync(UICommandExecutionResult result, CancellationToken cancellationToken)
    {
        ClientEffect[] effects = result.Command.Effects;
        for (var i = 0; i < effects.Length; i++)
        {
            if (effects[i] is UISessionKeyWireEffect sessionKey)
                await TradeSessionKeyAsync(sessionKey.Token, cancellationToken).ConfigureAwait(false);
        }
    }

    private void CancelSessionKeyRotations(UICommandExecutionResult result)
    {
        ClientEffect[] effects = result.Command.Effects;
        for (var i = 0; i < effects.Length; i++)
        {
            if (effects[i] is UISessionKeyWireEffect sessionKey)
                _session.CancelArmedSessionKeyRotation(sessionKey.Token);
        }
    }
}
