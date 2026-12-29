using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.BuiltIns;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Recursive;

namespace NE.Standard.UI.Compilation;

internal sealed partial class UIViewCompilationContext
{
    private CompiledUIEvent[] BuildEvents(Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        List<CompiledUIEvent> events = [];

        EnsureDropKindsAreOffered();

        for (var i = 0; i < _componentOrder.Count; i++)
        {
            IVisualComponent component = _componentOrder[i];

            for (var j = 0; j < component.Events.Count; j++)
            {
                UIEvent sourceEvent = component.Events[j];
                EnsureServerEventAllowed(sourceEvent.Name);
                EnsureEventFits(component, sourceEvent.Name);
                EnsureCommandFits(component, sourceEvent);

                IReadOnlyList<string> allowedValues = [];
                var allowsWhenReadOnly = component is IReadOnlyInteractiveComponent readOnlyInteractive
                    && readOnlyInteractive.AllowsWhenReadOnly(sourceEvent.Name, out allowedValues);
                string[] readOnlyAllowedValues = allowsWhenReadOnly && allowedValues.Count > 0
                    ? [.. allowedValues]
                    : [];

                events.Add(new CompiledUIEvent
                {
                    Id = CreateEventId(),
                    Address = new CompiledUIEventAddress(GetComponentId(component.Id), sourceEvent.Name),
                    Command = sourceEvent.Action.Command,
                    Arguments = BuildActionArguments(component, sourceEvent.Action, templatesByKey, componentContexts, rootPath),
                    SubmitsForm = component is IFormSubmittingComponent submitting && submitting.SubmitsForm(sourceEvent.Name),
                    SubmitsComponent = component is IFormSubmittingComponent componentSubmitting && componentSubmitting.SubmitsComponent(sourceEvent.Name),
                    GateProperty = component is IEventGateComponent eventGated ? eventGated.GetEventGateProperty(sourceEvent.Name) : null,
                    ShowsPending = CommandShowsPending(sourceEvent.Action.Command),
                    AllowsWhenReadOnly = allowsWhenReadOnly,
                    ReadOnlyAllowedValues = readOnlyAllowedValues
                });
            }
        }

        AddShortcutEvents(events, templatesByKey, componentContexts, rootPath);

        return [.. events];
    }

    /// <summary>
    /// Refuses a component taking a kind of item no component of the view offers (<c>OnDrop</c> without a <c>DragKind</c>), which no
    /// drag could ever reach — a drag never crosses views, and a source letting no effect through offers nothing — and a kind that is
    /// not lower-case letters, digits and hyphens.
    /// </summary>
    private void EnsureDropKindsAreOffered()
    {
        HashSet<string> offered = [with(StringComparer.Ordinal)];

        for (var i = 0; i < _componentOrder.Count; i++)
        {
            if (_componentOrder[i] is IDragSourceComponent { DragKind: string kind, DragEffects: not UIDragEffects.None })
                _ = offered.Add(EnsureDragKind(_componentOrder[i], kind));
        }

        for (var i = 0; i < _componentOrder.Count; i++)
        {
            IVisualComponent component = _componentOrder[i];

            for (var j = 0; j < component.Events.Count; j++)
            {
                var name = component.Events[j].Name;

                if (!name.StartsWith(EventNames.DropPrefix, StringComparison.Ordinal))
                    continue;

                var kind = EnsureDragKind(component, name[EventNames.DropPrefix.Length..]);

                if (!offered.Contains(kind))
                    throw new InvalidOperationException($"Component '{component.Id}' takes '{kind}' dropped on it (OnDrop), but no component of the view offers that kind; give the list the items come from SetDragKind(\"{kind}\").");
            }
        }
    }

    private static string EnsureDragKind(IVisualComponent component, string kind)
    {
        foreach (var letter in kind)
        {
            if (letter is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
                throw new InvalidOperationException($"Component '{component.Id}' names the drag kind '{kind}'; a kind is lower-case letters, digits and hyphens.");
        }

        return kind.Length > 0 ? kind : throw new InvalidOperationException($"Component '{component.Id}' names an empty drag kind.");
    }

    private static void EnsureServerEventAllowed(string eventName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);

        if (!IsLocalLifecycleEvent(eventName))
            return;

        throw new InvalidOperationException($"Event '{eventName}' is reserved for local interactions and cannot be registered as a server UI event.");
    }

