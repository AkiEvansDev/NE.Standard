using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Server.Services;

internal sealed partial class StandardWebUpdateSink : IUIUpdateSink
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Debug, Message = "Sending server UI changes to {InstanceCount} connection(s), tab '{ClientWindowId}'.")]
        public static partial void SendingChanges(ILogger logger, int instanceCount, string clientWindowId);

        [LoggerMessage(EventId = 2, Level = LogLevel.Debug, Message = "Sending command result to connection '{InstanceId}', tab '{ClientWindowId}'.")]
        public static partial void SendingCommandResult(ILogger logger, string instanceId, string clientWindowId);
    }

    private readonly IHubContext<WebUIHub> _hub;
    private readonly WebOutgoingValues _outgoing;
    private readonly WebRuntimeStamps _stamps;
    private readonly IServiceProvider _services;
    private readonly ILogger<StandardWebUpdateSink> _logger;

    // The services a pushed language switch is completed from are read when one is pushed: the application is built after the sink.
    public StandardWebUpdateSink(IHubContext<WebUIHub> hub, WebOutgoingValues outgoing, WebRuntimeStamps stamps, IServiceProvider services, ILogger<StandardWebUpdateSink> logger)
    {
        ArgumentNullException.ThrowIfNull(hub);
        ArgumentNullException.ThrowIfNull(outgoing);
        ArgumentNullException.ThrowIfNull(stamps);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(logger);

        _hub = hub;
        _outgoing = outgoing;
        _stamps = stamps;
        _services = services;
        _logger = logger;
    }

    public async Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(instanceIds);
        ArgumentNullException.ThrowIfNull(changes);

        handle.Instance.Validate();
        changes.Validate();

        if (instanceIds.Count == 0)
            return;

        Log.SendingChanges(_logger, instanceIds.Count, handle.Instance.WindowId);

        // The runtime that sent it rides along: a page gone to another runtime over the same connection drops what this one still sends.
        ServerChangeSet staged = _outgoing.Stage(changes, handle.Session.SessionId, instanceIds);
        var stamp = _stamps.Of(handle);
        IReadOnlyList<string> recipients = instanceIds as IReadOnlyList<string> ?? [.. instanceIds];

        IClientProxy proxy = recipients.Count == 1
            ? _hub.Clients.Client(recipients[0])
            : _hub.Clients.Clients(recipients);

        await proxy
            .SendAsync("ui.changes", staged, stamp, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(result);

        handle.Instance.Validate();
        result.Validate();

        Log.SendingCommandResult(_logger, handle.Instance.Id, handle.Instance.WindowId);

        UICommandExecutionResult sent = MarkStoredSettings(handle, result);

        await _hub.Clients
            .Client(handle.Instance.Id)
            .SendAsync("ui.commandResult", _outgoing.Stage(sent, handle.Session.SessionId, [handle.Instance.Id]), _stamps.Of(handle), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// A switch pushed for a session that already holds the setting — a command's own <c>UpdateSessionAsync</c>, another page's switch
    /// reaching this one — goes out marked stored, so the page applies it without telling the session again, whose write would
    /// reach the session's pages once more and could put an older value back: a language names where its words are and colours carry
    /// their stylesheet (<see cref="UIStoredLanguageWireEffect"/>, <see cref="UIStoredThemeColorsWireEffect"/>, the page's wire shapes), a
    /// theme is marked stored. On a copy: the runtime's own result stays as it was.
    /// </summary>
    private UICommandExecutionResult MarkStoredSettings(UIHandle handle, UICommandExecutionResult result)
    {
        ClientEffect[] effects = result.Command.Effects;
        ClientEffect[]? named = null;

        for (var i = 0; i < effects.Length; i++)
        {
            if (MarkStored(handle.Session, effects[i]) is not ClientEffect marked)
                continue;

            named ??= [.. effects];
            named[i] = marked;
        }

        if (named is null)
            return result;

        return result with { Command = new UICommandResult(result.Command.Success, named, result.Command.Error) };
    }

    /// <summary>The effect marked stored where it switches to what the session holds and is not marked yet; otherwise none.</summary>
    private ClientEffect? MarkStored(IUserSessionContext session, ClientEffect effect)
        => effect switch
        {
            SetLanguageEffect language when string.Equals(language.Language, session.Language, StringComparison.Ordinal)
                => new UIStoredLanguageWireEffect(language.Language, WebWordsEndpoint.Resolve(_services.GetRequiredService<UIApplication>(), language.Language, _services.GetServices<IUIStringsSource>()).Href),
            SetThemeEffect { Stored: false } theme when theme.Mode == session.ThemeMode => new SetThemeEffect(theme.Mode) { Stored = true },
            SetThemeColorsEffect colors when Equals(colors.Colors, session.ThemeColors)
                => new UIStoredThemeColorsWireEffect(colors.Colors, _services.GetService<IServerThemeColorsStylesheet>()?.BuildColorsCss(_services.GetRequiredService<UIApplication>().Theme, colors.Colors) ?? string.Empty),
            _ => null
        };
}
