using System;
using System.Collections.Generic;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Components.BuiltIns.Layouts;

/// <summary>
/// Shared fluent helpers for placing multiple controls at the far edge of an <see cref="IHeaderActionComponent{T}"/>'s header or caption row.
/// </summary>
public static class HeaderActionComponentExtensions
{
    /// <summary>
    /// Sets the controls the header or caption row carries at its far edge (one as it is, more in a horizontal row 4 px apart).
    /// </summary>
    public static T SetHeaderActions<T>(this T component, params IVisualComponent[] actions)
        where T : IHeaderActionComponent<T>
        => component.SetHeaderActions((IEnumerable<IVisualComponent>)actions);

    /// <summary>
    /// Sets the controls the header or caption row carries at its far edge (one as it is, more in a horizontal row 4 px apart).
    /// </summary>
    public static T SetHeaderActions<T>(this T component, IEnumerable<IVisualComponent> actions)
        where T : IHeaderActionComponent<T>
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(actions);

        IVisualComponent[] buffer = [.. actions];

        if (buffer.Length == 0)
            return component;

        return component.SetHeaderAction(PackActions(buffer));
    }

    private static IVisualComponent PackActions(IVisualComponent[] actions)
    {
        foreach (IVisualComponent action in actions)
            ArgumentNullException.ThrowIfNull(action);

        return actions.Length == 1
            ? actions[0]
            : new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetSpacing(4)
                .SetVerticalAlignment(UIAlignment.Center)
                .AddChildren(actions);
    }
}
