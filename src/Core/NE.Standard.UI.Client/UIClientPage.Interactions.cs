using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

public partial class UIClientPage
{
    // The client's own bound on a chain of interactions answering each other.
    private const int MaxInteractionDepth = 8;

    /// <summary>Sends a command and applies its answer, the event's before- and after- interactions around it.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best-effort after-interaction write flush must not mask the original command exception.")]
    private async Task<UIClientCommandResult> SendCommandAsync(UICommandRequest request, UIComponentAddress? source, string? eventName, CancellationToken cancellationToken)
    {
        List<UIClientWrite> writes = [];
        var requestId = Interlocked.Increment(ref _nextRequestId);
        UICommandRequest trackedRequest = new()
        {
            EventId = request.EventId,
            Action = request.Action,
            DynamicParameters = request.DynamicParameters,
            RequestId = requestId,
            SettlesValue = request.SettlesValue,
            SettledComponents = request.SettledComponents
        };
        PendingClientCommand pending = new();
        int mark;

        lock (_sync)
        {
            mark = _effects.Count;
            _pendingCommands[requestId] = pending;

            if (source is UIComponentAddress before)
                RunEventInteractionsNoLock(before, EventNames.BeforePrefix + eventName, writes, pending.DirectEffects);
        }

        try
        {
            await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_sync)
                _ = _pendingCommands.Remove(requestId);
            throw;
        }

        UICommandExecutionResult result;

