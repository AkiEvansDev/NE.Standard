using System;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Items;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Shared virtualization and windowed-source binding helpers for <see cref="IItemsHostComponent"/> hosts (<c>ItemsViewComponent</c>, <c>TableComponent</c>, <c>DataGridComponent</c>).
/// </summary>
public static class ItemsHostComponentExtensions
{
    /// <summary>
    /// Keeps only the rows in view in the document, for a collection the client holds whole.
    /// </summary>
    public static T Virtualized<T>(this T component)
        where T : IItemsHostComponent
    {
        ArgumentNullException.ThrowIfNull(component);

        component.HostMode = VirtualizeMode(component.HostMode);
        return component;
    }

    /// <summary>
    /// Binds the host's rows to a windowed source on the controller.
    /// </summary>
    /// <remarks>The path names the source; the compiler appends the property holding its realized window.</remarks>
    public static T BindSource<T>(this T component, string path, UIBindingScope scope = UIBindingScope.Root)
        where T : IItemsHostComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return component.BindSource(RecursivePath.Parse(path), scope);
    }

    /// <inheritdoc cref="BindSource{T}(T, string, UIBindingScope)"/>
    public static T BindSource<T>(this T component, RecursivePath path, UIBindingScope scope = UIBindingScope.Root)
        where T : IItemsHostComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(path);

        component.HostMode = WindowMode(component.HostMode);
        _ = component.BindProperty(IItemsComponent.ItemsProperty, path, scope);
        return component;
    }

    /// <inheritdoc cref="BindSource{T}(T, string, UIBindingScope)"/>
    public static T BindSource<T, TSource>(this T component, Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root)
        where T : IItemsHostComponent, IPropertyBindingComponent
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(path);

        return component.BindSource(RecursivePath.FromExpression(path), scope);
    }

    private static UIItemsHostMode VirtualizeMode(UIItemsHostMode? current)
    {
        if (current == UIItemsHostMode.Windowed)
            throw new InvalidOperationException("A windowed host already keeps only its window; it cannot be virtualized as well.");

        return UIItemsHostMode.Virtualized;
    }

    private static UIItemsHostMode WindowMode(UIItemsHostMode? current)
    {
        if (current == UIItemsHostMode.Virtualized)
            throw new InvalidOperationException("A virtualized host holds its collection whole; a source hands over one window at a time instead.");

        return UIItemsHostMode.Windowed;
    }
}
