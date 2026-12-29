using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;

namespace NE.Standard.UI.Client;

public partial class UIClientPage
{
    /// <summary>
    /// The event's command — behind its form's submit rules, which refuse it while a field is in error, and its held values — or, with
    /// no command, only the interactions it drives.
    /// </summary>
    private async Task<UIClientCommandResult> DispatchCoreAsync(UIComponentId componentId, object?[] rowKeys, string eventName, object?[] eventKeys, CancellationToken cancellationToken)
    {
        UIComponentAddress source = new(componentId, rowKeys);
        List<UIClientWrite> builtInWrites = [];
        (UIComponentId TargetId, object?[] Keys, string EventName)? builtInFollowUp = null;
        var closeContextMenuAfter = false;
        var closeDrawerAfter = false;
        int initialMark;

        lock (_sync)
        {
            initialMark = _effects.Count;
            if (eventName == EventNames.Click)
                ApplyBuiltInClickNoLock(componentId, rowKeys, builtInWrites, out builtInFollowUp, out closeContextMenuAfter, out closeDrawerAfter);
        }

        if (builtInWrites.Count > 0)
            await SendValuesAsync(builtInWrites, cancellationToken).ConfigureAwait(false);

        UIClientCommandResult primaryResult;

        // A row's own effect — one menu entry's — runs in place of the command the event carries for every other row.
        if (!View.Events.TryGet(new CompiledUIEventAddress(componentId, eventName), out CompiledUIEvent? compiled) || TakesRowEvent(source, eventName))
        {
            List<UIClientWrite> writes = [];

            lock (_sync)
                RunEventInteractionsNoLock(source, eventName, writes);

            await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
            await RunReactionsAsync(cancellationToken).ConfigureAwait(false);
            FinishClickDismissals(closeContextMenuAfter, closeDrawerAfter);
            NotifyIfChanged();

            primaryResult = UIClientCommandResult.RanOnPage(EffectsSince(initialMark));
        }
        else
        {
            if (SubmittedForm(compiled, componentId, rowKeys, eventName) is string formId)
            {
                bool valid;

                lock (_sync)
                    valid = RunSubmitValidationNoLock(formId);

                if (!valid)
                {
                    NotifyIfChanged();
                    return UIClientCommandResult.Refused($"The form '{formId}' has a field in error.");
                }

                if (!await SubmitHeldValuesAsync(formId, source: null, cancellationToken).ConfigureAwait(false))
                {
                    NotifyIfChanged();
                    return UIClientCommandResult.Refused($"The server refused a value submitted in form '{formId}'.");
                }
            }
            else if ((compiled.SubmitsForm || compiled.SubmitsComponent) && Read(componentId, rowKeys, IInputComponent.IsReadOnlyProperty) is not true)
            {
                bool valid;

                lock (_sync)
                    valid = RunComponentSubmitValidationNoLock(source);

                if (!valid)
                {
                    NotifyIfChanged();
                    return UIClientCommandResult.Refused($"The component '{View.Graph.GetRequired(componentId).AuthoringId}' has a validation error.");
                }

                if (!await SubmitHeldValuesAsync(formId: null, source, cancellationToken).ConfigureAwait(false))
                {
                    NotifyIfChanged();
                    return UIClientCommandResult.Refused($"The server refused a value submitted by '{View.Graph.GetRequired(componentId).AuthoringId}'.");
                }
            }

            UICommandRequest request = new() { EventId = compiled.Id, DynamicParameters = [.. rowKeys, .. eventKeys] };
            primaryResult = await SendCommandAsync(request, source, eventName, cancellationToken).ConfigureAwait(false);
            FinishClickDismissals(closeContextMenuAfter, closeDrawerAfter);
        }

        if (builtInFollowUp is (UIComponentId followTarget, object?[] followKeys, string followEvent))
        {
            UIClientCommandResult followResult = await DispatchCoreAsync(followTarget, followKeys, followEvent, [], cancellationToken).ConfigureAwait(false);
            return primaryResult.Sent || followResult.Sent
                ? UIClientCommandResult.Answered(primaryResult.Succeeded && followResult.Succeeded, primaryResult.Error ?? followResult.Error, EffectsSince(initialMark))
                : UIClientCommandResult.RanOnPage(EffectsSince(initialMark));
        }

        return primaryResult;
    }