        try
        {
            result = await Transport.ProcessEventAsync(trackedRequest, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await CleanupFailedCommandAsync(requestId, source, eventName, writes, cancellationToken).ConfigureAwait(false);
            throw;
        }

        var detached = result.Accepted;
        if (detached)
        {
            lock (_sync)
            {
                ApplyNoLock(result.Changes.For(Transport.InstanceId));
                ApplyEffectsNoLock(result.Command.Effects, collector: pending.DirectEffects);
            }

            NotifyIfChanged();

            try
            {
                result = await pending.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await CleanupFailedCommandAsync(requestId, source, eventName, writes, cancellationToken).ConfigureAwait(false);
                throw;
            }
        }
        else
        {
            lock (_sync)
                _ = _pendingCommands.Remove(requestId);
        }

        writes.Clear();

        lock (_sync)
        {
            ApplyNoLock(result.Changes.For(Transport.InstanceId));
            ApplyEffectsNoLock(result.Command.Effects, collector: pending.DirectEffects);

            if (source is UIComponentAddress after)
                RunEventInteractionsNoLock(after, EventNames.AfterPrefix + eventName, writes, pending.DirectEffects);
        }

        await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
        await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
        await RunReactionsAsync(cancellationToken).ConfigureAwait(false);
        NotifyIfChanged();

        return UIClientCommandResult.Answered(result.Command.Success, result.Command.Error, detached ? [.. pending.DirectEffects] : EffectsSince(mark));
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best-effort after-interaction write flush must not mask the original command exception.")]
    private async Task CleanupFailedCommandAsync(int requestId, UIComponentAddress? source, string? eventName, List<UIClientWrite> writes, CancellationToken cancellationToken)
    {
        writes.Clear();

        lock (_sync)
        {
            _ = _pendingCommands.Remove(requestId);

            if (source is UIComponentAddress failedAfter)
                RunEventInteractionsNoLock(failedAfter, EventNames.AfterPrefix + eventName, writes);
        }

        if (writes.Count > 0 && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                await SendValuesAsync(writes, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
            }
        }

        NotifyIfChanged();
    }

    /// <summary>
    /// Runs what effects left for after the act, once the lock is let go: a dialog the viewer closed raises its close on its content —
    /// its <c>OnClose</c> — a language or theme the page switched to is stored in the session, and an in-place back navigation notifies the runtime.
    /// </summary>
    private async Task RunReactionsAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            UIClientReaction reaction;

            lock (_sync)
            {
                if (_reactions.Count == 0)
                    return;

                reaction = _reactions[0];
                _reactions.RemoveAt(0);
            }

            if (reaction.DeferredWrites is { Count: > 0 } deferredWrites)
            {
                await SendValuesAsync(deferredWrites, cancellationToken).ConfigureAwait(false);
            }
            else if (reaction.DialogOpened is UIComponentId openedRoot)
            {
                _ = await DispatchCoreAsync(openedRoot, [], EventNames.Open, [], cancellationToken).ConfigureAwait(false);
            }
            else if (reaction.DialogClosed is UIComponentId root)
            {
                _ = await DispatchCoreAsync(root, [], EventNames.Close, [], cancellationToken).ConfigureAwait(false);
            }
            else if (reaction.Setting is ClientEffect setting)
            {
                await ReportSettingAsync(setting, cancellationToken).ConfigureAwait(false);
            }
            else if (reaction.HasNavigateInPlace && Transport.HasController)
            {
                UICommandExecutionResult navResult = await Transport.NavigateInPlaceAsync(reaction.NavigateInPlace, cancellationToken).ConfigureAwait(false);

                lock (_sync)
                {
                    if (reaction.FallbackOrigin is UINavigationRequest origin && Array.Exists(navResult.Command.Effects, static effect => effect is NavigateEffect))
                    {
                        _navigation = origin;
                        _history[0] = origin;
                    }

                    ApplyNoLock(navResult.Changes.For(Transport.InstanceId));
                    ApplyEffectsNoLock(navResult.Command.Effects);
                }

                await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Stores a language, theme or colours the page switched to in its session, and reaches the session's pages with it.</summary>
    private async Task ReportSettingAsync(ClientEffect setting, CancellationToken cancellationToken)
    {
        await Transport.ApplySettingAsync(setting, cancellationToken).ConfigureAwait(false);

        lock (_sync)
            _languageOrThemeChanged = true;

        await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends values to the server in one change set and applies the answer — a refusal among them.</summary>
    private async Task SendValuesAsync(IReadOnlyList<UIClientWrite> writes, CancellationToken cancellationToken)
    {
        if (writes.Count == 0 || !Transport.HasController)
            return;

        ClientValueUIUpdate[] updates = new ClientValueUIUpdate[writes.Count];

        for (var i = 0; i < writes.Count; i++)
        {
            UIPropertyAddress address = writes[i].Address;

            updates[i] = new ClientValueUIUpdate { Address = address, Value = writes[i].Value };

            // The value it takes clears a refusal of the one before; a new refusal comes back in the answer.
            lock (_sync)
            {
                UIClientField field = FieldNoLock(address.Component);

                field.Refusal = null;
                field.GateRefused = false;
                _ = _changedValidations.Add(address.Component);
            }
        }

        ServerChangeSet answer = await Transport.ProcessChangeSetAsync(new ClientChangeSet { Updates = updates }, cancellationToken).ConfigureAwait(false);

        ApplyReceivedChanges(answer);
        MarkRevertedWrites(writes, answer);
        await ResyncIfAskedAsync(cancellationToken).ConfigureAwait(false);
    }

    private void MarkRevertedWrites(IReadOnlyList<UIClientWrite> writes, ServerChangeSet answer)
    {
        if (answer.IsEmpty)
            return;

        lock (_sync)
        {
            for (var i = 0; i < writes.Count; i++)
            {
                if (WasWriteReverted(answer, writes[i].Address))
                {
                    FieldNoLock(writes[i].Address.Component).GateRefused = true;
                    _ = _changedValidations.Add(writes[i].Address.Component);
                }
            }
        }
    }

    private static bool WasWriteReverted(ServerChangeSet answer, UIPropertyAddress written)
    {
        for (var i = 0; i < answer.Updates.Length; i++)
        {
            if (answer.Updates[i] is ServerValueUIUpdate reverted
                && reverted.Address.Component.Id == written.Component.Id
                && reverted.Address.Property == written.Property
                && HasRowKeyPrefix(written.Component.DynamicParameters, reverted.Address.Component.DynamicParameters))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasRowKeyPrefix(object?[] full, object?[] prefix)
    {
        if (prefix.Length > full.Length)
            return false;

        for (var i = 0; i < prefix.Length; i++)
        {
            if (prefix[i] is not null && !Equals(full[i], prefix[i]))
                return false;
        }

        return true;
    }

    private List<ClientEffect> EffectsSince(int mark)
    {
        lock (_sync)
            return mark >= _effects.Count ? [] : _effects.GetRange(mark, _effects.Count - mark);
    }

    /// <summary>
    /// Holds a value at an address — sent, typed, or an interaction's — and runs what reads it: the field's change rules and the
    /// interactions whose source it is; a value an interaction wrote locally to a property bound to write back is owed to the server.
    /// </summary>
    private void WriteValueNoLock(UIPropertyAddress address, object? value, bool local, int depth, List<UIClientWrite> writes)
    {
        SetValueEntryNoLock(address, value);
        _ = _changedProperties.Add(address);
        SyncTabAddressKeyOnWriteNoLock(address, value);

        if (address.Property == IInputComponent.ValidationProperty)
        {
            FieldNoLock(address.Component).Touched = true;
            _ = _changedValidations.Add(address.Component);
        }
        else
        {
            EvaluateRulesNoLock(address.Component, UIValidationTrigger.Change, address.Property);
        }

        if (address.Property == IInputComponent.ValueProperty)
            EvaluateRulesAgainstNoLock(address.Component);

        if (depth > MaxInteractionDepth)
            return;

        foreach (CompiledUIInteraction interaction in View.Interactions.GetBySource(new UIPropertyAddress(address.Component.Id, address.Property)))
            ApplyInteractionNoLock(interaction, address.Component.DynamicParameters, local, value, depth, writes);
    }

    private void RunEventInteractionsNoLock(UIComponentAddress source, string eventName, List<UIClientWrite> writes, List<ClientEffect>? collector = null)
    {
        foreach (CompiledUIInteraction interaction in View.Interactions.GetBySource(new CompiledUIEventAddress(source.Id, eventName)))
        {
            if (IsRowsOwn(interaction, source.DynamicParameters))
                ApplyInteractionNoLock(interaction, source.DynamicParameters, local: true, sourceValue: true, depth: 0, writes, collector);
        }
    }

    /// <summary>Whether the event, raised in this row, is a row's own interaction's, which the page runs in place of the event's command.</summary>
    private bool TakesRowEvent(UIComponentAddress source, string eventName)
    {
        foreach (CompiledUIInteraction interaction in View.Interactions.GetBySource(new CompiledUIEventAddress(source.Id, eventName)))
        {
            if (interaction.RowKey is not null && IsRowsOwn(interaction, source.DynamicParameters))
                return true;
        }

        return false;
    }

    /// <summary>An interaction as the client runs it: its effect while the condition holds, else the value it writes to its target.</summary>
    private void ApplyInteractionNoLock(CompiledUIInteraction interaction, object?[] rowKeys, bool local, object? sourceValue, int depth, List<UIClientWrite> writes, List<ClientEffect>? collector = null)
    {
        var matches = UIComparisonEvaluator.Evaluate(sourceValue, interaction.Operator, interaction.Value);

        if (interaction.ActionKind == UIInteractionActionKind.Effect)
        {
            if (matches && interaction.Effect is { } effect)
            {
                UIComponentId? sourceId = interaction.Source?.Component.Id ?? interaction.SourceEvent?.ComponentId;
                UIComponentAddress? sourceAddress = sourceId is UIComponentId id ? new UIComponentAddress(id, rowKeys) : null;
                ApplyEffectsNoLock([effect], sourceAddress, depth, writes, collector);
            }

            return;
        }

        if (interaction.Target is not UIPropertyAddress target)
            return;

        var next = interaction.ActionKind == UIInteractionActionKind.CopyValue
            ? IsBlank(sourceValue) ? interaction.FalseValue : sourceValue
            : matches ? interaction.TrueValue : interaction.FalseValue;
        var targetDepth = View.Graph.GetItemScopes(target.Component.Id).Count;
        UIComponentId? originId = interaction.Source?.Component.Id ?? interaction.SourceEvent?.ComponentId;
        var sharedDepth = originId is UIComponentId origin ? View.Graph.GetSharedItemScopeDepth(origin, target.Component.Id) : targetDepth;

        if (sharedDepth < targetDepth || rowKeys.Length < targetDepth)
            return;

        var keys = rowKeys[..targetDepth];
        UIPropertyAddress address = new(new UIComponentAddress(target.Component.Id, keys), target.Property);

        WriteValueNoLock(address, next, local, depth + 1, writes);

        // Only what the page wrote itself: an interaction answering a server change must not echo it back.
        if (local && BindingOf(target.Component.Id, target.Property) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
            writes.Add(new UIClientWrite(address, next));
    }

    private static bool IsBlank(object? value)
        => value is null || (value is string text && string.IsNullOrWhiteSpace(text));

    /// <summary>Evaluates a field's rules of one trigger against the value it holds — those on <paramref name="property"/> alone where given.</summary>
    private void EvaluateRulesNoLock(UIComponentAddress component, UIValidationTrigger trigger, UIProperty? property)
    {
        IReadOnlyList<CompiledUIValidationRule> rules = View.Validations.GetByComponent(component.Id);

        if (rules.Count == 0)
            return;

        UIClientField field = FieldNoLock(component);

        foreach (CompiledUIValidationRule rule in rules)
        {
            if (rule.Trigger == trigger && (property is not UIProperty only || rule.Target.Property == only))
                JudgeNoLock(component, rule, field);
        }
    }

    /// <summary>
    /// Judges one rule against the value a field holds, compared with the rule's value or with the value of the field it names — in
    /// the field's row, else standing in no row — as the page reads it.
    /// </summary>
    private void JudgeNoLock(UIComponentAddress component, CompiledUIValidationRule rule, UIClientField field)
    {
        var value = ReadNoLock(component.Id, component.DynamicParameters, rule.Target.Property);
        var comparand = rule.ValueSource is UIPropertyAddress source
            ? ReadNoLock(source.Component.Id, component.DynamicParameters[..Math.Min(component.DynamicParameters.Length, View.Graph.GetSharedItemScopeDepth(component.Id, source.Component.Id))], source.Property)
            : rule.Value;

        if (PassesRule(value, rule.Operator, comparand))
            _ = field.Failing.Remove(rule);
        else
            _ = field.Failing.Add(rule);

        _ = _changedValidations.Add(component);
    }

    /// <summary>
    /// Whether a value passes a rule as the page's validation judges it (<c>validation-engine.ts</c>): every rule but
    /// <see cref="UIComparisonOperator.Required"/> passes on an empty value, so an empty field says only that it is required.
    /// </summary>
    private static bool PassesRule(object? value, UIComparisonOperator @operator, object? comparand)
        => (@operator != UIComparisonOperator.Required && IsEmptyValue(value)) || UIComparisonEvaluator.Evaluate(value, @operator, comparand);

    /// <summary>Nothing given: what <see cref="UIComparisonOperator.Required"/> refuses, but a toggle's <see langword="false"/>, which is a value.</summary>
    private static bool IsEmptyValue(object? value)
        => value is not false && !UIComparisonEvaluator.Evaluate(value, UIComparisonOperator.Required, null);

    /// <summary>
    /// Judges again the rules that compare with this field's value — "Password again" as "New password" changes — in the field's own
    /// row, or in each row the page holds a field of where it stands outside them. Every write here is a settled value (typed and left,
    /// given, an interaction's), so a Change and a Blur rule are judged, as the page judges them on a commit; a submit's rules wait.
    /// </summary>
    private void EvaluateRulesAgainstNoLock(UIComponentAddress source)
    {
        foreach (CompiledUIValidationRule rule in View.Validations.All)
        {
            if (rule.Trigger == UIValidationTrigger.Submit || rule.ValueSource is not UIPropertyAddress named || named.Component.Id != source.Id)
                continue;

            UIComponentId target = rule.Target.Component.Id;

            if (!View.Graph.SharesOuterItemScopes(source.Id, target))
                continue;

            if (View.Graph.GetItemScopes(target).Count == source.DynamicParameters.Length)
            {
                UIComponentAddress field = new(target, source.DynamicParameters);

                JudgeNoLock(field, rule, FieldNoLock(field));
                continue;
            }

            foreach ((UIComponentAddress field, UIClientField state) in _fields)
            {
                if (field.Id == target && field.DynamicParameters.Length > source.DynamicParameters.Length && field.DynamicParameters.AsSpan(0, source.DynamicParameters.Length).SequenceEqual(source.DynamicParameters, EqualityComparer<object?>.Default))
                    JudgeNoLock(field, rule, state);
            }
        }
    }

    /// <summary>
    /// The strongest message a field shows: the page's refusal of a value past its bounds, the server's refusal, the controller's bound
    /// message, or a failing rule's once the reader has been in the field — the graver first, the first of equals.
    /// </summary>
    internal (UIPhrase Message, UIValidationSeverity Severity, bool Content)? Message(UIComponentId componentId, object?[] rowKeys)
    {
        lock (_sync)
            return MessageNoLock(new UIComponentAddress(componentId, rowKeys));
    }

    private (UIPhrase Message, UIValidationSeverity Severity, bool Content)? MessageNoLock(UIComponentAddress component)
    {
        UIClientField field = FieldNoLock(component);
        (UIPhrase Message, UIValidationSeverity Severity, bool Content)? strongest = null;

        if (field.BoundRefusal is { } outOfBounds)
            strongest = (outOfBounds, UIValidationSeverity.Error, false);

        if (field.Refusal is { } refusal && Graver(refusal.Severity, strongest))
            strongest = (refusal.Message, refusal.Severity, refusal.Content);

        if (ReadNoLock(component.Id, component.DynamicParameters, IInputComponent.ValidationProperty) is UIValidationMessage bound && Graver(bound.Severity, strongest))
        {
            var boundContent = _contentValues.Contains(new UIPropertyAddress(component, IInputComponent.ValidationProperty));
            strongest = (bound.Message, bound.Severity, boundContent);
        }

        if (!field.Touched)
            return strongest;

        foreach (CompiledUIValidationRule rule in View.Validations.GetByComponent(component.Id))
        {
            if (field.Failing.Contains(rule) && Graver(rule.Severity, strongest))
                strongest = (rule.Message, rule.Severity, false);
        }

        return strongest;
    }

    private static bool Graver(UIValidationSeverity severity, (UIPhrase Message, UIValidationSeverity Severity, bool Content)? than)
        => than is null || severity < than.Value.Severity;

    /// <summary>Writes active validation messages of fields using <c>ValidationInto</c> onto their target component properties.</summary>
    internal void SyncRedirectedValidationMessagesNoLock()
    {
        if (View.Validations.MessageTargets.Count == 0 || (_changedValidations.Count == 0 && !_languageOrThemeChanged && !_fullResyncOccurred))
            return;

        Dictionary<UIPropertyAddress, List<string>>? gathered = null;

        foreach (UIComponentNode node in View.Graph.All)
        {
            if (!View.Validations.TryGetMessageTarget(node.ComponentId, out UIPropertyAddress target))
                continue;

            var targetDepth = View.Graph.GetItemScopes(target.Component.Id).Count;
            var sharedDepth = View.Graph.GetSharedItemScopeDepth(node.ComponentId, target.Component.Id);

            if (sharedDepth < targetDepth)
                continue;

            foreach (UIComponentAddress field in EnumerateFieldAddressesNoLock(node.ComponentId))
            {
                if (field.DynamicParameters.Length < targetDepth
                    || MessageNoLock(field) is not { } message
                    || Words(message.Message, !message.Content) is not { Length: > 0 } words)
                {
                    continue;
                }

                var targetKeys = field.DynamicParameters[..targetDepth];
                UIPropertyAddress targetAddress = new(new UIComponentAddress(target.Component.Id, targetKeys), target.Property);

                gathered ??= [];
                if (!gathered.TryGetValue(targetAddress, out List<string>? lines))
                {
                    lines = [];
                    gathered.Add(targetAddress, lines);
                }

                lines.Add(words);
            }
        }

        if (_redirectedTargets.Count > 0)
        {
            List<UIPropertyAddress>? cleared = null;

            foreach (UIPropertyAddress previous in _redirectedTargets)
            {
                if (gathered is null || !gathered.ContainsKey(previous))
                    (cleared ??= []).Add(previous);
            }

            if (cleared is not null)
            {
                for (var i = 0; i < cleared.Count; i++)
                {
                    UIPropertyAddress address = cleared[i];
                    _ = _redirectedTargets.Remove(address);

                    if (View.State.TryGetValue(address.Component.Id, address.Property, out CompiledUIPropertyValue? compiled) && compiled.Value is not null)
                        SetValueEntryNoLock(address, null);
                    else
                        _ = RemoveValueEntryNoLock(address);

                    _ = _changedProperties.Add(address);
                }
            }
        }

        if (gathered is null)
            return;

        foreach ((UIPropertyAddress targetAddress, List<string> lines) in gathered)
        {
            var joined = string.Join('\n', lines);

            if (!_values.TryGetValue(targetAddress, out var existing) || !Equals(existing, joined))
            {
                SetValueEntryNoLock(targetAddress, joined);
                _ = _changedProperties.Add(targetAddress);
            }

            _ = _redirectedTargets.Add(targetAddress);
        }
    }
}