    private static bool IsLocalLifecycleEvent(string eventName)
        => eventName.StartsWith(EventNames.BeforePrefix, StringComparison.Ordinal)
        || eventName.StartsWith(EventNames.AfterPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Refuses a standard event on a component whose contract never raises it — <c>change</c> on a non-input, <c>expand</c> on a
    /// non-expandable component, <c>search</c> on a non-search input, <c>enter</c>/<c>escape</c> on a non-text-entry input, or an item
    /// event outside its item template — so a misplaced event fails when the view compiles rather than going unheard on the page.
    /// </summary>
    private void EnsureEventFits(IVisualComponent component, string eventName)
    {
        var needs = eventName switch
        {
            EventNames.Click when component is not (IButtonComponent or IClickableComponent or ITabItemComponent or IItemAbilitiesComponent)
                && component.TypeKey != LinkComponent.ComponentTypeKey
                && !IsItemsTemplateRootOf<IItemClickComponent>(component) => "a button, a clickable component, a tab item, or an item template of a host that clicks its items (IItemClickComponent)",
            EventNames.Change when component is not IInputComponent => "an input (IInputComponent)",
            EventNames.Expand or EventNames.Collapse when component is not IExpandableComponent => "an expandable component (IExpandableComponent: an expander, a collapsible panel, a menu entry)",
            EventNames.Search when component.TypeKey != SearchComponent.ComponentTypeKey => "a search input (SearchComponent)",
            EventNames.Enter or EventNames.Escape or EventNames.TriggerSearch or EventNames.TriggerSelect or EventNames.TriggerClick when component is not ITextEntryInputComponent => "a text input or a text area (ITextEntryInputComponent)",
            EventNames.TabPin or EventNames.ItemMenuEntry when component is not ITabItemComponent => "a tab item template (ITabItemComponent)",
            EventNames.Unfold when !IsItemsTemplateRootOf<IItemUnfoldComponent>(component) => "an item template of a host that unfolds its items (IItemUnfoldComponent: a tree)",
            EventNames.Rename when !UIEffectTargets.TakesInlineRename(component.TypeKey) && component is not ITabItemComponent && !IsItemsTemplateRootOf<IItemRenameComponent>(component) => "a component that renames its own title in place (TextComponent, CodeInputComponent), a tab item, or an item template of a host that renames its items (IItemRenameComponent: a tree, a tabs view)",
            EventNames.Move when component is not ITabItemComponent && !IsItemsTemplateRootOf<IItemMoveComponent>(component) => "a tab item or an item template of a host that moves its items (IItemMoveComponent)",
            EventNames.Remove when component is not ITabItemComponent && !IsItemsTemplateRootOf<IItemRemoveComponent>(component) => "a tab item or an item template of a host that removes its items (IItemRemoveComponent)",
            EventNames.Open when component is not IOpenableComponent && !IsDialogContentRoot(component) && !IsItemsTemplateRootOf<IItemOpenComponent>(component) && !IsSideDrawerRoot(component) => "a flyout (IOpenableComponent), a dialog's content root (UIDialog.OnOpen), a side drawer's root (OnDrawerOpen), or an item template of a host that opens its items (IItemOpenComponent)",
            EventNames.Close when component is not IOpenableComponent && !IsDialogContentRoot(component) => "a flyout (IOpenableComponent) or a dialog's content root (UIDialog.OnClose)",
            _ => null
        };

        if (needs is not null)
            throw new InvalidOperationException($"Component '{component.Id}' ({component.TypeKey}) cannot raise '{eventName}'; '{eventName}' is raised on {needs}.");

        if (eventName is EventNames.TriggerSearch or EventNames.TriggerSelect or EventNames.TriggerClick
            && component is ITextEntryInputComponent { Triggers: not { Count: > 0 } }
            && FindBinding(component, ITextEntryInputComponent.TriggersProperty) is null)
        {
            throw new InvalidOperationException($"Component '{component.Id}' ({component.TypeKey}) registers '{eventName}' without any character triggers; add at least one trigger with AddTrigger or SetTriggers.");
        }
    }

    private bool IsItemsTemplateRootOf<THost>(IVisualComponent component)
        => _slotByRootComponentId.TryGetValue(component.Id, out UIComponentSlot? slot)
            && IsItemsTemplateSlot(slot.Kind)
            && _components[GetAuthoringId(slot.OwnerComponentId)] is THost;

    private bool IsSideDrawerRoot(IVisualComponent component)
    {
        if (_viewOptions.SideDrawers == Primitives.Styling.UISideDrawers.Never)
            return false;

        UIComponentId id = GetComponentId(component.Id);

        for (var i = 0; i < _regions.Count; i++)
        {
            CompiledRegion region = _regions[i];

            if (region.RootComponentId == id
                && (string.Equals(region.Key, RegionNames.LeftSide, StringComparison.Ordinal)
                    || string.Equals(region.Key, RegionNames.RightSide, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDialogContentRoot(IVisualComponent component)
    {
        UIComponentId id = GetComponentId(component.Id);

        for (var i = 0; i < _dialogs.Count; i++)
        {
            if (_dialogs[i].RootComponentId == id)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Refuses an event whose command the controller does not declare, or which leaves a parameter the command cannot run without
    /// unsupplied — otherwise it compiles, ships, and fails only when someone presses that button.
    /// </summary>
    private void EnsureCommandFits(IVisualComponent component, UIEvent sourceEvent)
    {
        if (_controllerType is null || !typeof(UIControllerBase).IsAssignableFrom(_controllerType))
            return;

        // The framework's own command runs in the runtime, not on the controller.
        if (UIBuiltInCommands.IsBuiltIn(sourceEvent.Action.Command))
            return;

        if (UIControllerBase.FindCommand(_controllerType, sourceEvent.Action.Command) is not UICommandDescriptor command)
        {
            throw new InvalidOperationException(
                $"Component '{component.Id}' runs command '{sourceEvent.Action.Command}' on '{sourceEvent.Name}', but controller " +
                $"'{_controllerType.Name}' has no [UICommand] method of that name."
            );
        }

        EnsureArgumentsFit(component, sourceEvent, command);
    }

    /// <summary>
    /// Refuses an event that supplies nothing for a value-type parameter of its command, which every press would fail on; warns of an
    /// argument the command has no parameter for, which it never sees (a command filter may still read it, so it is no refusal) —
    /// unless the framework offers it beside the author's own (<see cref="UIActionArgument.Offered"/>).
    /// </summary>
    private void EnsureArgumentsFit(IVisualComponent component, UIEvent sourceEvent, UICommandDescriptor command)
    {
        IReadOnlyDictionary<string, UIActionArgument> arguments = sourceEvent.Action.Arguments;

        foreach (var parameter in command.RequiredParameters)
        {
            if (!arguments.ContainsKey(parameter))
                throw new InvalidOperationException($"Component '{component.Id}' runs command '{command.Name}' on '{sourceEvent.Name}' with no argument '{parameter}', a value the command cannot run without; pass it, or give the parameter a default or a nullable type.");
        }

        foreach (KeyValuePair<string, UIActionArgument> argument in arguments)
        {
            if (!argument.Value.Offered && !command.Parameters.Contains(argument.Key, StringComparer.Ordinal))
                _warnings.Add(new(UICompileWarningKind.Advisory, $"Component '{component.Id}' passes argument '{argument.Key}' to command '{command.Name}' on '{sourceEvent.Name}', which has no parameter of that name; the command never sees it."));
        }
    }

    private CompiledUIActionArgument[] BuildActionArguments(IVisualComponent component, UIAction action, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        if (action.Arguments.Count == 0)
            return [];

        CompiledUIActionArgument[] result = new CompiledUIActionArgument[action.Arguments.Count];
        var index = 0;

        foreach (KeyValuePair<string, UIActionArgument> pair in action.Arguments)
        {
            result[index++] = BuildActionArgument(component, pair.Key, pair.Value, templatesByKey, componentContexts, rootPath);
        }

        return result;
    }

    private CompiledUIActionArgument BuildActionArgument(IVisualComponent component, string name, UIActionArgument argument, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return argument.Kind switch
        {
            UIActionArgumentKind.Literal => new CompiledUIActionArgument
            {
                Name = name,
                Kind = CompiledUIActionArgumentKind.Literal,
                Value = argument.Value
            },
            UIActionArgumentKind.EventKey => new CompiledUIActionArgument
            {
                Name = name,
                Kind = CompiledUIActionArgumentKind.EventKey,
                Value = argument.Value
            },
            // The value stands right after the keys the component's address needs, one per item scope it stands in.
            UIActionArgumentKind.EventValue => new CompiledUIActionArgument
            {
                Name = name,
                Kind = CompiledUIActionArgumentKind.EventKey,
                Value = CountItemScopes(component, componentContexts) + (argument.Value is int offset ? offset : 0)
            },
            UIActionArgumentKind.CurrentItem => BuildBindingActionArgument(component, name, argument.Kind, UIBindingPath.Relative(RecursivePath.Empty), CompiledUIActionArgumentKind.Binding, templatesByKey, componentContexts, rootPath),
            UIActionArgumentKind.CurrentItemKey => BuildBindingActionArgument(component, name, argument.Kind, UIBindingPath.Relative(RecursivePath.Empty), CompiledUIActionArgumentKind.CurrentItemKey, templatesByKey, componentContexts, rootPath),
            UIActionArgumentKind.GroupKey => BuildBindingActionArgument(component, name, argument.Kind, UIBindingPath.Relative(RecursivePath.Empty), CompiledUIActionArgumentKind.GroupKey, templatesByKey, componentContexts, rootPath),
            UIActionArgumentKind.Binding => BuildBindingActionArgument(component, name, argument.Kind, argument.Binding ?? throw new InvalidOperationException($"Action argument '{name}' has no binding."), CompiledUIActionArgumentKind.Binding, templatesByKey, componentContexts, rootPath),
            _ => throw new UnreachableException()
        };
    }

    /// <summary>How many item scopes the component stands in, itself included: the keys its address needs, as the runtime counts them.</summary>
    private int CountItemScopes(IVisualComponent component, Dictionary<string, ResolvedComponentContext> componentContexts)
        => ItemScopesOf(component.Id, componentContexts).Count;

    private CompiledUIActionArgument BuildBindingActionArgument(IVisualComponent component, string name, UIActionArgumentKind authored, UIBindingPath binding, CompiledUIActionArgumentKind kind, Dictionary<BindingTemplateKey, CompiledUIBindingTemplate> templatesByKey, Dictionary<string, ResolvedComponentContext> componentContexts, CompiledPath rootPath)
    {
        // An argument is read once as the command runs, where a fixed index or key resolves; only a binding kept live is refused it.
        CompiledPath fullPath = BuildBindingPath(component, binding, componentContexts, rootPath);

        EnsureArgumentResolves(component, name, authored, binding, fullPath);

        CompiledUIBindingTemplate template = GetOrAddTemplate(templatesByKey, fullPath.Source, fullPath.Template);

        return new CompiledUIActionArgument
        {
            Name = name,
            Kind = kind,
            SourceId = fullPath.Source.Id,
            TemplateId = template.Id,
            Parameters = fullPath.Parameters,
            DynamicParameterComponentIds = GetDynamicParameterComponentIds(fullPath.Parameters)
        };
    }

    /// <summary>
    /// Refuses an argument no press could read: an item's key where the component stands in no row, the current item where it has
    /// neither a row nor a context (it would be the controller), or a path the types it walks lack or the server cannot read off them
    /// — each failed only in the log. A path is refused only where the walk is certain (<see cref="CheckControllerPath"/>).
    /// </summary>
    private void EnsureArgumentResolves(IVisualComponent component, string name, UIActionArgumentKind kind, UIBindingPath binding, CompiledPath path)
    {
        if (kind is UIActionArgumentKind.CurrentItemKey or UIActionArgumentKind.GroupKey && path.Parameters.Length == 0)
            throw new InvalidOperationException($"Component '{component.Id}' passes argument '{name}' as {kind}, but stands in no row: an item's key is read off the row a control in an item template is drawn for.");

        if (kind == UIActionArgumentKind.CurrentItem && path.Source.Kind == CompiledUIBindingSourceKind.Controller && path.Template.Parts.Length == 0)
            throw new InvalidOperationException($"Component '{component.Id}' passes argument '{name}' as {kind}, but stands in no row and binds no context, so the item would be the controller itself.");

        if (kind != UIActionArgumentKind.Binding)
            return;

        var hint = binding.Scope == UIBindingScope.Parent
            ? " Inside an item template a control's own row is Relative (UIAction.ArgRelative, ArgCurrentItemKey); Parent is the scope around the row."
            : null;

        CheckControllerPath(component, $"passes argument '{name}' from", path, CertainPath.Refuses, ", so every press would fail.", hint);
    }

    /// <summary>
    /// Whether the component stands in a template a row may never be drawn with: one of a host that picks its template per row (a key
    /// property; a composite's typed parts, a tree's node kinds), or a group's header. A list's own template, a table's columns are
    /// drawn for every row.
    /// </summary>
    private bool MayGoUndrawn(IVisualComponent component)
    {
        for (var id = component.Id; id is not null; id = _parentByComponentId.GetValueOrDefault(id))
        {
            if (!_slotByRootComponentId.TryGetValue(id, out UIComponentSlot? slot) || !IsItemsTemplateSlot(slot.Kind))
                continue;

            if (slot.Kind == UIComponentSlotKind.GroupTemplate || slot.KeyProperty is not null)
                return true;

            if (HasTemplateKeyProperty(_components[GetAuthoringId(slot.OwnerComponentId)]))
                return true;
        }

        return false;
    }

    private bool HasTemplateKeyProperty(IVisualComponent owner)
        => owner is ITemplatedComponent templated
            && (templated.TemplateKeyProperty ?? (TryGetPropertyDefinition(owner.TypeKey, ITemplatedComponent.TemplateKeyPropertyProperty, out UIPropertyDefinition? definition) ? definition.DefaultValue as string : null)) is not null;

    /// <summary>
    /// Whether the compile can prove no row of the component's template is ever drawn: it stands in the rows of a list bound to one
    /// property of its row (a menu's submenu, bound to an entry's <c>Items</c>), and every item the host of that row declares leaves the
    /// property empty. Such a template is walked for no warning; a host of bound items may hold any, so its templates keep theirs.
    /// </summary>
    private bool IsNeverDrawn(IVisualComponent component)
    {
        for (var id = component.Id; id is not null; id = _parentByComponentId.GetValueOrDefault(id))
        {
            if (_slotByRootComponentId.TryGetValue(id, out UIComponentSlot? slot) && IsItemsTemplateSlot(slot.Kind) && DrawsNoRow(_components[GetAuthoringId(slot.OwnerComponentId)]))
                return true;
        }

        return false;
    }

    /// <summary>Whether a list bound to one property of the row it stands in draws no row: every item the row's host declares leaves it empty.</summary>
    private bool DrawsNoRow(IVisualComponent list)
    {
        if (list is not IItemsComponent items || !TryGetItemsBinding(items, out UIBinding binding) || binding.Scope != UIBindingScope.Relative
            || binding.Source.Count != 1 || binding.Source[0].Kind != PathSegmentKind.Property)
        {
            return false;
        }

        // From the list itself: a submenu is the root of its host's own template.
        for (var id = list.Id; id is not null; id = _parentByComponentId.GetValueOrDefault(id))
        {
            if (!_slotByRootComponentId.TryGetValue(id, out UIComponentSlot? slot) || !IsItemsTemplateSlot(slot.Kind))
                continue;

            // The row's host: only the items it declares are known; a bound host's rows are the controller's.
            return _components[GetAuthoringId(slot.OwnerComponentId)] is IItemsComponent { HasItems: true } host
                && !TryGetItemsBinding(host, out _)
                && LeaveEmpty(host.Items, binding.Source[0].Property);
        }

        return false;
    }

    /// <summary>Whether every item holds nothing under <paramref name="property"/>: no value, or a collection with no element.</summary>
    private static bool LeaveEmpty(IReadOnlyList<object?> items, string property)
    {
        foreach (var item in items)
        {
            if (!ItemContext.TryReadProperty(item, property, out var value))
                return false;

            if (value is null)
                continue;

            if (value is string || value is not IEnumerable collection || collection.GetEnumerator().MoveNext())
                return false;
        }

        return true;
    }

    /// <summary>Whether the command's press shows it is working; a built-in command, or one with no controller to read, does.</summary>
    private bool CommandShowsPending(string command)
        => _controllerType is null || !typeof(UIControllerBase).IsAssignableFrom(_controllerType) || UIControllerBase.ShowsPending(_controllerType, command);
}