    private void ApplyBuiltInClickNoLock(UIComponentId componentId, object?[] rowKeys, List<UIClientWrite> writes, out (UIComponentId TargetId, object?[] Keys, string EventName)? followUp, out bool closeContextMenuAfter, out bool closeDrawerAfter)
    {
        followUp = null;
        closeContextMenuAfter = _openContextMenu is UIComponentAddress openMenu && IsInsideContextMenuSubtreeNoLock(componentId, openMenu.Id);
        closeDrawerAfter = false;

        if (ResolveAtTierNoLock<UISide>(ReadNoLock(componentId, rowKeys, ButtonComponent.OpensDrawerProperty)) is UISide openerSide and (UISide.Left or UISide.Right))
        {
            if (_openDrawer == openerSide)
            {
                _openDrawer = null;
                _dialogsChanged = true;
            }
            else if (IsSideDrawerNoLock(openerSide) && View.FindRegion(openerSide == UISide.Right ? RegionNames.RightSide : RegionNames.LeftSide) is CompiledRegion drawerRegion)
            {
                _openDrawer = openerSide;
                _dialogsChanged = true;
                if (HasEventOrInteraction(drawerRegion.RootComponentId, [], EventNames.Open))
                    followUp = (drawerRegion.RootComponentId, [], EventNames.Open);
            }

            return;
        }

        if (ResolveAtTierNoLock<UISide>(ReadNoLock(componentId, rowKeys, ButtonComponent.PinsDrawerProperty)) is UISide pinSide and (UISide.Left or UISide.Right))
        {
            ToggleDrawerPinNoLock(pinSide, writes);
            return;
        }

        if (TryFindFlyoutToggleTarget(componentId, out UIComponentId flyoutId))
        {
            var flyoutKeys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(flyoutId).Count)];
            var nextOpen = ResolveAtTierNoLock<bool>(ReadNoLock(flyoutId, flyoutKeys, FlyoutComponent.IsOpenProperty)) is not true;
            UIPropertyAddress openAddress = new(new UIComponentAddress(flyoutId, flyoutKeys), FlyoutComponent.IsOpenProperty);

            WriteValueNoLock(openAddress, nextOpen, local: true, depth: 0, writes);
            if (BindingOf(flyoutId, FlyoutComponent.IsOpenProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                writes.Add(new UIClientWrite(openAddress, nextOpen));

            var flyoutEvent = nextOpen ? EventNames.Open : EventNames.Close;
            if (HasEventOrInteraction(flyoutId, flyoutKeys, flyoutEvent))
                followUp = (flyoutId, flyoutKeys, flyoutEvent);
        }
        else if (TryFindExpanderToggleTarget(componentId, out UIComponentId expanderId))
        {
            var expanderKeys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(expanderId).Count)];
            var nextExpanded = ResolveAtTierNoLock<bool>(ReadNoLock(expanderId, expanderKeys, ExpanderComponent.ExpandedProperty)) is false;
            UIPropertyAddress expandedAddress = new(new UIComponentAddress(expanderId, expanderKeys), ExpanderComponent.ExpandedProperty);

