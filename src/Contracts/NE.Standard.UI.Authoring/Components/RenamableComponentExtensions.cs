using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Shared inline-rename event and preset extensions for <see cref="IRenamableComponent"/> controls (<c>TextComponent</c>, <c>CodeInputComponent</c>, and header/tab regions).
/// </summary>
public static class RenamableComponentExtensions
{
    /// <summary>
    /// Registers a command invoked after an inline rename writes the component's new title back.
    /// </summary>
    public static T OnRename<T>(this T component, string command)
        where T : IRenamableComponent
        => component.OnRename(command, []);

    /// <summary>
    /// Registers a command with UI action arguments invoked after an inline rename writes the component's new title back.
    /// </summary>
    public static T OnRename<T>(this T component, string command, params KeyValuePair<string, UIActionArgument>[] arguments)
        where T : IRenamableComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(arguments);

        _ = component.On(EventNames.Rename, command, arguments);
        return component;
    }

    /// <summary>
    /// Registers a command with literal argument values invoked after an inline rename writes the component's new title back.
    /// </summary>
    public static T OnRenameLiteral<T>(this T component, string command, params KeyValuePair<string, object?>[] arguments)
        where T : IRenamableComponent
        => component.OnRename(command, UIActionArgument.Literals(arguments));

    /// <summary>
    /// Registers a command invoked after an inline rename writes the component's new title back, passing the enclosing row's item.
    /// </summary>
    public static T OnRenameWithItem<T>(this T component, string command, string argumentName = "item")
        where T : IRenamableComponent
        => component.OnRename(command, UIAction.ArgCurrentItem(argumentName));

    /// <summary>
    /// Registers a command invoked after an inline rename writes the component's new title back, passing the enclosing row's key.
    /// </summary>
    public static T OnRenameWithItemKey<T>(this T component, string command, string argumentName = "id")
        where T : IRenamableComponent
        => component.OnRename(command, UIAction.ArgCurrentItemKey(argumentName));

    /// <summary>
    /// Registers a command invoked after an inline rename writes the component's new title back, passing an argument derived from <paramref name="argumentKind"/>.
    /// </summary>
    public static T OnRenameWith<T>(this T component, string command, string argumentName, UIActionArgumentKind argumentKind)
        where T : IRenamableComponent
        => component.OnRename(command, UIAction.ArgCurrent(argumentKind, argumentName));

    /// <summary>
    /// Makes the component's title editable in place (double-click, F2 or header rename button), binding both its shown title and two-way
    /// renamed title to <paramref name="titlePath"/> and optionally running <paramref name="renameCommand"/> on commit.
    /// </summary>
    public static T Editable<T>(this T component, string titlePath, UIBindingScope scope = UIBindingScope.Root, string? renameCommand = null)
        where T : ITextBaseComponent, IRenamableItemsComponent, IRenamableComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(titlePath);

        return component.Editable(RecursivePath.Parse(titlePath), scope, renameCommand);
    }

    /// <inheritdoc cref="Editable{T}(T, string, UIBindingScope, string?)"/>
    public static T Editable<T>(this T component, RecursivePath titlePath, UIBindingScope scope = UIBindingScope.Root, string? renameCommand = null)
        where T : ITextBaseComponent, IRenamableItemsComponent, IRenamableComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(titlePath);

        _ = component.BindProperty(ITextBaseComponent.TitleProperty, titlePath, scope);
        _ = component.BindProperty(IRenamableComponent.RenamedTitleProperty, titlePath, scope, UIBindingMode.TwoWay);
        _ = component.MarkAsContent(ITextBaseComponent.TitleProperty);
        component.Renamable = true;
        component.ClearNonOptionalBinding(IRenamableItemsComponent.RenamableProperty);

        if (renameCommand is null)
            return component;

        ArgumentException.ThrowIfNullOrWhiteSpace(renameCommand);

        return component.OnRename(renameCommand);
    }

    /// <inheritdoc cref="Editable{T}(T, string, UIBindingScope, string?)"/>
    public static T Editable<T, TSource>(this T component, Expression<Func<TSource, object?>> titlePath, UIBindingScope scope = UIBindingScope.Root, string? renameCommand = null)
        where T : ITextBaseComponent, IRenamableItemsComponent, IRenamableComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(titlePath);

        return component.Editable(RecursivePath.FromExpression(titlePath), scope, renameCommand);
    }
}
