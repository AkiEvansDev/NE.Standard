using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Components.Foundation.Inputs;

/// <summary>
/// Base class for inputs whose value is chosen from a bound list of options, providing the option collection API and item template.
/// </summary>
/// <remarks>The value is whatever the input makes of the options: one key for a select, a list of keys for a multi-select.</remarks>
public abstract partial class OptionsInputComponentBase<TComponent, TItem, TValue>(string? id = null) : InputTemplatedComponentBase<TComponent, TItem, TValue, ITextComponent>(id)
    where TComponent : OptionsInputComponentBase<TComponent, TItem, TValue>, IUIComponentDefinition
    where TItem : class, IOptionModel
{
    /// <summary>
    /// Adds a single option to the list.
    /// </summary>
    public TComponent AddOption(TItem option)
    {
        _ = AddItem(option);
        return Self;
    }

    /// <summary>
    /// Adds multiple options to the list.
    /// </summary>
    public TComponent AddOptions(params TItem[] options)
        => AddOptions((IEnumerable<TItem>)options);

    /// <summary>
    /// Adds multiple options to the list.
    /// </summary>
    public TComponent AddOptions(IEnumerable<TItem> options)
    {
        _ = AddItems(options);
        return Self;
    }

    /// <summary>
    /// Replaces the list of options.
    /// </summary>
    public TComponent SetOptions(params TItem[] options)
        => SetOptions((IEnumerable<TItem>)options);

    /// <summary>
    /// Replaces the list of options.
    /// </summary>
    public TComponent SetOptions(IEnumerable<TItem> options)
    {
        _ = SetItems(options);
        return Self;
    }

    /// <summary>
    /// Binds the list of options to a property at the given string path.
    /// </summary>
    public TComponent BindOptions(string path, UIBindingScope scope, UIBindingMode mode)
        => BindItems(path, scope, mode);

    /// <summary>
    /// Binds the list of options to a property at the given string path.
    /// </summary>
    public TComponent BindOptions(string path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode mode = UIBindingMode.OneWay, bool optional = false)
        => BindItems(path, scope, mode, optional);

    /// <summary>
    /// Binds the list of options to a property at the given recursive path.
    /// </summary>
    public TComponent BindOptions(RecursivePath path, UIBindingScope scope, UIBindingMode mode)
        => BindItems(path, scope, mode);

    /// <summary>
    /// Binds the list of options to a property at the given recursive path.
    /// </summary>
    public TComponent BindOptions(RecursivePath path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode mode = UIBindingMode.OneWay, bool optional = false)
        => BindItems(path, scope, mode, optional);

    /// <summary>
    /// Binds the list of options to a property at the given typed path expression.
    /// </summary>
    public TComponent BindOptions<TSource>(Expression<Func<TSource, object?>> path, UIBindingScope scope, UIBindingMode mode)
        => BindItems(RecursivePath.FromExpression(path), scope, mode);

    /// <summary>
    /// Binds the list of options to a property at the given typed path expression.
    /// </summary>
    public TComponent BindOptions<TSource>(Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Root, UIBindingMode mode = UIBindingMode.OneWay, bool optional = false)
        => BindItems(RecursivePath.FromExpression(path), scope, mode, optional);
}

/// <summary>
/// Base class for inputs whose value is one option from a bound list — the option's key.
/// </summary>
public abstract class OptionsInputComponentBase<TComponent, TItem>(string? id = null) : OptionsInputComponentBase<TComponent, TItem, string?>(id)
    where TComponent : OptionsInputComponentBase<TComponent, TItem>, IUIComponentDefinition
    where TItem : class, IOptionModel
{ }
