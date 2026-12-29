using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Localization;

namespace NE.Standard.UI.Client;

/// <summary>A value the page owes the server: one an interaction wrote to a property bound to write back.</summary>
internal sealed record UIClientWrite(UIPropertyAddress Address, object? Value);

/// <summary>What an effect or bound change leaves the page to do once the act that brought it is done.</summary>
internal sealed record UIClientReaction(UIComponentId? DialogOpened = null, UIComponentId? DialogClosed = null, ClientEffect? Setting = null, IReadOnlyDictionary<string, object?>? NavigateInPlace = null, bool HasNavigateInPlace = false, UINavigationRequest? FallbackOrigin = null, IReadOnlyList<UIClientWrite>? DeferredWrites = null);

/// <summary>The server's refusal of a field's value, shown until a value it takes replaces it or the controller gives that property again.</summary>
internal sealed record UIClientRefusal(UIPhrase Message, UIValidationSeverity Severity, UIProperty Property, bool Content = false);

internal sealed class PendingClientCommand
{
    public TaskCompletionSource<UICommandExecutionResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<ClientEffect> DirectEffects { get; } = [];
}

/// <summary>
/// What the page knows of one field: the rules it fails, whether the reader has been in it, the server's refusal, and the page's own
/// of a value past the field's bounds.
/// </summary>
internal sealed class UIClientField
{
    public HashSet<CompiledUIValidationRule> Failing { get; } = [];

    public HashSet<UIProperty> WithheldByBounds { get; } = [];

    public bool Touched { get; set; }

    public UIClientRefusal? Refusal { get; set; }

    public UIPhrase? BoundRefusal { get; set; }

    public bool GateRefused { get; set; }

    public bool LastEditedEnd { get; set; }
}