            WriteValueNoLock(expandedAddress, nextExpanded, local: true, depth: 0, writes);
            if (BindingOf(expanderId, ExpanderComponent.ExpandedProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                writes.Add(new UIClientWrite(expandedAddress, nextExpanded));

            var expanderEvent = nextExpanded ? EventNames.Expand : EventNames.Collapse;
            if (HasEventOrInteraction(expanderId, expanderKeys, expanderEvent))
                followUp = (expanderId, expanderKeys, expanderEvent);
        }
        else if (View.Graph.GetRequired(componentId) is UIComponentNode panelNode
            && panelNode.TypeKey == CollapsiblePanelComponent.ComponentTypeKey
            && ResolveAtTierNoLock<bool>(ReadNoLock(componentId, rowKeys, ICollapsibleComponent.ShowCollapseToggleProperty)) is not false)
        {
            var nextExpanded = !IsCollapsiblePanelOpenNoLock(panelNode, rowKeys);
            UIPropertyAddress expandedAddress = new(new UIComponentAddress(componentId, rowKeys), ICollapsibleComponent.ExpandedProperty);

            WriteValueNoLock(expandedAddress, nextExpanded, local: true, depth: 0, writes);
            if (panelNode.HasAuthoredId)
                Store.Set(panelNode.AuthoringId, "collapsed", nextExpanded ? "false" : "true");

            if (BindingOf(componentId, ICollapsibleComponent.ExpandedProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                writes.Add(new UIClientWrite(expandedAddress, nextExpanded));

            var collapseEvent = nextExpanded ? EventNames.Expand : EventNames.Collapse;
            if (HasEventOrInteraction(componentId, rowKeys, collapseEvent))
                followUp = (componentId, rowKeys, collapseEvent);
        }

        else if (View.Graph.GetRequired(componentId) is UIComponentNode captionNode
            && captionNode.TypeKey == TabCaptionComponent.ComponentTypeKey
            && captionNode.ParentId is UIComponentId tabsParentId
            && View.Graph.GetRequired(tabsParentId).TypeKey == TabsComponent.ComponentTypeKey
            && ReadNoLock(componentId, rowKeys, TabCaptionComponent.TabKeyProperty) is string { Length: > 0 } clickedTabKey)
        {
            var tabsKeys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(tabsParentId).Count)];
            UIPropertyAddress selectedAddress = new(new UIComponentAddress(tabsParentId, tabsKeys), ISelectedKeyComponent.SelectedKeyProperty);

            WriteValueNoLock(selectedAddress, clickedTabKey, local: true, depth: 0, writes);
            if (BindingOf(tabsParentId, ISelectedKeyComponent.SelectedKeyProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                writes.Add(new UIClientWrite(selectedAddress, clickedTabKey));
        }

        if (_openDrawer is UISide activeDrawer && ShouldCloseOpenDrawerAfterClickNoLock(componentId, rowKeys, activeDrawer))
            closeDrawerAfter = true;
    }

    private void ToggleDrawerPinNoLock(UISide side, List<UIClientWrite> writes)
    {
        var regionKey = side == UISide.Right ? RegionNames.RightSide : RegionNames.LeftSide;
        if (View.FindRegion(regionKey) is null)
            return;

        var nextPinned = !IsSidePinnedNoLock(side);
        if (nextPinned)
        {
            _ = _pinnedDrawers.Add(side);
            if (_openDrawer == side)
            {
                _openDrawer = null;
                _dialogsChanged = true;
            }
        }
        else
        {
            _ = _pinnedDrawers.Remove(side);
        }

        if (FirstAuthoredIdInSide(side) is string ownerId)
        {
            if (nextPinned)
                Store.Set(ownerId, "pinned", "true");
            else
                Store.Remove(ownerId, "pinned");
        }

        foreach (UIComponentNode node in View.Graph.All)
        {
            if (View.Graph.GetItemScopes(node.ComponentId).Count > 0)
                continue;

            if (ResolveAtTierNoLock<UISide>(ReadNoLock(node.ComponentId, [], ButtonComponent.PinsDrawerProperty)) == side)
            {
                UIPropertyAddress pressedAddress = new(new UIComponentAddress(node.ComponentId, []), ButtonComponent.PressedProperty);
                WriteValueNoLock(pressedAddress, nextPinned, local: true, depth: 0, writes);
                if (BindingOf(node.ComponentId, ButtonComponent.PressedProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                    writes.Add(new UIClientWrite(pressedAddress, nextPinned));
            }
        }
    }

    private bool TryFindFlyoutToggleTarget(UIComponentId clickedId, out UIComponentId flyoutId)
    {
        UIComponentNode current = View.Graph.GetRequired(clickedId);
        if (current.TypeKey == FlyoutComponent.ComponentTypeKey)
        {
            flyoutId = clickedId;
            return true;
        }

        while (current.ParentId is UIComponentId parentId)
        {
            UIComponentNode parentNode = View.Graph.GetRequired(parentId);
            if (parentNode.TypeKey == FlyoutComponent.ComponentTypeKey && FindDirectSlot(parentNode, current.ComponentId) is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Anchor })
            {
                flyoutId = parentId;
                return true;
            }

            current = parentNode;
        }

        flyoutId = default;
        return false;
    }

    private bool TryFindExpanderToggleTarget(UIComponentId clickedId, out UIComponentId expanderId)
    {
        UIComponentNode current = View.Graph.GetRequired(clickedId);
        if (current.TypeKey == ExpanderComponent.ComponentTypeKey)
        {
            expanderId = clickedId;
            return true;
        }

        while (current.ParentId is UIComponentId parentId)
        {
            UIComponentNode parentNode = View.Graph.GetRequired(parentId);
            if (parentNode.TypeKey == ExpanderComponent.ComponentTypeKey && FindDirectSlot(parentNode, current.ComponentId) is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Header })
            {
                expanderId = parentId;
                return true;
            }

            current = parentNode;
        }

        expanderId = default;
        return false;
    }

    private bool IsInsideContextMenuSubtreeNoLock(UIComponentId componentId, UIComponentId ownerId)
    {
        UIComponentNode current = View.Graph.GetRequired(componentId);
        while (current.ParentId is UIComponentId parentId)
        {
            UIComponentNode parentNode = View.Graph.GetRequired(parentId);
            if (parentId == ownerId && FindDirectSlot(parentNode, current.ComponentId) is { Kind: UIComponentSlotKind.ContextMenu })
                return true;

            current = parentNode;
        }

        return false;
    }

    private bool ShouldCloseOpenDrawerAfterClickNoLock(UIComponentId componentId, object?[] rowKeys, UISide openSide)
    {
        var regionKey = openSide == UISide.Right ? RegionNames.RightSide : RegionNames.LeftSide;
        if (View.FindRegion(regionKey) is not CompiledRegion drawerRegion || !StandsUnder(componentId, drawerRegion.RootComponentId))
            return false;

        UIComponentNode clicked = View.Graph.GetRequired(componentId);
        if (clicked.TypeKey == LinkComponent.ComponentTypeKey)
            return true;

        if (clicked.ParentId is not UIComponentId hostId)
            return false;

        UIComponentNode host = View.Graph.GetRequired(hostId);
        if (host.TypeKey != MenuComponent.ComponentTypeKey)
            return false;

        // Popup menus (context menu, split-button menu, flyout content) act on the drawer's content without closing the drawer.
        for (UIComponentNode? cursor = host; cursor is not null && cursor.ComponentId != drawerRegion.RootComponentId; cursor = cursor.ParentId is UIComponentId pid ? View.Graph.GetRequired(pid) : null)
        {
            if (cursor.ParentId is not UIComponentId parentId)
                break;

            UIComponentNode parentNode = View.Graph.GetRequired(parentId);
            UIComponentSlot? slot = FindDirectSlot(parentNode, cursor.ComponentId);
            if (slot is { Kind: UIComponentSlotKind.ContextMenu }
                || slot is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Menu }
                || (parentNode.TypeKey == FlyoutComponent.ComponentTypeKey && slot is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Content }))
            {
                return false;
            }
        }

        UIMenuItemKind kind = ReadNoLock(componentId, rowKeys, MenuItemComponent.KindProperty) as UIMenuItemKind? ?? UIMenuItemKind.Item;
        if (kind != UIMenuItemKind.Item)
            return false;

        return SubmenuOf(hostId) is not UIComponentNode submenu
            || ReadVisibleRowsNoLock(new UIComponentAddress(submenu.ComponentId, rowKeys)).Count == 0;
    }

