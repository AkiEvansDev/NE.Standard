using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

public partial class UIClientPage
{
    /// <summary>Takes the attached transport and applies the snapshot a connecting page starts from: every binding's value and every list.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await StartCoreAsync(keepNavigation: false, cancellationToken).ConfigureAwait(false);
        NotifyIfChanged();
    }

    private async Task StartCoreAsync(bool keepNavigation, CancellationToken cancellationToken)
    {
        if (!keepNavigation)
        {
            lock (_sync)
            {
                _navigation = Transport.InitialNavigation;
                StandInAddress = NormalizeStandInAddress(Transport.InitialAddress, _navigation);
                _history.Clear();
                _history.Add(_navigation);
                _historyIndex = 0;
            }
        }

        if (Transport.HasController)
        {
            UIBindingId[] bindings = [.. View.Bindings.All.Where(static binding => binding.Kind == CompiledUIBindingKind.ComponentProperty).Select(static binding => binding.Id)];
            ServerChangeSet snapshot = await Transport.BuildAttachChangesAsync(bindings, cancellationToken).ConfigureAwait(false);

            if (!keepNavigation)
            {
                lock (_sync)
                    _revisitingAddressTabs = true;
            }

            try
            {
                ApplyReceivedChanges(snapshot);
            }
            finally
            {
                if (!keepNavigation)
                {
                    lock (_sync)
                        _revisitingAddressTabs = false;
                }
            }
        }

        if (!keepNavigation)
            await SyncAddressKeyTabsFromNavigationAsync(initial: true, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Applies a change set the page was sent: an answer, a push or the flush.</summary>
    public void Receive(ServerChangeSet changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        bool scheduled;

        lock (_sync)
        {
            ApplyNoLock(changes.For(Transport.InstanceId));
            scheduled = ScheduleReactionDrainNoLock();
        }

        if (!scheduled)
            NotifyIfChanged();
    }

    /// <summary>Applies a change set pushed to the page and awaits any resync or deferred reactions it triggers.</summary>
    internal async Task ReceivePushedAsync(ServerChangeSet changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        lock (_sync)
            ApplyNoLock(changes.For(Transport.InstanceId));

        await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
        await RunReactionsAsync(cancellationToken).ConfigureAwait(false);
        NotifyIfChanged();
    }

    /// <summary>Applies a result pushed to the page — a background command's, a session's switch — and runs its effects.</summary>
    public void Receive(UICommandExecutionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        bool scheduled;

        lock (_sync)
        {
            if (result.RequestId is int requestId && _pendingCommands.Remove(requestId, out PendingClientCommand? waiter))
            {
                _ = waiter.Completion.TrySetResult(result);
                return;
            }

            ApplyNoLock(result.Changes.For(Transport.InstanceId));
            ApplyEffectsNoLock(result.Command.Effects);
            scheduled = ScheduleReactionDrainNoLock();
        }

        if (!scheduled)
            NotifyIfChanged();
    }

    /// <summary>Applies a result pushed to the page and awaits any resync or effects reactions it triggers.</summary>
    internal async Task ReceivePushedAsync(UICommandExecutionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_sync)
        {
            if (result.RequestId is int requestId && _pendingCommands.Remove(requestId, out PendingClientCommand? waiter))
            {
                _ = waiter.Completion.TrySetResult(result);
                return;
            }
        }

        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        lock (_sync)
        {
            ApplyNoLock(result.Changes.For(Transport.InstanceId));
            ApplyEffectsNoLock(result.Command.Effects);
        }

        await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
        await RunReactionsAsync(cancellationToken).ConfigureAwait(false);
        NotifyIfChanged();
    }

    internal void ApplyReceivedChanges(ServerChangeSet changes)
    {
        lock (_sync)
            ApplyNoLock(changes.For(Transport.InstanceId));
    }

    internal Task DrainPendingReactionsAsync(CancellationToken cancellationToken)
    {
        Task pending;

        lock (_sync)
            pending = _pendingReactionDrain;

        return pending.IsCompletedSuccessfully ? Task.CompletedTask : pending.WaitAsync(cancellationToken);
    }

    private bool ScheduleReactionDrainNoLock()
    {
        if (!_resync && _reactions.Count == 0)
            return false;

        Task previous = _pendingReactionDrain;
        _pendingReactionDrain = Task.Run(() => DrainPushedReactionsAsync(previous), CancellationToken.None);
        return true;
    }

    private async Task DrainPushedReactionsAsync(Task previous)
    {
        try
        {
            await previous.ConfigureAwait(false);
            await ResyncIfAskedAsync(CancellationToken.None).ConfigureAwait(false);
            await RunReactionsAsync(CancellationToken.None).ConfigureAwait(false);
            NotifyIfChanged();
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // Page or runtime closed while a background push's reaction was draining.
        }
        catch (Exception ex)
        {
            if (Transport is RemoteUIClientTransport remote)
            {
                remote.RecordFatalFault(ex);
                return;
            }

            throw;
        }
    }

    /// <summary>Keeps a file the application sent the page to save.</summary>
    public void Receive(UIClientDownload download)
    {
        ArgumentNullException.ThrowIfNull(download);

        lock (_sync)
            _downloads.Add(download);

        NotifyIfChanged();
    }

    /// <summary>
    /// Runs the effects the page was sent, as the client does: dialogs open and close — the viewer's close raising the dialog's close
    /// once the act is done — an address effect rewrites the address and history, a discard lets a form's held edits go, and a language
    /// or theme the session does not hold yet is told to the session.
    /// </summary>
    private void ApplyEffectsNoLock(IReadOnlyList<ClientEffect> effects, UIComponentAddress? source = null, int depth = 0, List<UIClientWrite>? writes = null, List<ClientEffect>? collector = null)
    {
        foreach (ClientEffect rawEffect in effects)
        {
            ClientEffect effect = ScopeEffectNoLock(rawEffect, source);
            _effects.Add(effect);
            _changedEffects.Add(effect);
            collector?.Add(effect);

            switch (effect)
            {
                case OpenDialogEffect open:
                    var resolvedKey = ResolveOpenDialogKeyNoLock(open);
                    if (!string.IsNullOrEmpty(resolvedKey))
                    {
                        CompiledDialog opened = DeclaredDialog(resolvedKey);
                        if (!_openDialogs.Contains(opened.Key))
                        {
                            _openDialogs.Add(opened.Key);
                            _dialogsChanged = true;
                            if (HasEventOrInteraction(opened.RootComponentId, [], EventNames.Open))
                                _reactions.Add(new UIClientReaction(DialogOpened: opened.RootComponentId));
                        }
                    }

                    break;
                case CloseDialogEffect { RaisesClose: true } close:
                    CloseAsTheViewerNoLock(DeclaredDialog(close.DialogKey));
                    break;
                case CloseDialogEffect close:
                    if (_openDialogs.Remove(DeclaredDialog(close.DialogKey).Key))
                        _dialogsChanged = true;
                    break;
                case ReplaceAddressEffect replace:
                    UINavigationRequest replaced = new() { Route = _navigation.Route, Parameters = replace.Parameters };
                    _navigation = replaced;
                    StandInAddress = null;
                    _history[_historyIndex] = replaced;
                    _navigationChanged = true;
                    break;
                case PushAddressEffect push:
                    UINavigationRequest pushed = new() { Route = _navigation.Route, Parameters = push.Parameters };
                    if (!string.Equals(UINavigationAddress.Format(pushed), UINavigationAddress.Format(_navigation), StringComparison.Ordinal))
                    {
                        if (_historyIndex + 1 < _history.Count)
                            _history.RemoveRange(_historyIndex + 1, _history.Count - (_historyIndex + 1));

                        _history.Add(pushed);
                        _historyIndex = _history.Count - 1;
                    }

                    _navigation = pushed;
                    StandInAddress = null;
                    _navigationChanged = true;
                    break;
                case NavigateBackEffect back:
                    if (_historyIndex > 0)
                    {
                        _historyIndex--;
                        _navigation = _history[_historyIndex];
                        StandInAddress = null;
                        _navigationChanged = true;
                        SyncAddressKeyTabsFromNavigationNoLock(writes, initial: false);
                        _reactions.Add(new UIClientReaction(NavigateInPlace: _navigation.Parameters, HasNavigateInPlace: true));
                    }
                    else
                    {
                        UINavigationRequest fallback = UINavigationAddress.Parse(back.Fallback);

                        if (IsSameRoute(fallback.Route, Route))
                        {
                            UINavigationRequest origin = _navigation;
                            _navigation = fallback;
                            StandInAddress = null;
                            _history[0] = fallback;
                            _navigationChanged = true;
                            SyncAddressKeyTabsFromNavigationNoLock(writes, initial: false);
                            _reactions.Add(new UIClientReaction(NavigateInPlace: fallback.Parameters, HasNavigateInPlace: true, FallbackOrigin: origin));
                        }
                    }

                    break;
                case DiscardFormEffect discard:
                    DiscardFormNoLock(discard.FormId);
                    break;
                case InsertTextEffect { ResolvedTarget: { } insertTarget } insert:
                    ApplyInsertTextNoLock(insert, insertTarget, source, depth, writes);
                    break;
                case RenameItemEffect { ResolvedTarget: { } renameTarget } rename:
                    OpenRenameNoLock(rename, renameTarget, source);
                    break;
                case ExpandFieldEffect { ResolvedTarget: { } expandTarget }:
                    OpenExpandedFieldNoLock(expandTarget, source);
                    break;
                case SetLanguageEffect or SetThemeEffect or SetThemeColorsEffect:
                    _languageOrThemeChanged = true;
                    if (!Transport.SessionHolds(effect))
                        _reactions.Add(new UIClientReaction(Setting: effect));
                    break;
                default:
                    break;
            }
        }
    }

    private ClientEffect ScopeEffectNoLock(ClientEffect effect, UIComponentAddress? source)
    {
        if (source is not { DynamicParameters.Length: > 0 }
            || effect.ResolvedComponentAddress is not UIComponentAddress resolved
            || resolved.DynamicParameters.Length > 0)
        {
            return effect;
        }

        if (!TryProjectTargetRowKeys(resolved, source, out var projectedKeys) || projectedKeys.Length == 0)
            return effect;

        return effect.WithResolvedComponentAddress(new UIComponentAddress(resolved.Id, projectedKeys));
    }

    private static string? NormalizeStandInAddress(string? initialAddress, UINavigationRequest navigation)
    {
        if (string.IsNullOrWhiteSpace(initialAddress))
            return null;

        UINavigationRequest requested = UINavigationAddress.Parse(initialAddress);
        if (IsSameRoute(requested.Route, navigation.Route))
            return null;

        UINavigationRequest normalized = new()
        {
            Route = UIRoutePath.Normalize(requested.Route),
            Parameters = requested.Parameters
        };
        return UINavigationAddress.Format(normalized);
    }

    private static bool IsSameRoute(string left, string right)
        => string.Equals(UIRoutePath.Normalize(left), UIRoutePath.Normalize(right), StringComparison.OrdinalIgnoreCase);

    private void ApplyInsertTextNoLock(InsertTextEffect insert, UIComponentAddress target, UIComponentAddress? source, int depth, List<UIClientWrite>? writes)
    {
        var text = ResolveInsertTextNoLock(insert, source);

        if (string.IsNullOrEmpty(text))
            return;

        UIComponentId targetId = target.Id;

        if (!View.Graph.TryGet(targetId, out _))
            return;

        if (!TryProjectTargetRowKeys(target, source, out var targetKeys))
            return;

        if (!IsShownNoLock(targetId, targetKeys) || !IsEnabledNoLock(targetId, targetKeys) || ReadNoLock(targetId, targetKeys, IInputComponent.IsReadOnlyProperty) is true)
            return;

        var current = ReadNoLock(targetId, targetKeys, IInputComponent.ValueProperty)?.ToString() ?? string.Empty;
        var next = current + text;

        if (ReadNoLock(targetId, targetKeys, ITextLengthComponent.MaxLengthProperty) is int maxLength and >= 0 && next.Length > maxLength)
            return;

        UIPropertyAddress address = new(new UIComponentAddress(targetId, targetKeys), IInputComponent.ValueProperty);
        CompiledUIBinding? binding = BindingOf(targetId, IInputComponent.ValueProperty);
        UIClientField field = FieldNoLock(address.Component);

        field.Touched = true;
        _ = _changedValidations.Add(address.Component);

        if (binding is { Mode: UIBindingMode.OnSubmit } && !_held.ContainsKey(address))
            _serverValues[address] = ReadNoLock(targetId, targetKeys, IInputComponent.ValueProperty);

        List<UIClientWrite> targetWrites = writes ?? [];
        WriteValueNoLock(address, next, local: true, depth + 1, targetWrites);
        var outOfBounds = JudgeBoundsNoLock(address.Component);

        if (binding is { Mode: UIBindingMode.OnSubmit })
        {
            _held[address] = next;
        }
        else if (binding is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
        {
            if (outOfBounds)
            {
                _ = field.WithheldByBounds.Add(IInputComponent.ValueProperty);
            }
            else
            {
                _ = field.WithheldByBounds.Remove(IInputComponent.ValueProperty);
                targetWrites.Add(new UIClientWrite(address, next));
            }
        }

        if (writes is null && targetWrites.Count > 0)
            _reactions.Add(new UIClientReaction(DeferredWrites: targetWrites));
    }

    private bool TryProjectTargetRowKeys(UIComponentAddress target, UIComponentAddress? source, out object?[] targetKeys)
    {
        var scopeDepth = View.Graph.GetItemScopes(target.Id).Count;

        if (target.DynamicParameters.Length > 0)
        {
            targetKeys = target.DynamicParameters;
            return targetKeys.Length == scopeDepth;
        }

        if (scopeDepth == 0)
        {
            targetKeys = [];
            return true;
        }

        if (source is UIComponentAddress src
            && View.Graph.GetSharedItemScopeDepth(src.Id, target.Id) >= scopeDepth
            && src.DynamicParameters.Length >= scopeDepth)
        {
            targetKeys = src.DynamicParameters[..scopeDepth];
            return true;
        }

        targetKeys = [];
        return false;
    }

    private string? ResolveInsertTextNoLock(InsertTextEffect insert, UIComponentAddress? source)
    {
        if (insert.ItemKey)
            return source is { DynamicParameters: { Length: > 0 } keys } && keys[^1] is { } key ? KeyString(key) : null;

        if (!insert.ItemValue)
            return insert.Text;

        if (source is not UIComponentAddress src)
            return null;

        List<UIDynamicParameterScope> scopes = ScopesNoLock(src.Id, src.DynamicParameters);

        if (scopes.Count > 0)
        {
            var rowItem = scopes[^1].Item;

            if (rowItem is IMenuItemModel { Value: UIPhrase modelValue } && Words(modelValue)?.Trim() is { Length: > 0 } trimmedModel)
                return trimmedModel;

            if (ItemContext.TryReadProperty(rowItem, nameof(IMenuItemModel.Value), out var rawValue) && Words(rawValue)?.Trim() is { Length: > 0 } trimmedWire)
                return trimmedWire;

            if (Words(ReadNoLock(src.Id, src.DynamicParameters, ITextBaseComponent.TitleProperty))?.Trim() is { Length: > 0 } sourceTitle)
                return sourceTitle;

            if (ItemContext.TryReadProperty(rowItem, nameof(IMenuItemModel.Title), out var itemTitle) && Words(itemTitle)?.Trim() is { Length: > 0 } rowTitle)
                return rowTitle;

            return null;
        }

        return Words(ReadNoLock(src.Id, src.DynamicParameters, ITextBaseComponent.TitleProperty))?.Trim() is { Length: > 0 } title ? title : null;
    }

    private void OpenRenameNoLock(RenameItemEffect rename, UIComponentAddress target, UIComponentAddress? source)
    {
        if (!TryProjectTargetRowKeys(target, source, out var targetKeys))
            return;

        if (rename.Key is { Length: > 0 } itemKey)
            _ = _openedRenames.Add(new UIComponentAddress(target.Id, [.. targetKeys, itemKey]));
        else
            _ = _openedRenames.Add(new UIComponentAddress(target.Id, targetKeys));
    }

    private void OpenExpandedFieldNoLock(UIComponentAddress target, UIComponentAddress? source)
    {
        if (!View.Graph.TryGet(target.Id, out _) || !TryProjectTargetRowKeys(target, source, out var targetKeys))
            return;

        if (ResolveAtTierNoLock<bool>(ReadNoLock(target.Id, targetKeys, IExpandableInputComponent.ExpandableProperty)) is not true)
            return;

        if (!IsShownNoLock(target.Id, targetKeys) || !IsEnabledNoLock(target.Id, targetKeys))
            return;

        UIComponentAddress next = new(target.Id, targetKeys);
        if (_expandedField != next)
        {
            _expandedField = next;
            _dialogsChanged = true;
        }
    }

    private string? ResolveOpenDialogKeyNoLock(OpenDialogEffect open)
    {
        if (!string.IsNullOrEmpty(open.DialogKey))
            return open.DialogKey;

        if (open.ResolvedSource is not UIComponentAddress source)
            return null;

        var raw = ReadNoLock(source.Id, [.. source.DynamicParameters], IInputComponent.ValueProperty)
            ?? ReadNoLock(source.Id, [.. source.DynamicParameters], TabsComponent.SelectedKeyProperty);
        var value = raw?.ToString();

        if (string.IsNullOrEmpty(value))
            return null;

        return open.DialogKeys is null
            ? value
            : open.DialogKeys.TryGetValue(value, out var mapped) ? mapped : null;
    }

    /// <summary>A dialog the page's view declares; one it does not is refused, as the runtime drops it and the page finds nothing.</summary>
    private CompiledDialog DeclaredDialog(string dialogKey)
        => View.FindDialog(dialogKey) ?? throw new InvalidOperationException($"An effect names dialog '{dialogKey}', which the page's view does not declare.");

    /// <summary>
    /// The viewer's own close of an open dialog, as the page runs it: the edit of a form under its key goes first, then its close is
    /// raised on its content once the act is done.
    /// </summary>
    private void CloseAsTheViewerNoLock(CompiledDialog dialog)
    {
        if (!_openDialogs.Contains(dialog.Key))
            return;

        DiscardDialogFormNoLock(dialog);
        _ = _openDialogs.Remove(dialog.Key);
        _dialogsChanged = true;
        _reactions.Add(new UIClientReaction(DialogClosed: dialog.RootComponentId));
    }

    /// <summary>Lets the edit of a form under the dialog's key go where a field of it stands in the dialog, as the page's dismiss does.</summary>
    private void DiscardDialogFormNoLock(CompiledDialog dialog)
    {
        foreach (UIComponentNode node in View.Graph.All)
        {
            if (!StandsUnder(node.ComponentId, dialog.RootComponentId))
                continue;

            foreach (UIComponentAddress address in EnumerateFieldAddressesNoLock(node.ComponentId))
            {
                if (IsInFormNoLock(address, dialog.Key))
                {
                    DiscardFormNoLock(dialog.Key);
                    return;
                }
            }
        }

        foreach (UIPropertyAddress held in _held.Keys)
        {
            if (StandsUnder(held.Component.Id, dialog.RootComponentId) && IsInFormNoLock(held.Component, dialog.Key))
            {
                DiscardFormNoLock(dialog.Key);
                return;
            }
        }

        foreach (UIComponentAddress field in _fields.Keys)
        {
            if (StandsUnder(field.Id, dialog.RootComponentId) && IsInFormNoLock(field, dialog.Key))
            {
                DiscardFormNoLock(dialog.Key);
                return;
            }
        }
    }

    private bool StandsUnder(UIComponentId componentId, UIComponentId root)
    {
        for (UIComponentId? at = componentId; at is UIComponentId id; at = View.Graph.GetRequired(id).ParentId)
        {
            if (id.Equals(root))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Lets a form's held edits go, as the page's discard does: each field shows the server's latest value again, and what was said of
    /// the form's fields — the rules', the bounds' and the server's words, and that they were visited — goes with them. The controller's
    /// bound message stays its author's to take off.
    /// </summary>
    private void DiscardFormNoLock(string formId)
    {
        HashSet<UIPropertyAddress>? discarded = null;

        foreach (UIPropertyAddress address in _held.Keys)
        {
            if (IsInFormNoLock(address.Component, formId))
                _ = (discarded ??= []).Add(address);
        }

        foreach (KeyValuePair<UIComponentAddress, UIClientField> field in _fields)
        {
            if (field.Value.WithheldByBounds.Count == 0 || !IsInFormNoLock(field.Key, formId))
                continue;

            foreach (UIProperty property in field.Value.WithheldByBounds)
                _ = (discarded ??= []).Add(new UIPropertyAddress(field.Key, property));
        }

        if (discarded is not null)
        {
            foreach (UIPropertyAddress address in discarded)
            {
                _ = _held.Remove(address);
                if (_serverValues.Remove(address, out var server))
                    WriteValueNoLock(address, server, local: false, depth: 0, writes: []);
            }
        }

        // After the values: their restore judged the fields again, and that goes too.
        foreach (KeyValuePair<UIComponentAddress, UIClientField> field in _fields)
        {
            if (!IsInFormNoLock(field.Key, formId))
                continue;

            field.Value.Touched = false;
            field.Value.Failing.Clear();
            field.Value.WithheldByBounds.Clear();
            field.Value.Refusal = null;
            field.Value.BoundRefusal = null;
            field.Value.GateRefused = false;
            field.Value.LastEditedEnd = false;
            _ = _changedValidations.Add(field.Key);
        }
    }

    /// <summary>Starts the page again from a fresh snapshot where the server asked for a full resync.</summary>
    private async Task ResyncIfAskedAsync(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (!_resync)
                return;

            _resync = false;
            _fullResyncOccurred = true;
            HoldsUnsavedWork = false;
            ClearValueEntriesNoLock();
            _rows.Clear();
            _openedRenames.Clear();
            _openContextMenu = null;
            if (_expandedField is not null)
            {
                _expandedField = null;
                _dialogsChanged = true;
            }

            // A held field keeps the reader's edit through the rebuild, as the page's input does; the snapshot's value waits aside.
            foreach (KeyValuePair<UIPropertyAddress, object?> held in _held)
                SetValueEntryNoLock(held.Key, held.Value);

            foreach (KeyValuePair<UIComponentAddress, UIClientField> field in _fields)
            {
                if (!HasHeldPropertyNoLock(field.Key))
                {
                    field.Value.WithheldByBounds.Clear();
                    field.Value.Refusal = null;
                    field.Value.BoundRefusal = null;
                    field.Value.GateRefused = false;
                }
            }
        }

        await StartCoreAsync(keepNavigation: true, cancellationToken).ConfigureAwait(false);
    }

    internal void ResetForFreshRuntime()
    {
        PendingClientCommand[] orphaned;

        lock (_sync)
        {
            _resync = false;
            _fullResyncOccurred = true;
            HoldsUnsavedWork = false;
            ClearValueEntriesNoLock();
            _rows.Clear();
            _openedRenames.Clear();
            _openContextMenu = null;
            if (_openDrawer is not null)
            {
                _openDrawer = null;
                _dialogsChanged = true;
            }

            if (_expandedField is not null)
            {
                _expandedField = null;
                _dialogsChanged = true;
            }

            _held.Clear();
            _serverValues.Clear();

            foreach (UIComponentAddress fieldAddress in _fields.Keys)
                _ = _changedValidations.Add(fieldAddress);
            _fields.Clear();

            if (_openDialogs.Count > 0)
            {
                _openDialogs.Clear();
                _dialogsChanged = true;
            }

            _reactions.Clear();
            orphaned = TakePendingCommandsNoLock();
        }

        InvalidOperationException failure = new("The server runtime was replaced before the background command completed.");
        for (var i = 0; i < orphaned.Length; i++)
            _ = orphaned[i].Completion.TrySetException(failure);
    }

    internal void CancelPendingCommands(Exception exception)
    {
        PendingClientCommand[] orphaned;

        lock (_sync)
            orphaned = TakePendingCommandsNoLock();

        for (var i = 0; i < orphaned.Length; i++)
            _ = orphaned[i].Completion.TrySetException(exception);
    }

    private PendingClientCommand[] TakePendingCommandsNoLock()
    {
        if (_pendingCommands.Count == 0)
            return [];

        PendingClientCommand[] snapshot = [.. _pendingCommands.Values];
        _pendingCommands.Clear();
        return snapshot;
    }

    private void ClearValueEntriesNoLock()
    {
        _values.Clear();
        _scopedValues.Clear();
        _valuesByRow.Clear();
        _rowKeysByHost.Clear();
        _redirectedTargets.Clear();
        _contentValues.Clear();
        _visibleRowsCache.Clear();
        _visibleRowsStamp++;
    }

    private bool HasHeldPropertyNoLock(UIComponentAddress component)
    {
        foreach (UIPropertyAddress held in _held.Keys)
        {
            if (held.Component == component)
                return true;
        }

        return false;
    }
}
