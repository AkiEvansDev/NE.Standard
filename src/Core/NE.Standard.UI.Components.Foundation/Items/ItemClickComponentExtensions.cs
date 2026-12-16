using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Components.Foundation.Items;

/// <summary>
/// The click-registration shorthands shared by every <see cref="IItemClickComponent"/>.
/// </summary>
public static class ItemClickComponentExtensions
{
    /// <summary>
    /// Registers a click command invoked when an item is clicked.
    /// </summary>
    public static T OnItemClick<T>(this T component, string command)
        where T : IItemClickComponent
        => component.OnItemClick(command, []);

    /// <summary>
    /// Registers a click command invoked when an item is clicked, with UI action arguments.
    /// </summary>
    public static T OnItemClick<T>(this T component, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        where T : IItemClickComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(arguments);

        component.OnClickableItemTemplates(template => _ = template.On(EventNames.Click, command, arguments));
        return component;
    }

    /// <summary>
    /// Runs a client effect when any item is clicked — a menu's or a split button's entries inserting their own key with
    /// <see cref="InsertTextEffect.CurrentItemKey(string, object?[])"/> — with no round trip.
    /// </summary>
    public static T OnItemClick<T>(this T component, ClientEffect effect)
        where T : IItemClickComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(effect);

        component.OnClickableItemTemplates(template => _ = template.InteractOn(EventNames.Click, effect));
        return component;
    }

    /// <summary>
    /// Runs a client effect on frame 0 just before an item's <c>OnItemClick</c> command leaves the page — e.g. opening an editor dialog
    /// immediately while the command loads the clicked item.
    /// </summary>
    public static T InteractBeforeItemClick<T>(this T component, ClientEffect effect)
        where T : IItemClickComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(effect);

        component.OnClickableItemTemplates(template => _ = template.InteractOn(EventNames.BeforePrefix + EventNames.Click, effect));
        return component;
    }

    /// <summary>
    /// Runs a client effect when the item whose key is <paramref name="key"/> is clicked — a menu's Copy, a context menu's or an action
    /// bar's entry, a split button's — with no round trip; the other items keep the command <c>OnItemClick</c> gave them.
    /// </summary>
    /// <remarks>
    /// The key is the item's, so a bound list's entries take it as a declared one's do; an effect aimed at the row the menu stands in
    /// (a message's text) finds it there. Only an effect an interaction may run is taken. Given twice for one key, both run.
    /// </remarks>
    public static T OnItemClick<T>(this T component, string key, ClientEffect effect)
        where T : IItemClickComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(effect);

        component.OnClickableItemTemplates(template => _ = template.InteractOnRow(EventNames.Click, key, effect));
        return component;
    }

    /// <summary>
    /// Registers a click command invoked when an item is clicked, with literal argument values.
    /// </summary>
    public static T OnItemClickLiteral<T>(this T component, string command, params KeyValuePair<string, object?>[] arguments)
        where T : IItemClickComponent
        => component.OnItemClick(command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Registers a click command that passes the clicked item as an argument.
    /// </summary>
    public static T OnItemClickWithItem<T>(this T component, string command, string argumentName = "item")
        where T : IItemClickComponent
        => component.OnItemClick(command, UIAction.ArgCurrentItem(argumentName));

    /// <summary>
    /// Registers a click command that passes the clicked item's key as an argument.
    /// </summary>
    public static T OnItemClickWithItemKey<T>(this T component, string command, string argumentName = "id")
        where T : IItemClickComponent
        => component.OnItemClick(command, UIAction.ArgCurrentItemKey(argumentName));

    /// <summary>
    /// Registers a click command with an argument derived from the specified <paramref name="argumentKind"/>.
    /// </summary>
    public static T OnItemClickWith<T>(this T component, string command, string argumentName, UIActionArgumentKind argumentKind)
        where T : IItemClickComponent
        => component.OnItemClick(command, UIAction.ArgCurrent(argumentKind, argumentName));
}