    private void FinishClickDismissals(bool closeContextMenu, bool closeDrawer)
    {
        if (!closeContextMenu && !closeDrawer)
            return;

        lock (_sync)
        {
            if (closeContextMenu)
                _openContextMenu = null;

            if (closeDrawer && _openDrawer is not null)
            {
                _openDrawer = null;
                _dialogsChanged = true;
            }
        }
    }

    /// <summary>The form an event submits: a submit button's on its click, or the field's own where its event submits it (a code field's save).</summary>
    private string? SubmittedForm(CompiledUIEvent compiled, UIComponentId componentId, object?[] rowKeys, string eventName)
    {
        if (eventName == EventNames.Click && Read(componentId, rowKeys, ButtonComponent.SubmitFormIdProperty) is string button && !string.IsNullOrWhiteSpace(button))
            return button;

        return compiled.SubmitsForm
            && Read(componentId, rowKeys, IInputComponent.IsReadOnlyProperty) is not true
            && Read(componentId, rowKeys, IInputComponent.FormIdProperty) is string field
            && !string.IsNullOrWhiteSpace(field)
                ? field
                : null;
    }

    /// <summary>Evaluates every field of the form up front — top-level fields and materialized row fields alike — so all its failures show; only an error refuses the submit.</summary>
    private bool RunSubmitValidationNoLock(string formId)
    {
        var valid = true;

        foreach (UIComponentNode node in View.Graph.All)
        {
            foreach (UIComponentAddress field in EnumerateFieldAddressesNoLock(node.ComponentId))
            {
                if (!IsInFormNoLock(field, formId))
                    continue;

                if (!RunComponentSubmitValidationNoLock(field))
                    valid = false;
            }
        }

        return valid;
    }