public partial class UIClientPage
{
    /// <summary>
    /// Writes a value as a reader does: typed in — the field's change rules and the interactions reading it run — judged against its
    /// bounds, committed to the server, or held for its form's submit where its binding says so, then the field's change command,
    /// then its blur rules.
    /// </summary>
    internal async Task<UIClientCommandResult> SetValueAsync(UIComponentId componentId, object?[] rowKeys, UIProperty property, object? value, CancellationToken cancellationToken)
    {
        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        UIComponentNode node = EnsureActionable(componentId, rowKeys, "write to");

        if (Read(componentId, rowKeys, IInputComponent.IsReadOnlyProperty) is true)
            throw new InvalidOperationException($"'{node.AuthoringId}' is read-only: a reader cannot write to it.");

        EnsureGivable(node, rowKeys, property, value);

        UIPropertyAddress address = new(new UIComponentAddress(componentId, rowKeys), property);
        CompiledUIBinding? binding = BindingOf(componentId, property);
        List<UIClientWrite> writes = [];
        int mark;
        bool outOfBounds;

        lock (_sync)
        {
            mark = _effects.Count;
            UIClientField field = FieldNoLock(address.Component);
            field.Touched = true;
            if (property == IPeriodInputComponent.EndValueProperty)
                field.LastEditedEnd = true;
            else if (property == IInputComponent.ValueProperty)
                field.LastEditedEnd = false;

            _ = _changedValidations.Add(address.Component);

            // From the first edit on, the server's value waits aside for a discard to put back; a push meanwhile lands there.
            var prior = ReadNoLock(componentId, rowKeys, property);
            var hadServerValue = _serverValues.ContainsKey(address);

            WriteValueNoLock(address, value, local: true, depth: 0, writes);
            outOfBounds = JudgeBoundsNoLock(address.Component);

            if (binding is { Mode: UIBindingMode.OnSubmit })
            {
                if (!hadServerValue)
                    _serverValues[address] = prior;

                _held[address] = value;
            }
            else if (binding is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
            {
                if (outOfBounds)
                {
                    if (!hadServerValue && !field.WithheldByBounds.Contains(property))
                        _serverValues[address] = prior;

                    _ = field.WithheldByBounds.Add(property);
                }
                else
                {
                    _ = field.WithheldByBounds.Remove(property);
                    _ = _serverValues.Remove(address);
                }
            }
        }

        // A value past the bounds stays the reader's and is never sent: the controller keeps the last one it took.
        if (!outOfBounds && binding is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
            writes.Insert(0, new UIClientWrite(address, value));

        await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
        await RunReactionsAsync(cancellationToken).ConfigureAwait(false);

        bool refused;

        lock (_sync)
            refused = FieldNoLock(address.Component).Refusal is not null || FieldNoLock(address.Component).GateRefused;

        // An .OnChange command never runs for a value the page or the server refused.
        UIClientCommandResult result = outOfBounds || refused
            ? UIClientCommandResult.Refused($"The {(outOfBounds ? "page" : "server")} refused the value written to '{node.AuthoringId}'.")
            : View.Events.TryGet(new CompiledUIEventAddress(componentId, EventNames.Change), out _)
                ? await DispatchCoreAsync(componentId, rowKeys, EventNames.Change, [], cancellationToken).ConfigureAwait(false)
                : UIClientCommandResult.RanOnPage(EffectsSince(mark));

        // The reader leaves the field.
        lock (_sync)
            EvaluateRulesNoLock(address.Component, UIValidationTrigger.Blur, property: null);

        NotifyIfChanged();

        return result;
    }

    /// <summary>The component, where a reader could act on it: shown, and neither disabled nor loading.</summary>
    private UIComponentNode EnsureActionable(UIComponentId componentId, object?[] rowKeys, string act)
    {
        UIComponentNode node = View.Graph.GetRequired(componentId);

        if (!IsShown(componentId, rowKeys))
            throw new InvalidOperationException($"'{node.AuthoringId}' is not shown: a reader cannot {act} it.");

        if (!IsEnabled(componentId, rowKeys))
            throw new InvalidOperationException($"'{node.AuthoringId}' is disabled or loading: a reader cannot {act} it.");

        return node;
    }

    /// <summary>
    /// Refuses a value no reader could give the field: a slider's or a calendar's past its bounds, which it never moves to, and a
    /// number its field strips as it is typed — a negative where it takes none, a fraction where it takes whole numbers.
    /// </summary>
    private void EnsureGivable(UIComponentNode node, object?[] rowKeys, UIProperty property, object? value)
    {
        if (node.TypeKey == NumberInputComponent.ComponentTypeKey && AsNumber(value) is double number)
        {
            if (number < 0 && Read(node.ComponentId, rowKeys, NumberInputComponent.AllowNegativeProperty) is false)
                throw new InvalidOperationException($"'{node.AuthoringId}' takes no negative number: a reader cannot type {UIScriptNumber.Format(number)}.");

            if (number != Math.Truncate(number) && Read(node.ComponentId, rowKeys, NumberInputComponent.AllowDecimalsProperty) is false)
                throw new InvalidOperationException($"'{node.AuthoringId}' takes whole numbers: a reader cannot type {UIScriptNumber.Format(number)}.");

            return;
        }

        if ((node.TypeKey != SliderComponent.ComponentTypeKey && node.TypeKey != CalendarComponent.ComponentTypeKey) || !IsValueProperty(property))
            return;

        if (Order(value, Read(node.ComponentId, rowKeys, IBoundedInputComponent.MinProperty)) < 0 || Order(value, Read(node.ComponentId, rowKeys, IBoundedInputComponent.MaxProperty)) > 0)
            throw new InvalidOperationException($"'{node.AuthoringId}' moves only between its Min and Max: a reader cannot give it {value}.");
    }

    /// <summary>
    /// Judges a field's value against its <c>Min</c> and <c>Max</c> as the page does — a number field's, a temporal control's, both
    /// ends of a period — and keeps the words on the field; answers whether it is refused. A refusal of the server's spoke of a value
    /// since replaced.
    /// </summary>
    private bool JudgeBoundsNoLock(UIComponentAddress component)
    {
        UIClientField field = FieldNoLock(component);

        field.BoundRefusal = BoundRefusalNoLock(component);
        _ = _changedValidations.Add(component);

        if (field.BoundRefusal is null)
            return false;

        field.Refusal = null;
        return true;
    }

    /// <summary>The words a value past the bounds is refused in, the bound named; null inside them, or for a field the page does not judge so.</summary>
    private UIPhrase? BoundRefusalNoLock(UIComponentAddress component)
    {
        var keys = component.DynamicParameters;

        // A slider never stands past them, and a field the reader cannot change shows its value as it is.
        if (ReadNoLock(component.Id, keys, IInputComponent.IsReadOnlyProperty) is true)
            return null;

        var min = ReadNoLock(component.Id, keys, IBoundedInputComponent.MinProperty);
        var max = ReadNoLock(component.Id, keys, IBoundedInputComponent.MaxProperty);
        var moment = IsMoment(min ?? max);
        var isRange = ReadNoLock(component.Id, keys, IPeriodInputComponent.IsRangeProperty) is true;

        if ((min is not null || max is not null) && (moment || View.Graph.GetRequired(component.Id).TypeKey == NumberInputComponent.ComponentTypeKey))
        {
            UIProperty[] ends = isRange ? [IInputComponent.ValueProperty, IPeriodInputComponent.EndValueProperty] : [IInputComponent.ValueProperty];

            foreach (UIProperty end in ends)
            {
                var value = ReadNoLock(component.Id, keys, end);

                if (Order(value, min) < 0)
                    return UIPhrase.Of(moment ? UIStrings.ValueNotBefore : UIStrings.ValueAtLeast, ("min", min));

                if (Order(value, max) > 0)
                    return UIPhrase.Of(moment ? UIStrings.ValueNotAfter : UIStrings.ValueAtMost, ("max", max));
            }
        }

        return isRange ? PeriodDistanceRefusalNoLock(component, keys) : null;
    }

    private UIPhrase? PeriodDistanceRefusalNoLock(UIComponentAddress component, object?[] keys)
    {
        var typeKey = View.Graph.GetRequired(component.Id).TypeKey;

        if (typeKey == SliderComponent.ComponentTypeKey || typeKey == CalendarComponent.ComponentTypeKey)
            return null;

        if (ReadNoLock(component.Id, keys, IPeriodInputComponent.MinDistanceProperty) is not { } rawDistance
            || !RecursiveValueCoercion.TryCoerce(rawDistance, out TimeSpan span)
            || span <= TimeSpan.Zero)
        {
            return null;
        }

        var start = ReadNoLock(component.Id, keys, IInputComponent.ValueProperty);
        var end = ReadNoLock(component.Id, keys, IPeriodInputComponent.EndValueProperty);

        if (start is null || end is null || Order(start, end) is not int order)
            return null;

        var editedEnd = _fields.TryGetValue(component, out UIClientField? tracked) && tracked.LastEditedEnd;
        (var first, var second, var checkAsEnd) = order <= 0 ? (start, end, editedEnd) : (end, start, !editedEnd);

        return (first, second) switch
        {
            (DateOnly from, DateOnly to) when TimeSpan.FromDays(to.DayNumber - from.DayNumber) < span
                => checkAsEnd
                    ? UIPhrase.Of(UIStrings.ValueEndTooNear, ("min", from.AddDays((int)Math.Ceiling(span.TotalDays))))
                    : UIPhrase.Of(UIStrings.ValueStartTooNear, ("max", to.AddDays(-(int)Math.Ceiling(span.TotalDays)))),
            (TimeOnly from, TimeOnly to) when to.ToTimeSpan() - from.ToTimeSpan() < span
                => checkAsEnd
                    ? UIPhrase.Of(UIStrings.ValueEndTooNear, ("min", TimeOnly.FromTimeSpan(TimeSpan.FromTicks(Math.Clamp(from.Ticks + span.Ticks, 0L, TimeOnly.MaxValue.Ticks)))))
                    : UIPhrase.Of(UIStrings.ValueStartTooNear, ("max", TimeOnly.FromTimeSpan(TimeSpan.FromTicks(Math.Clamp(to.Ticks - span.Ticks, 0L, TimeOnly.MaxValue.Ticks))))),
            (DateTime from, DateTime to) when to - from < span
                => checkAsEnd
                    ? UIPhrase.Of(UIStrings.ValueEndTooNear, ("min", AddSafe(from, span)))
                    : UIPhrase.Of(UIStrings.ValueStartTooNear, ("max", SubtractSafe(to, span))),
            (DateTimeOffset from, DateTimeOffset to) when to - from < span
                => checkAsEnd
                    ? UIPhrase.Of(UIStrings.ValueEndTooNear, ("min", AddSafe(from, span)))
                    : UIPhrase.Of(UIStrings.ValueStartTooNear, ("max", SubtractSafe(to, span))),
            _ => null
        };
    }

    private static DateTime AddSafe(DateTime value, TimeSpan span)
        => DateTime.MaxValue - value < span ? DateTime.MaxValue : value + span;

    private static DateTime SubtractSafe(DateTime value, TimeSpan span)
        => value - DateTime.MinValue < span ? DateTime.MinValue : value - span;

    private static DateTimeOffset AddSafe(DateTimeOffset value, TimeSpan span)
        => DateTimeOffset.MaxValue - value < span ? DateTimeOffset.MaxValue : value + span;

    private static DateTimeOffset SubtractSafe(DateTimeOffset value, TimeSpan span)
        => value - DateTimeOffset.MinValue < span ? DateTimeOffset.MinValue : value - span;

    private static bool IsMoment(object? value)
        => value is DateOnly or TimeOnly or DateTime or DateTimeOffset;

    private static bool IsValueProperty(UIProperty property)
        => property == IInputComponent.ValueProperty || property == IPeriodInputComponent.EndValueProperty;

    /// <summary>A value's order against a bound: as numbers, or as moments of one type; null where the two do not compare, or either is none.</summary>
    private static int? Order(object? value, object? bound)
    {
        if (value is null || bound is null)
            return null;

        if (AsNumber(value) is double number && AsNumber(bound) is double limit)
            return number.CompareTo(limit);

        return value.GetType() == bound.GetType() && value is IComparable comparable ? comparable.CompareTo(bound) : null;
    }

    // As the page reads a number, a double whatever type the controller holds; null for no number, NaN or an infinity.
    private static double? AsNumber(object? value)
        => UIScriptNumber.TryRead(value, out var number) ? number : null;

    /// <summary>Raises an event as a reader's gesture does: refused on a component a reader could not reach.</summary>
    internal async Task<UIClientCommandResult> DispatchAsync(UIComponentId componentId, object?[] rowKeys, string eventName, object?[] eventKeys, CancellationToken cancellationToken)
    {
        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        UIComponentNode node = EnsureActionable(componentId, rowKeys, $"raise '{eventName}' on");

        if (View.Events.TryGet(new CompiledUIEventAddress(componentId, eventName), out CompiledUIEvent? gatedEvent)
            && gatedEvent.GateProperty is { } gateProperty
            && Read(componentId, rowKeys, gateProperty) is not true)
        {
            throw new InvalidOperationException($"'{node.AuthoringId}' does not offer '{eventName}' while '{gateProperty.Name}' is off.");
        }

        if (ClosesOnReadOnly(componentId, eventName, eventKeys) && Read(componentId, rowKeys, IInputComponent.IsReadOnlyProperty) is true)
            throw new InvalidOperationException($"'{node.AuthoringId}' is read-only: a reader cannot raise '{eventName}' on it.");

        // A surface or a tile that is not clickable lets its click go by, as the page's suppress mark does.
        if (eventName == EventNames.Click && Read(componentId, rowKeys, IClickableComponent.ClickableProperty) is false)
            throw new InvalidOperationException($"'{node.AuthoringId}' is not clickable: a reader cannot press it.");

        return await DispatchCoreAsync(componentId, rowKeys, eventName, eventKeys, cancellationToken).ConfigureAwait(false);
    }

    private bool ClosesOnReadOnly(UIComponentId componentId, string eventName, object?[] eventKeys)
    {
        if (eventName is EventNames.Focus or EventNames.Blur or EventNames.HoverStart or EventNames.HoverEnd or EventNames.Rename)
            return false;

        if (!View.Events.TryGet(new CompiledUIEventAddress(componentId, eventName), out CompiledUIEvent? compiled) || !compiled.AllowsWhenReadOnly)
            return true;

        if (compiled.ReadOnlyAllowedValues.Length == 0)
            return false;

        if (eventKeys.Length == 0 || eventKeys[0] is not string firstValue)
            return true;

        for (var i = 0; i < compiled.ReadOnlyAllowedValues.Length; i++)
        {
            if (string.Equals(compiled.ReadOnlyAllowedValues[i], firstValue, StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    /// <summary>Raises the component's form-submitting save event (<c>code-save</c>, <c>graph-save</c>), passing <paramref name="reason"/> as the event's reason key.</summary>
    internal Task<UIClientCommandResult> SaveComponentAsync(UIComponentId componentId, object?[] rowKeys, string? reason, CancellationToken cancellationToken)
    {
        IReadOnlyList<CompiledUIEvent> events = View.Events.GetByComponent(componentId);

        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].SubmitsForm)
                return DispatchAsync(componentId, rowKeys, events[i].Address.EventName, [reason ?? string.Empty], cancellationToken);
        }

        throw new InvalidOperationException($"'{View.Graph.GetRequired(componentId).AuthoringId}' declares no form-submitting save command.");
    }

    internal async Task EnsureRowChoosableAsync(UIComponentNode host, object?[] hostKeys, object?[] rowKeys, UIClientRowEntry entry, CancellationToken cancellationToken)
    {
        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        _ = EnsureActionable(host.ComponentId, hostKeys, "choose a row of");

        UIComponentId rootId = RowTemplate(host.ComponentId, hostKeys, entry.Item);
        _ = EnsureActionable(rootId, rowKeys, "choose");

        if (SelectsRows(host.ComponentId, hostKeys) && !IsRowSelectable(rootId, rowKeys, entry.Item))
            throw new InvalidOperationException($"Row '{entry.Key}' of '{host.AuthoringId}' refuses selection.");
    }

    private bool SelectsRows(UIComponentId hostId, object?[] hostKeys)
        => !View.State.TryGetValue(hostId, ISelectableItemsComponent.SelectionModeProperty, out _)
            || Read(hostId, hostKeys, ISelectableItemsComponent.SelectionModeProperty) is UISelectionMode.One or UISelectionMode.Many;

    private bool IsRowSelectable(UIComponentId rootId, object?[] rowKeys, object? item)
        => Read(rootId, rowKeys, IItemAbilitiesComponent.CanSelectProperty) is not false
            && item is not IItemAbilitiesModel { CanSelect: false }
            && !(item is IReadOnlyDictionary<string, object?> && ItemContext.TryReadProperty(item, nameof(IItemAbilitiesModel.CanSelect), out var canSelect) && canSelect is false);

    /// <summary>Commits an inline rename on a standalone renamable component or row template root, writing <c>RenamedTitle</c> and raising <c>rename</c>.</summary>
    internal async Task<UIClientCommandResult> RenameComponentAsync(UIComponentId componentId, object?[] rowKeys, string title, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(title);

        var trimmed = title.Trim();

        if (trimmed.Length == 0)
            throw new ArgumentException("A rename cannot commit a blank title.", nameof(title));

        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        UIComponentNode node = EnsureActionable(componentId, rowKeys, "rename");

        if (node.ParentId is UIComponentId hostId && View.State.TryGetValue(hostId, IItemsHostAbilitiesComponent.RenamableProperty, out _) && rowKeys.Length > 0)
            return await RenameRowCoreAsync(View.Graph.GetRequired(hostId), rowKeys[..^1], rowKeys, componentId, componentId, trimmed, $"'{node.AuthoringId}'", cancellationToken).ConfigureAwait(false);

        if (BindingOf(componentId, IRenamableComponent.RenamedTitleProperty) is null)
            throw new InvalidOperationException($"'{node.AuthoringId}' is not renamable: it binds no renamed title.");

        if (Read(componentId, rowKeys, IItemAbilitiesComponent.CanRenameProperty) is false)
            throw new InvalidOperationException($"'{node.AuthoringId}' refuses inline rename.");

        UIComponentAddress openedAddress = new(componentId, rowKeys);
        bool open;

        lock (_sync)
            open = _openedRenames.Contains(openedAddress) || ReadNoLock(componentId, rowKeys, IRenamableItemsComponent.RenamableProperty) is true;

        if (!open)
            throw new InvalidOperationException($"'{node.AuthoringId}' is not renamable: a reader cannot rename it.");

        return await CommitRenameAsync(componentId, componentId, rowKeys, trimmed, $"'{node.AuthoringId}'", openedAddress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Commits an inline rename on a list, tree or tab row, writing <c>RenamedTitle</c> on its rename slot and raising <c>rename</c>.</summary>
    internal async Task<UIClientCommandResult> RenameRowAsync(UIComponentNode host, object?[] hostKeys, UIClientRowEntry entry, string title, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(title);

        var trimmed = title.Trim();

        if (trimmed.Length == 0)
            throw new ArgumentException("A rename cannot commit a blank title.", nameof(title));

        await DrainPendingReactionsAsync(cancellationToken).ConfigureAwait(false);

        _ = EnsureActionable(host.ComponentId, hostKeys, "rename a row of");

        object?[] rowKeys = [.. hostKeys, entry.Key];
        UIComponentId rootId = RowTemplate(host.ComponentId, hostKeys, entry.Item);
        UIComponentId valueTargetId = ResolveRowRenameValueTarget(host, rowKeys, entry.Item, rootId);

        return await RenameRowCoreAsync(host, hostKeys, rowKeys, rootId, valueTargetId, trimmed, $"Row '{entry.Key}' of '{host.AuthoringId}'", cancellationToken).ConfigureAwait(false);
    }

    private UIComponentId ResolveRowRenameValueTarget(UIComponentNode host, object?[] rowKeys, object? rowItem, UIComponentId rootId)
    {
        if (BindingOf(rootId, IRenamableComponent.RenamedTitleProperty) is not null)
            return rootId;

        foreach (UIComponentSlot slot in host.Slots)
        {
            if (slot.Kind == UIComponentSlotKind.TemplateVariant
                && slot.RootComponentId != rootId
                && IsWornByCompositeRow(host.ComponentId, slot.RootComponentId, rowKeys, rowItem)
                && BindingOf(slot.RootComponentId, IRenamableComponent.RenamedTitleProperty) is not null)
            {
                return slot.RootComponentId;
            }
        }

        return rootId;
    }

    private async Task<UIClientCommandResult> RenameRowCoreAsync(UIComponentNode host, object?[] hostKeys, object?[] rowKeys, UIComponentId rootId, UIComponentId valueTargetId, string trimmed, string owner, CancellationToken cancellationToken)
    {
        _ = EnsureActionable(valueTargetId, rowKeys, "rename");

        if (valueTargetId != rootId)
            _ = EnsureActionable(rootId, rowKeys, "rename");

        if (BindingOf(valueTargetId, IRenamableComponent.RenamedTitleProperty) is null)
            throw new InvalidOperationException($"{owner} is not renamable: it binds no renamed title.");

        if (Read(rootId, rowKeys, IItemAbilitiesComponent.CanRenameProperty) is false || (valueTargetId != rootId && Read(valueTargetId, rowKeys, IItemAbilitiesComponent.CanRenameProperty) is false))
            throw new InvalidOperationException($"{owner} refuses inline rename.");

        UIComponentAddress openedHostRow = new(host.ComponentId, rowKeys);
        UIComponentAddress openedValueTarget = new(valueTargetId, rowKeys);
        bool open;

        lock (_sync)
            open = _openedRenames.Contains(openedHostRow) || _openedRenames.Contains(openedValueTarget) || IsHostRowRenamableNoLock(host.ComponentId, hostKeys, valueTargetId, rowKeys);

        if (!open)
            throw new InvalidOperationException($"{owner} is not renamable: a reader cannot rename it.");

        UIComponentId eventTargetId = HasEventOrInteraction(rootId, rowKeys, EventNames.Rename) ? rootId : valueTargetId;

        return await CommitRenameAsync(valueTargetId, eventTargetId, rowKeys, trimmed, owner, openedHostRow, cancellationToken).ConfigureAwait(false);
    }

    private bool IsHostRowRenamableNoLock(UIComponentId hostId, object?[] hostKeys, UIComponentId valueTargetId, object?[] rowKeys)
    {
        if (ReadNoLock(hostId, hostKeys, IItemsHostAbilitiesComponent.RenamableProperty) is true)
            return true;

        if (ReadNoLock(hostId, hostKeys, TabsViewComponent.TabMenuEntriesProperty) is UITabMenuEntries entries && entries.HasFlag(UITabMenuEntries.Rename))
            return true;

        return !View.State.TryGetValue(hostId, IItemsHostAbilitiesComponent.RenamableProperty, out _)
            && ReadNoLock(valueTargetId, rowKeys, TextComponent.RenamableProperty) is true;
    }

    internal bool HasEventOrInteraction(UIComponentId componentId, object?[] rowKeys, string eventName)
    {
        if (HasEvent(componentId, eventName))
            return true;

        IReadOnlyList<CompiledUIInteraction> interactions = View.Interactions.GetBySource(new CompiledUIEventAddress(componentId, eventName));

        for (var i = 0; i < interactions.Count; i++)
        {
            if (IsRowsOwn(interactions[i], rowKeys))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an event raised with these keys fires the interaction: any row's for one that names none, else the row it names — any
    /// key in the row's scope chain, so a submenu's key matches its entries too (<c>interaction-engine.ts</c>).
    /// </summary>
    private static bool IsRowsOwn(CompiledUIInteraction interaction, object?[] rowKeys)
        => interaction.RowKey is null
            || Array.Exists(rowKeys, key => key is not null && string.Equals(Convert.ToString(key, CultureInfo.InvariantCulture), interaction.RowKey, StringComparison.Ordinal));

    private async Task<UIClientCommandResult> CommitRenameAsync(UIComponentId valueTargetId, UIComponentId eventTargetId, object?[] rowKeys, string trimmed, string owner, UIComponentAddress openedAddress, CancellationToken cancellationToken)
    {
        UIComponentAddress valueComponent = new(valueTargetId, rowKeys);
        UIPropertyAddress renamedAddress = new(valueComponent, IRenamableComponent.RenamedTitleProperty);
        UIPropertyAddress? titleAddress = ResolveRenameTitleTarget(valueTargetId) is UIComponentId titleId
            ? new UIPropertyAddress(new UIComponentAddress(titleId, rowKeys), ITextBaseComponent.TitleProperty)
            : null;
        CompiledUIBinding? binding = BindingOf(valueTargetId, IRenamableComponent.RenamedTitleProperty);
        List<UIClientWrite> writes = [];
        var hadExplicitTitle = false;
        var hadContentTitle = false;
        object? explicitTitle = null;
        var unchanged = false;
        int mark;

        lock (_sync)
        {
            mark = _effects.Count;
            _ = _openedRenames.Remove(openedAddress);
            _ = _openedRenames.Remove(valueComponent);

            var currentShown = titleAddress is UIPropertyAddress currentTitleAddress
                ? ReadWithTranslatableNoLock(currentTitleAddress.Component.Id, rowKeys, ITextBaseComponent.TitleProperty) is var (titleRaw, titleTr)
                    ? Words(titleRaw, titleTr)?.Trim()
                    : null
                : ReadWithTranslatableNoLock(valueTargetId, rowKeys, IRenamableComponent.RenamedTitleProperty) is var (renamedRaw, renamedTr)
                    ? Words(renamedRaw, renamedTr)?.Trim()
                    : null;

            if (string.Equals(trimmed, currentShown, StringComparison.Ordinal))
            {
                unchanged = true;
            }
            else
            {
                if (titleAddress is UIPropertyAddress knownTitle)
                {
                    hadExplicitTitle = _values.TryGetValue(knownTitle, out explicitTitle);
                    hadContentTitle = _contentValues.Contains(knownTitle);
                }

                WriteValueNoLock(renamedAddress, trimmed, local: true, depth: 0, writes);

                if (titleAddress is UIPropertyAddress targetTitle)
                {
                    SetValueEntryNoLock(targetTitle, trimmed);
                    _ = _contentValues.Add(targetTitle);
                    _ = _changedProperties.Add(targetTitle);
                }

                if (binding is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                    writes.Insert(0, new UIClientWrite(renamedAddress, trimmed));
            }
        }

        if (unchanged)
        {
            NotifyIfChanged();
            return UIClientCommandResult.RanOnPage(EffectsSince(mark));
        }

        await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
        await RunReactionsAsync(cancellationToken).ConfigureAwait(false);

        bool refused;

        lock (_sync)
        {
            UIClientField field = FieldNoLock(valueComponent);
            refused = field.Refusal is not null || field.GateRefused;

            if (refused && titleAddress is UIPropertyAddress revertTitle && _values.TryGetValue(revertTitle, out var currentTitle) && Equals(currentTitle, trimmed))
            {
                if (hadExplicitTitle)
                {
                    SetValueEntryNoLock(revertTitle, explicitTitle);
                    if (hadContentTitle)
                        _ = _contentValues.Add(revertTitle);
                    else
                        _ = _contentValues.Remove(revertTitle);
                }
                else
                {
                    _ = RemoveValueEntryNoLock(revertTitle);
                }

                _ = _changedProperties.Add(revertTitle);
            }
        }

        if (refused)
        {
            NotifyIfChanged();
            return UIClientCommandResult.Refused($"The server refused the rename of {owner}.");
        }

        if (HasEventOrInteraction(eventTargetId, rowKeys, EventNames.Rename))
            return await DispatchCoreAsync(eventTargetId, rowKeys, EventNames.Rename, [], cancellationToken).ConfigureAwait(false);

        NotifyIfChanged();
        return UIClientCommandResult.RanOnPage(EffectsSince(mark));
    }

    private UIComponentId? ResolveRenameTitleTarget(UIComponentId valueTargetId)
    {
        if (View.State.TryGetValue(valueTargetId, ITextBaseComponent.TitleProperty, out _))
            return valueTargetId;

        return View.Graph.TryGetSlot(valueTargetId, UIComponentSlotKind.Region, out UIComponentSlot? header, RegionNames.Header)
            && View.State.TryGetValue(header.RootComponentId, ITextBaseComponent.TitleProperty, out _)
                ? header.RootComponentId
                : null;
    }
}
