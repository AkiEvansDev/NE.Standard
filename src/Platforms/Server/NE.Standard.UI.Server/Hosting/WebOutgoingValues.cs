using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// The one gate for every outgoing change set: stages values too large for the hub beside it, which the client fetches by token
/// before applying (<c>docs/VALUES.md</c> §2).
/// </summary>
/// <remarks>A value serialized to measure and found small is reused as-is (<see cref="WebRawJsonValue"/>), so it's serialized only once.</remarks>
internal sealed class WebOutgoingValues
{
    /// <summary>The size past which an outgoing value is staged, in bytes of its JSON; larger than the client's 8 KB threshold because SignalR's 32 KB receive cap applies only to incoming hub messages.</summary>
    public const int LargeValueBytes = 64 * 1024;

    private readonly WebValueStagingStore _store;
    private readonly JsonSerializerOptions _options;

    public WebOutgoingValues(WebValueStagingStore store, IOptions<JsonHubProtocolOptions> hubProtocol)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(hubProtocol);

        _store = store;
        // The hub's own options, converters included: the value is measured as the hub would write it.
        _options = hubProtocol.Value.PayloadSerializerOptions;
    }

    /// <summary>
    /// The change set with its large values staged for the session's <paramref name="readers"/>, the instances it goes to; the same
    /// instance when none is large. A value the session's outgoing allowance has no room for goes inline.
    /// </summary>
    public ServerChangeSet Stage(ServerChangeSet changes, string sessionId, IReadOnlyCollection<string> readers)
        => Stage(changes, sessionId, readers, attachOf: null);

    /// <summary>
    /// An attach's initial changes staged for its connection alone; whatever the connection's previous attach staged goes first, since
    /// this snapshot replaces it.
    /// </summary>
    public ServerChangeSet StageAttach(ServerChangeSet changes, string sessionId, string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        _store.ReleaseAttach(connectionId);

        return Stage(changes, sessionId, [connectionId], connectionId);
    }

    private ServerChangeSet Stage(ServerChangeSet changes, string sessionId, IReadOnlyCollection<string> readers, string? attachOf)
    {
        ArgumentNullException.ThrowIfNull(changes);

        ServerUIUpdate[]? staged = null;

        for (var i = 0; i < changes.Updates.Length; i++)
        {
            switch (changes.Updates[i])
            {
                case ServerValueUIUpdate update when MeasuredJson(update.Value) is { } json:
                    staged ??= [.. changes.Updates];
                    staged[i] = json.Length > LargeValueBytes && _store.TryStageOutgoing(sessionId, json, readers, attachOf, out var token)
                        ? new ServerValueUIUpdate { Address = update.Address, ValueToken = token, Content = update.Content, ExceptInstanceId = update.ExceptInstanceId }
                        : new ServerValueUIUpdate { Address = update.Address, Value = new WebRawJsonValue(json), Content = update.Content, ExceptInstanceId = update.ExceptInstanceId };
                    break;

                case ServerCollectionChangeUIUpdate collection when MeasuredItemsJson(collection) is { } itemsJson:
                    if (itemsJson.Length > LargeValueBytes && _store.TryStageOutgoing(sessionId, itemsJson, readers, attachOf, out var itemsToken))
                    {
                        staged ??= [.. changes.Updates];
                        staged[i] = new ServerCollectionChangeUIUpdate
                        {
                            Action = collection.Action,
                            Component = collection.Component,
                            Items = [],
                            ItemsToken = itemsToken,
                            Trimmed = collection.Trimmed
                        };
                    }
                    else
                    {
                        WebRawCollectionItems.Remember(collection.Items, itemsJson);
                    }
                    break;

                default:
                    break;
            }
        }

        return staged is null ? changes : new ServerChangeSet { Updates = staged };
    }

    /// <summary>
    /// The value's JSON when serializing was needed to measure it, or null; a scalar or fixed-size struct is never large, and a short
    /// text or simple phrase is judged by length alone.
    /// </summary>
    private byte[]? MeasuredJson(object? value)
    {
        if (value is WebRawJsonValue raw)
            return raw.Json;

        if (value is null or bool or char or Enum or DateTime or DateTimeOffset or TimeSpan or DateOnly or TimeOnly or Guid or decimal
            or UIThickness or UICornerRadius or UIAspectRatio or UIGridPlacement or UIGridUnit or UILayoutLength or UIThemeColor or UITextAppearance
            or UISelectionStyle or UITemporalStep or UIFileSize or UIMoment
            || value.GetType().IsPrimitive)
        {
            return null;
        }

        // A character is at most six bytes of JSON escaped: a text this short cannot pass the threshold.
        if (value is string text && text.Length * 6 <= LargeValueBytes)
            return null;

        if (value is UIPhrase { Arguments: null or { Count: 0 } } phrase && phrase.Key.Length * 6 <= LargeValueBytes - 64)
            return null;

        return JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), _options);
    }

    private byte[]? MeasuredItemsJson(ServerCollectionChangeUIUpdate collection)
    {
        if (collection.ItemsToken is not null || collection.Items.Length == 0)
            return null;

        if (collection.Action == CollectionUpdateAction.Remove && collection.Items.Length <= 32)
            return null;

        if (WebRawCollectionItems.TryGet(collection.Items, out var cachedJson))
            return cachedJson;

        return JsonSerializer.SerializeToUtf8Bytes(collection.Items, _options);
    }

    /// <summary>A command's result with its changes staged.</summary>
    public UICommandExecutionResult Stage(UICommandExecutionResult result, string sessionId, IReadOnlyCollection<string> readers)
    {
        ArgumentNullException.ThrowIfNull(result);

        ServerChangeSet changes = Stage(result.Changes, sessionId, readers);

        return ReferenceEquals(changes, result.Changes) ? result : result with { Changes = changes };
    }
}