    private IEnumerable<UIComponentAddress> EnumerateFieldAddressesNoLock(UIComponentId componentId)
    {
        IReadOnlyList<UIComponentId> roots = View.Graph.GetItemScopes(componentId);

        if (roots.Count == 0)
        {
            yield return new UIComponentAddress(componentId, []);
            yield break;
        }

        List<object?[]> keySets = [[]];

        for (var depth = 0; depth < roots.Count; depth++)
        {
            UIComponentId hostId = HostOf(roots[depth]);
            List<object?[]> nextSets = [];

            foreach (var parentKeys in keySets)
            {
                foreach (UIClientRowEntry row in ReadVisibleRowsNoLock(new UIComponentAddress(hostId, parentKeys)))
                {
                    object?[] rowKeys = [.. parentKeys, row.Key];
                    UIComponentId scope = RowScopeNoLock(hostId, parentKeys, row.Item);

                    if (IsWithin(componentId, scope, rowKeys, row.Item))
                        nextSets.Add(rowKeys);
                }
            }

            if (nextSets.Count == 0)
                yield break;

            keySets = nextSets;
        }

        foreach (var rowKeys in keySets)
            yield return new UIComponentAddress(componentId, rowKeys);
    }

    private bool IsInFormNoLock(UIComponentAddress component, string formId)
        => string.Equals(ReadNoLock(component.Id, component.DynamicParameters, IInputComponent.FormIdProperty) as string, formId, StringComparison.Ordinal);

    private bool RunComponentSubmitValidationNoLock(UIComponentAddress field)
    {
        if (!IsShownNoLock(field.Id, field.DynamicParameters) || !IsEnabledNoLock(field.Id, field.DynamicParameters))
            return true;

        FieldNoLock(field).Touched = true;
        _ = _changedValidations.Add(field);
        EvaluateRulesNoLock(field, UIValidationTrigger.Submit, property: null);

        return !HasErrorNoLock(field);
    }

    // A controller's bound message gates no submit: its author judged the value and will judge it again.
    private bool HasErrorNoLock(UIComponentAddress component)
    {
        UIClientField field = FieldNoLock(component);

        if (field.BoundRefusal is not null || field.Refusal?.Severity == UIValidationSeverity.Error)
            return true;

        foreach (CompiledUIValidationRule rule in field.Failing)
        {
            if (rule.Severity == UIValidationSeverity.Error)
                return true;
        }

        return false;
    }

    /// <summary>Sends what a form's fields (or a self-submitting component without <c>FormId</c>) held back for its submit; answers whether the server accepted every submitted value.</summary>
    private async Task<bool> SubmitHeldValuesAsync(string? formId, UIComponentAddress? source, CancellationToken cancellationToken)
    {
        List<UIClientWrite> writes = [];
        List<(bool HadServerValue, object? ServerValue)> savedOriginals = [];

        lock (_sync)
        {
            foreach (KeyValuePair<UIPropertyAddress, object?> held in _held)
            {
                var matches = formId is not null
                    ? IsInFormNoLock(held.Key.Component, formId)
                    : source is UIComponentAddress self && held.Key.Component.Equals(self);

                if (matches)
                    writes.Add(new UIClientWrite(held.Key, held.Value));
            }

            foreach (UIClientWrite write in writes)
            {
                _ = _held.Remove(write.Address);
                var hadOriginal = _serverValues.Remove(write.Address, out var original);
                savedOriginals.Add((hadOriginal, original));
            }
        }

        try
        {
            await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_sync)
            {
                for (var i = 0; i < writes.Count; i++)
                {
                    UIPropertyAddress address = writes[i].Address;
                    _ = _held.TryAdd(address, writes[i].Value);

                    if (savedOriginals[i].HadServerValue)
                        _ = _serverValues.TryAdd(address, savedOriginals[i].ServerValue);
                }
            }

            throw;
        }

        var accepted = true;

        lock (_sync)
        {
            for (var i = 0; i < writes.Count; i++)
            {
                UIPropertyAddress address = writes[i].Address;
                UIClientField field = FieldNoLock(address.Component);

                if (field.Refusal is not null && !field.GateRefused)
                {
                    _ = _held.TryAdd(address, writes[i].Value);

                    if (savedOriginals[i].HadServerValue)
                        _ = _serverValues.TryAdd(address, savedOriginals[i].ServerValue);

                    accepted = false;
                }
                else if (field.GateRefused)
                {
                    accepted = false;
                }
            }
        }

        return accepted;
    }
}
