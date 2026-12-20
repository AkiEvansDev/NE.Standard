using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Components.Foundation;

public abstract partial class VisualComponentBase<TComponent>
{
    /// <summary>
    /// Adds an interaction from a local source property to the same target property.
    /// </summary>
    public TComponent Interact(UIProperty property, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
        => Interact(property, property, @operator, value, whenTrue, whenFalse);

    /// <summary>
    /// Adds an interaction from a local source property to a target property.
    /// </summary>
    public TComponent Interact(UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
        => Interact(Id, source, target, @operator, value, whenTrue, whenFalse);

    /// <summary>
    /// Adds an interaction from another component's property to a local target property.
    /// </summary>
    public TComponent Interact(IVisualComponent sourceComponent, UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return Interact(sourceComponent.Id, source, target, @operator, value, whenTrue, whenFalse);
    }

    /// <summary>
    /// Adds an interaction from a property reference to a local target property.
    /// </summary>
    public TComponent Interact(string sourceComponentId, UIProperty source, UIProperty target, UIComparisonOperator @operator = UIComparisonOperator.Equal, object? value = null, object? whenTrue = null, object? whenFalse = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(new UIInteraction(sourceComponentId, source, target, @operator, value, whenTrue, whenFalse));
        return Self;
    }

    /// <summary>
    /// Copies another component's value into a target property of this one on the page, live while the reader drags or types — a
    /// slider previewing a picture's dim with no round trip.
    /// </summary>
    public TComponent InteractCopyValue(IVisualComponent sourceComponent, UIProperty target)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractCopyValue(sourceComponent.Id, IInputComponent.ValueProperty, target);
    }

    /// <summary>
    /// Copies another component's value into a target property of this one on the page, live while the reader drags or types — a
    /// slider previewing a picture's dim with no round trip.
    /// </summary>
    public TComponent InteractCopyValue(string sourceComponentId, UIProperty target)
        => InteractCopyValue(sourceComponentId, IInputComponent.ValueProperty, target);

    /// <summary>
    /// Copies another component's property into a target property of this one on the page, live while the reader moves the source.
    /// </summary>
    /// <remarks>The two properties' types are checked when the view compiles: a number takes a number, anything else its own type.</remarks>
    public TComponent InteractCopyValue(IVisualComponent sourceComponent, UIProperty source, UIProperty target)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractCopyValue(sourceComponent.Id, source, target);
    }

    /// <summary>
    /// Copies another component's property into a target property of this one on the page, live while the reader moves the source.
    /// </summary>
    /// <remarks>The two properties' types are checked when the view compiles: a number takes a number, anything else its own type.</remarks>
    public TComponent InteractCopyValue(string sourceComponentId, UIProperty source, UIProperty target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(UIInteraction.CopyValue(sourceComponentId, source, target));
        return Self;
    }

    /// <summary>
    /// Adds an interaction triggered just before the command this component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    /// <remarks>The view does not compile unless the source runs a command on that event; it is not raised for one refused before it leaves (see <see cref="ShowLoadingDuring(string)"/>).</remarks>
    public TComponent InteractBefore(string eventName, UIProperty target, object? value)
        => InteractBefore(Id, eventName, target, value);

    /// <summary>
    /// Adds an interaction triggered just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(IVisualComponent sourceComponent, string eventName, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, eventName, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(string sourceComponentId, string eventName, UIProperty target, object? value)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.BeforePrefix, eventName), target, value);

    /// <summary>
    /// Runs a client effect just before the command this component runs on <paramref name="eventName"/> leaves the page — a field
    /// focused or a dialog closed by the press that saves.
    /// </summary>
    /// <remarks>An effect beside a command goes here or in <see cref="InteractAfter(string, ClientEffect)"/>: an <c>InteractOn</c> of an event its source runs a command on never fires, and does not compile.</remarks>
    public TComponent InteractBefore(string eventName, ClientEffect effect)
        => InteractBefore(Id, eventName, effect);

