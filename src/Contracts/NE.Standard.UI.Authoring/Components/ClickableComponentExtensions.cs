using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Primitives.Constants;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Shared click-registration shorthands for <see cref="IPressableComponent"/> controls (<c>ButtonComponent</c>, <c>SurfaceComponent</c>,
/// <c>CardComponent</c>, <c>FileTileComponent</c>, <c>ImageComponent</c>, <c>DefaultRowTemplate</c>).
/// </summary>
public static class ClickableComponentExtensions
{
    /// <summary>
    /// Registers a command invoked when the component is clicked.
    /// </summary>
    public static T OnClick<T>(this T component, string command)
        where T : IPressableComponent
        => component.OnClick(command, []);

    /// <summary>
    /// Registers a command with UI action arguments invoked when the component is clicked.
    /// </summary>
    public static T OnClick<T>(this T component, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        where T : IPressableComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(arguments);

        _ = component.On(EventNames.Click, command, arguments);
        return component;
    }

    /// <summary>
    /// Registers a command with literal argument values invoked when the component is clicked.
    /// </summary>
    public static T OnClickLiteral<T>(this T component, string command, params KeyValuePair<string, object?>[] arguments)
        where T : IPressableComponent
        => component.OnClick(command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Registers a command invoked when the component is clicked, passing the enclosing row's item key as <paramref name="argumentName"/>.
    /// </summary>
    public static T OnClickWithItemKey<T>(this T component, string command, string argumentName = "id")
        where T : IPressableComponent
        => component.OnClick(command, UIAction.ArgCurrentItemKey(argumentName));
}
