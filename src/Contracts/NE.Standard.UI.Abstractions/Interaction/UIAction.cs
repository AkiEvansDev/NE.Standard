using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;

namespace NE.Standard.UI.Abstractions.Interaction;

/// <summary>
/// Represents a UI command invocation with optional named arguments.
/// </summary>
public sealed class UIAction
{
    /// <summary>
    /// Creates an action invoking the given command with no arguments.
    /// </summary>
    public UIAction(string command) : this(command, null) { }

    /// <summary>
    /// Creates an action invoking the given command with the given named arguments.
    /// </summary>
    public UIAction(string command, IReadOnlyDictionary<string, UIActionArgument>? arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        Command = command;
        Arguments = arguments is null || arguments.Count == 0
            ? []
            : arguments.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the command name.
    /// </summary>
    public string Command { get; }

    /// <summary>
    /// Gets the named action arguments.
    /// </summary>
    public IReadOnlyDictionary<string, UIActionArgument> Arguments { get; }

    /// <summary>
    /// Creates a literal action argument entry.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> Arg(string name, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.Literal(value));
    }

    /// <summary>
    /// Creates an action argument entry resolved from the current item.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgCurrentItem(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.CurrentItem());
    }

    /// <summary>
    /// Creates an action argument entry for the current item or its key, chosen by <paramref name="kind"/>.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgCurrent(UIActionArgumentKind kind, string name)
        => kind switch
        {
            UIActionArgumentKind.CurrentItem => ArgCurrentItem(name),
            UIActionArgumentKind.CurrentItemKey => ArgCurrentItemKey(name),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, $"Only '{nameof(UIActionArgumentKind.CurrentItem)}' and '{nameof(UIActionArgumentKind.CurrentItemKey)}' can be named without a path.")
        };

    /// <summary>
    /// Creates an action argument entry resolved from the current item key, verified at runtime against the
    /// collection it addresses.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgCurrentItemKey(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.CurrentItemKey());
    }

    /// <summary>
    /// Creates an action argument entry resolved from the current item's group — in a group header, the group the header heads,
    /// whichever item it is drawn from.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgGroupKey(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.GroupKey());
    }

    /// <summary>
    /// Creates an action argument entry resolved from one key of the event's own chain, identified by its place
    /// (for events with more than one key).
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgEventKey(string name, int index)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.EventKey(index));
    }

    /// <summary>
    /// Marks an argument the framework offers beside the author's own: a command with no parameter for it is not warned of.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> Offered(KeyValuePair<string, UIActionArgument> argument)
        => new(argument.Key, argument.Value with { Offered = true });

    /// <summary>
    /// Prepends the framework's <paramref name="offered"/> event arguments before the caller's explicit <paramref name="arguments"/>,
    /// skipping any offered entry whose parameter key was explicitly supplied by the caller.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument>[] WithOffered(
        IReadOnlyList<KeyValuePair<string, UIActionArgument>> arguments,
        params KeyValuePair<string, UIActionArgument>[] offered)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(offered);

        if (offered.Length == 0)
            return [.. arguments];

        List<KeyValuePair<string, UIActionArgument>> combined = [with(offered.Length + arguments.Count)];

        for (var i = 0; i < offered.Length; i++)
        {
            var overridden = false;

            for (var j = 0; j < arguments.Count; j++)
            {
                if (string.Equals(arguments[j].Key, offered[i].Key, StringComparison.Ordinal))
                {
                    overridden = true;
                    break;
                }
            }

            if (!overridden)
                combined.Add(Offered(offered[i]));
        }

        for (var j = 0; j < arguments.Count; j++)
            combined.Add(arguments[j]);

        return [.. combined];
    }

    /// <summary>
    /// Creates an action argument entry resolved from what the event carries after the keys that address its component — a dropped
    /// row's new index, beside <see cref="ArgCurrentItemKey"/> for the row itself.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgEventValue(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return ArgEventValue(name, 0);
    }

    /// <summary>
    /// Creates an action argument entry resolved from the value at <paramref name="index"/> of what the event carries after the keys
    /// that address its component.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgEventValue(string name, int index)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.EventValue(index));
    }

    /// <summary>
    /// Creates an action argument entry resolved from a typed binding path relative to the root context.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgRoot<TSource>(string name, Expression<Func<TSource, object?>> path)
        => ArgBinding(name, RecursivePath.FromExpression(path), UIBindingScope.Root);

    /// <summary>
    /// Creates an action argument entry resolved from a binding path relative to the root context.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgRoot(string name, string path)
        => ArgBinding(name, path, UIBindingScope.Root);

    /// <summary>
    /// Creates an action argument entry resolved from a typed binding path in the scope around the component's own.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgParent<TSource>(string name, Expression<Func<TSource, object?>> path)
        => ArgBinding(name, RecursivePath.FromExpression(path), UIBindingScope.Parent);

    /// <summary>
    /// Creates an action argument entry resolved from a binding path in the scope around the component's own: the row a menu inside a
    /// row is drawn for, but the controller (or an outer row) for a control straight in a row — whose own row is <see cref="ArgRelative(string, string)"/>.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgParent(string name, string path)
        => ArgBinding(name, path, UIBindingScope.Parent);

    /// <summary>
    /// Creates an action argument entry resolved from a typed binding path relative to the current context — inside an item template, the row.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgRelative<TSource>(string name, Expression<Func<TSource, object?>> path)
        => ArgBinding(name, RecursivePath.FromExpression(path), UIBindingScope.Relative);

    /// <summary>
    /// Creates an action argument entry resolved from a binding path relative to the current context — inside an item template, the row.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgRelative(string name, string path)
        => ArgBinding(name, path, UIBindingScope.Relative);

    /// <summary>
    /// Creates an action argument entry resolved from a typed binding path.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgBinding<TSource>(string name, Expression<Func<TSource, object?>> path, UIBindingScope scope = UIBindingScope.Relative)
        => ArgBinding(name, RecursivePath.FromExpression(path), scope);

    /// <summary>
    /// Creates an action argument entry resolved from a binding path.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgBinding(string name, string path, UIBindingScope scope = UIBindingScope.Relative)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return ArgBinding(name, RecursivePath.Parse(path), scope);
    }

    /// <summary>
    /// Creates an action argument entry resolved from a binding path.
    /// </summary>
    public static KeyValuePair<string, UIActionArgument> ArgBinding(string name, RecursivePath path, UIBindingScope scope = UIBindingScope.Relative)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(path);

        return new KeyValuePair<string, UIActionArgument>(name, UIActionArgument.Bind(new UIBindingPath(path, scope)));
    }

    public override string ToString()
        => Arguments.Count == 0
            ? Command
            : $"{Command}({string.Join(", ", Arguments.Select(a => $"{a.Key}:{a.Value}"))})";
}