    /// <summary>
    /// Runs a client effect just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(IVisualComponent sourceComponent, string eventName, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, eventName, effect);
    }

    /// <summary>
    /// Runs a client effect just before the command another component runs on <paramref name="eventName"/> leaves the page.
    /// </summary>
    public TComponent InteractBefore(string sourceComponentId, string eventName, ClientEffect effect)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.BeforePrefix, eventName), effect);

    /// <summary>The name an event's command is raised under for interactions alone, before it leaves or after its answer.</summary>
    private static string LifecycleEventName(string prefix, string eventName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);

        if (eventName.StartsWith(EventNames.BeforePrefix, StringComparison.Ordinal) || eventName.StartsWith(EventNames.AfterPrefix, StringComparison.Ordinal))
            throw new ArgumentException($"'{eventName}' already names a command's before or after; name the event itself.", nameof(eventName));

        return prefix + eventName;
    }

    /// <summary>
    /// Adds an interaction triggered once the command this component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string eventName, UIProperty target, object? value)
        => InteractAfter(Id, eventName, target, value);

    /// <summary>
    /// Adds an interaction triggered once the command another component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(IVisualComponent sourceComponent, string eventName, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, eventName, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered once the command another component runs on <paramref name="eventName"/> has been answered and the
    /// answer applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string sourceComponentId, string eventName, UIProperty target, object? value)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.AfterPrefix, eventName), target, value);

    /// <summary>
    /// Runs a client effect once the command this component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string eventName, ClientEffect effect)
        => InteractAfter(Id, eventName, effect);

    /// <summary>
    /// Runs a client effect once the command another component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(IVisualComponent sourceComponent, string eventName, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, eventName, effect);
    }

    /// <summary>
    /// Runs a client effect once the command another component runs on <paramref name="eventName"/> has been answered and the answer
    /// applied, or the connection dropped under it.
    /// </summary>
    public TComponent InteractAfter(string sourceComponentId, string eventName, ClientEffect effect)
        => InteractOn(sourceComponentId, LifecycleEventName(EventNames.AfterPrefix, eventName), effect);

    /// <summary>
    /// Adds an interaction triggered before this component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(UIProperty target, object? value)
        => InteractBefore(EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, EventNames.Click, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(string sourceComponentId, UIProperty target, object? value)
        => InteractBefore(sourceComponentId, EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered after this component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(UIProperty target, object? value)
        => InteractAfter(EventNames.Click, target, value);

    /// <summary>
    /// Adds an interaction triggered after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, EventNames.Click, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(string sourceComponentId, UIProperty target, object? value)
        => InteractAfter(sourceComponentId, EventNames.Click, target, value);

    /// <summary>
    /// Runs a client effect before this component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(ClientEffect effect)
        => InteractBefore(EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(IVisualComponent sourceComponent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractBefore(sourceComponent.Id, EventNames.Click, effect);
    }

    /// <summary>
    /// Runs a client effect before another component's click event command.
    /// </summary>
    public TComponent InteractBeforeClick(string sourceComponentId, ClientEffect effect)
        => InteractBefore(sourceComponentId, EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect after this component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(ClientEffect effect)
        => InteractAfter(EventNames.Click, effect);

    /// <summary>
    /// Runs a client effect after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(IVisualComponent sourceComponent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractAfter(sourceComponent.Id, EventNames.Click, effect);
    }

    /// <summary>
    /// Runs a client effect after another component's click event command.
    /// </summary>
    public TComponent InteractAfterClick(string sourceComponentId, ClientEffect effect)
        => InteractAfter(sourceComponentId, EventNames.Click, effect);

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command it runs on <paramref name="eventName"/>: from just
    /// before the command leaves until its answer has been applied or the connection dropped under it, with nothing to bind or clear.
    /// </summary>
    /// <remarks>
    /// Any event this component runs a command on: a click, a submit (a click whose form has passed its rules), a change once its value
    /// has reached the server, a search, Enter or Escape in a field, an expander's or a flyout's. An item's or a row's event belongs to
    /// the template the item is drawn from, so it is asked there and shows on that row. A view asking it for an event this component
    /// runs no command on does not compile. Nothing shows for a command refused before it leaves: a press repeated while its command
    /// runs, a form failing its rules, a value the controller refused.
    /// </remarks>
    public TComponent ShowLoadingDuring(string eventName)
        => ShowLoadingDuring(Id, eventName);

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command another component runs on <paramref name="eventName"/>
    /// — a form's panel busy while its submit button's command runs.
    /// </summary>
    /// <remarks>The view does not compile unless <paramref name="sourceComponent"/> runs a command on that event.</remarks>
    public TComponent ShowLoadingDuring(IVisualComponent sourceComponent, string eventName)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return ShowLoadingDuring(sourceComponent.Id, eventName);
    }

    /// <summary>
    /// Shows this component loading for exactly the round trip of the command another component runs on <paramref name="eventName"/>
    /// — a form's panel busy while its submit button's command runs.
    /// </summary>
    /// <remarks>The view does not compile unless <paramref name="sourceComponentId"/> runs a command on that event.</remarks>
    public TComponent ShowLoadingDuring(string sourceComponentId, string eventName)
        => InteractBefore(sourceComponentId, eventName, IVisualComponent.LoadingProperty, true)
            .InteractAfter(sourceComponentId, eventName, IVisualComponent.LoadingProperty, false);

    IVisualComponent IVisualComponent.On(string eventName, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(eventName, command, arguments);

    IVisualComponent IVisualComponent.InteractOn(string eventName, ClientEffect effect)
        => InteractOn(eventName, effect);

    IVisualComponent IVisualComponent.InteractOnRow(string eventName, string rowKey, ClientEffect effect)
        => InteractOnRow(eventName, rowKey, effect);

    /// <summary>
    /// Adds an interaction triggered when the pointer enters this component.
    /// </summary>
    public TComponent InteractOnHoverStart(UIProperty target, object? value)
        => InteractOn(EventNames.HoverStart, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer enters another component.
    /// </summary>
    public TComponent InteractOnHoverStart(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, EventNames.HoverStart, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered when the pointer enters another component.
    /// </summary>
    public TComponent InteractOnHoverStart(string sourceComponentId, UIProperty target, object? value)
        => InteractOn(sourceComponentId, EventNames.HoverStart, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves this component.
    /// </summary>
    public TComponent InteractOnHoverEnd(UIProperty target, object? value)
        => InteractOn(EventNames.HoverEnd, target, value);

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves another component.
    /// </summary>
    public TComponent InteractOnHoverEnd(IVisualComponent sourceComponent, UIProperty target, object? value)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, EventNames.HoverEnd, target, value);
    }

    /// <summary>
    /// Adds an interaction triggered when the pointer leaves another component.
    /// </summary>
    public TComponent InteractOnHoverEnd(string sourceComponentId, UIProperty target, object? value)
        => InteractOn(sourceComponentId, EventNames.HoverEnd, target, value);

    /// <summary>
    /// Adds an interaction triggered by this component's event.
    /// </summary>
    public TComponent InteractOn(string sourceEvent, UIProperty target, object? whenTriggered)
        => InteractOn(Id, sourceEvent, target, whenTriggered);

    /// <summary>
    /// Adds an interaction triggered by another component's event.
    /// </summary>
    public TComponent InteractOn(IVisualComponent sourceComponent, string sourceEvent, UIProperty target, object? whenTriggered)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, sourceEvent, target, whenTriggered);
    }

    /// <summary>
    /// Adds an interaction triggered by another component event.
    /// </summary>
    public TComponent InteractOn(string sourceComponentId, string sourceEvent, UIProperty target, object? whenTriggered)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceEvent);

        EnsureBindingAllowed(target, UIBindingMode.OneWay);

        _interactions.Add(new UIInteraction(sourceComponentId, sourceEvent, target, whenTriggered));
        return Self;
    }

    /// <summary>
    /// Adds an interaction that runs a client effect when this component's event fires.
    /// </summary>
    public TComponent InteractOn(string sourceEvent, ClientEffect effect)
        => InteractOn(Id, sourceEvent, effect);

    /// <summary>
    /// Adds an interaction that runs a client effect when another component's event fires.
    /// </summary>
    public TComponent InteractOn(IVisualComponent sourceComponent, string sourceEvent, ClientEffect effect)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return InteractOn(sourceComponent.Id, sourceEvent, effect);
    }

    /// <summary>
    /// Adds an interaction that runs a client effect when another component's event fires.
    /// </summary>
    public TComponent InteractOn(string sourceComponentId, string sourceEvent, ClientEffect effect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceEvent);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(sourceComponentId, sourceEvent, effect));
        return Self;
    }

    /// <summary>
    /// Runs a client effect when this component's event fires in the row whose key is <paramref name="rowKey"/> — one entry's press, on a
    /// menu's entry template — in place of the command the event runs for the other rows, with no round trip.
    /// </summary>
    /// <remarks>The component stands in a row (an item template), or the view does not compile; the effect is one an interaction may run.</remarks>
    public TComponent InteractOnRow(string eventName, string rowKey, ClientEffect effect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(Id, eventName, rowKey, effect));
        return Self;
    }

    /// <summary>
    /// Adds an interaction that runs a client effect while a local source property satisfies the comparison.
    /// </summary>
    public TComponent Interact(UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
        => Interact(Id, source, effect, @operator, value);

    /// <summary>
    /// Adds an interaction that runs a client effect while another component's property satisfies the comparison.
    /// </summary>
    public TComponent Interact(IVisualComponent sourceComponent, UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
    {
        ArgumentNullException.ThrowIfNull(sourceComponent);
        return Interact(sourceComponent.Id, source, effect, @operator, value);
    }

    /// <summary>
    /// Adds an interaction that runs a client effect while another component's property satisfies the comparison.
    /// </summary>
    public TComponent Interact(string sourceComponentId, UIProperty source, ClientEffect effect, UIComparisonOperator @operator = UIComparisonOperator.Required, object? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentId);
        ArgumentNullException.ThrowIfNull(effect);

        _interactions.Add(new UIInteraction(sourceComponentId, source, effect, @operator, value));
        return Self;
    }

    /// <summary>
    /// Registers or replaces an event command.
    /// </summary>
    public TComponent On(string eventName, string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        AddOrReplaceEvent(new UIEvent(eventName, new UIAction(command)));
        return Self;
    }

    private void AddOrReplaceEvent(UIEvent uiEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiEvent.Name);
        ArgumentNullException.ThrowIfNull(uiEvent.Action);

        if (_eventIndexes.TryGetValue(uiEvent.Name, out var existingIndex))
        {
            _events[existingIndex] = uiEvent;
            return;
        }

        _eventIndexes.Add(uiEvent.Name, _events.Count);
        _events.Add(uiEvent);
    }

    /// <summary>
    /// Registers or replaces an event command with action arguments.
    /// </summary>
    public TComponent On(string eventName, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(arguments);

        Dictionary<string, UIActionArgument> mapped = [with(StringComparer.Ordinal)];

        for (var i = 0; i < arguments.Length; i++)
        {
            KeyValuePair<string, UIActionArgument> pair = arguments[i];

            ArgumentException.ThrowIfNullOrWhiteSpace(pair.Key);

            if (!mapped.TryAdd(pair.Key, pair.Value))
                throw new InvalidOperationException($"Event argument '{pair.Key}' is already registered.");
        }

        AddOrReplaceEvent(new UIEvent(eventName, new UIAction(command, mapped)));
        return Self;
    }

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/> (<c>DragKind</c>), dragged onto this component or pasted on it: the
    /// command receives them as a <c>UIDrop</c> in its argument named <c>drop</c>.
    /// </summary>
    /// <remarks>A kind no component of the view offers is refused when the view compiles.</remarks>
    public TComponent OnDrop(string kind, string command)
        => OnDrop(kind, command, []);

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/>, the command receiving the drop as <c>drop</c> beside the arguments
    /// given — which of several alike targets it was, say.
    /// </summary>
    public TComponent OnDrop(string kind, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(arguments);

        return On(EventNames.DropPrefix + kind, command, [UIAction.Offered(UIAction.ArgEventValue("drop")), .. arguments]);
    }

    /// <summary>
    /// Takes the items a host offers as <paramref name="kind"/>, the command receiving the drop as <c>drop</c> beside the literal
    /// arguments given.
    /// </summary>
    public TComponent OnDropLiteral(string kind, string command, params KeyValuePair<string, object?>[] arguments)
        => OnDrop(kind, command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Registers a command invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpen(string command)
        => On(EventNames.Open, command);

    /// <summary>
    /// Registers a command with action arguments invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpen(string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        => On(EventNames.Open, command, arguments);

    /// <summary>
    /// Registers a command with literal arguments invoked when the side drawer rooted at this component is opened.
    /// </summary>
    /// <remarks>Refused when the view compiles unless this component is the root of a side region that can open as a drawer.</remarks>
    public TComponent OnDrawerOpenLiteral(string command, params KeyValuePair<string, object?>[] arguments)
        => OnLiteral(EventNames.Open, command, arguments);

    /// <summary>
    /// Registers or replaces an event command with literal action arguments.
    /// </summary>
    public TComponent OnLiteral(string eventName, string command, params KeyValuePair<string, object?>[] arguments)
        => On(eventName, command, UIActionArgument.Literals(arguments));
}
