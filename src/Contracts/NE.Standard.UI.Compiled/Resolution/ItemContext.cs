using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Localization;

namespace NE.Standard.UI.Compiled.Resolution;

/// <summary>
/// One item a template is resolved against, reading properties by name and stepping through <c>[]</c> slots from the scope
/// stack; the client's <c>binding-template-evaluator.ts</c> does the same walk.
/// </summary>
public readonly struct ItemContext(object? item) : IEquatable<ItemContext>
{
    private readonly record struct CachedProperty(PropertyInfo Property, Func<object, object?> Getter);

    private static readonly ConcurrentDictionary<(Type Type, string Name), CachedProperty?> PropertyCache = new();
    private static readonly ConcurrentDictionary<Type, Func<object, string, (bool Found, object? Value)>?> StringDictionaryReaderCache = new();
    private static readonly ConcurrentDictionary<Type, Func<object, int, (bool Found, object? Value)>?> IndexedListReaderCache = new();

    /// <summary>
    /// Gets the item templates are resolved against.
    /// </summary>
    public object? Item { get; } = item;

    /// <summary>
    /// Attempts to resolve a compiled binding template against the item and the enclosing scopes.
    /// </summary>
    public bool TryResolveBindingTemplate(CompiledUIBindingTemplate template, CompiledUIBindingParameter[] parameters, IReadOnlyList<UIDynamicParameterScope> scopes, out object? value)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(scopes);

        return TryResolve(template.Parsed, parameters, scopes, out value);
    }

    /// <summary>
    /// Attempts to resolve a binding template string against the item and the enclosing scopes; false where it is no template.
    /// </summary>
    public bool TryResolveBindingTemplate(string template, CompiledUIBindingParameter[] parameters, IReadOnlyList<UIDynamicParameterScope> scopes, out object? value)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(scopes);

        value = null;

        return RecursivePathTemplate.TryParse(template, out RecursivePathTemplate? parsed) && TryResolve(parsed, parameters, scopes, out value);
    }

    /// <summary>The walk itself, over the template parsed once.</summary>
    private bool TryResolve(RecursivePathTemplate template, CompiledUIBindingParameter[] parameters, IReadOnlyList<UIDynamicParameterScope> scopes, out object? value)
    {
        value = null;
        var current = Item;

        // The item itself, whatever parameters come with it, as the page reads an empty template.
        if (template.Parts.Length == 0)
        {
            value = current;
            return true;
        }

        var parameterIndex = 0;

        // A failed property read is soft: a Dynamic parameter discards `current`, so only a path that ends still
        // invalid, or a Fixed parameter with nothing to resolve against, is a real failure.
        var currentValid = true;

        foreach (RecursivePathTemplatePart part in template.Parts)
        {
            if (part.IsParameter)
            {
                parameterIndex = SkipScopeParameters(parameters, parameterIndex);

                if (parameterIndex >= parameters.Length)
                    return false;

                CompiledUIBindingParameter parameter = parameters[parameterIndex++];

                if (parameter.Kind == CompiledUIBindingParameterKind.Dynamic)
                {
                    if (!TryResolveDynamicParameter(current, parameter, scopes, out current))
                        return false;

                    currentValid = true;
                }
                else
                {
                    if (!currentValid || !TryReadCollectionItem(current, parameter.Value, out current))
                        return false;
                }

                continue;
            }

            if (currentValid)
            {
                if (TryReadProperty(current, part.Segment.Property, out var read))
                    current = read;
                else
                    currentValid = false;
            }
        }

        if (SkipScopeParameters(parameters, parameterIndex) != parameters.Length || !currentValid)
            return false;

        value = current;
        return true;
    }

    /// <summary>Walks past the scope parameters, which index nothing and so own no "[]" in the template.</summary>
    private static int SkipScopeParameters(CompiledUIBindingParameter[] parameters, int index)
    {
        while (index < parameters.Length && parameters[index].Kind == CompiledUIBindingParameterKind.Scope)
            index++;

        return index;
    }

    private static bool TryResolveDynamicParameter(object? current, CompiledUIBindingParameter parameter, IReadOnlyList<UIDynamicParameterScope> scopes, out object? value)
    {
        value = null;

        if (parameter.ComponentId is not { IsEmpty: false } componentId)
            return false;

        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            UIDynamicParameterScope scope = scopes[i];

            if (!scope.ComponentId.Equals(componentId))
                continue;

            if (scope.Item is not null)
            {
                value = scope.Item;
                return true;
            }

            if (scope.Key is not null && TryReadCollectionItem(current, scope.Key, out value))
                return true;

            value = scope.Item;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to read one entry of a collection: by index from a list, by key from a dictionary or by item id from a sequence.
    /// </summary>
    public static bool TryReadCollectionItem(object? source, object? parameter, out object? value)
    {
        value = null;

        if (source is null || parameter is null)
            return false;

        if (parameter is int index)
        {
            if (source is IList list)
            {
                if ((uint)index >= (uint)list.Count)
                    return false;

                value = list[index];
                return true;
            }

            if (source is IReadOnlyList<object?> readOnlyList)
            {
                if ((uint)index >= (uint)readOnlyList.Count)
                    return false;

                value = readOnlyList[index];
                return true;
            }

            if (index < 0)
                return false;

            if (IndexedListReaderCache.GetOrAdd(source.GetType(), BuildIndexedListReader) is { } listReader)
            {
                (var found, value) = listReader(source, index);
                return found;
            }

            if (source is IEnumerable sequence and not string and not IDictionary)
            {
                var current = 0;

                foreach (var element in sequence)
                {
                    if (current == index)
                    {
                        value = element;
                        return true;
                    }

                    current++;
                }
            }

            return false;
        }

        if (parameter is string key)
        {
            if (source is IReadOnlyDictionary<string, object?> readOnlyDictionary)
                return readOnlyDictionary.TryGetValue(key, out value);

            if (source is IDictionary<string, object?> dictionary)
                return dictionary.TryGetValue(key, out value);

            if (StringDictionaryReaderCache.GetOrAdd(source.GetType(), BuildStringDictionaryReader) is { } dictReader)
            {
                (var found, value) = dictReader(source, key);
                return found;
            }

            if (source is IDictionary nonGenericDictionary)
            {
                if (!nonGenericDictionary.Contains(key))
                    return false;

                value = nonGenericDictionary[key];
                return true;
            }

            if (source is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable)
                {
                    // By id, typed member or dictionary entry alike: the client reads the wire form and knows no interface.
                    if (item is IBindableItem bindableItem && string.Equals(bindableItem.Id, key, StringComparison.Ordinal))
                    {
                        value = item;
                        return true;
                    }

                    if (item is not IBindableItem &&
                        TryReadProperty(item, nameof(IBindableItem.Id), out var id) &&
                        id is string itemId &&
                        string.Equals(itemId, key, StringComparison.Ordinal))
                    {
                        value = item;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static Func<object, string, (bool Found, object? Value)>? BuildStringDictionaryReader(Type sourceType)
    {
        foreach (Type contract in sourceType.GetInterfaces())
        {
            if (!contract.IsGenericType)
                continue;

            Type generic = contract.GetGenericTypeDefinition();

            if ((generic != typeof(IReadOnlyDictionary<,>) && generic != typeof(IDictionary<,>)) || contract.GetGenericArguments()[0] != typeof(string))
                continue;

            Type valueType = contract.GetGenericArguments()[1];
            MethodInfo? tryGetValue = contract.GetMethod("TryGetValue", [typeof(string), valueType.MakeByRefType()]);

            if (tryGetValue is null)
                continue;

            ParameterExpression sourceParam = Expression.Parameter(typeof(object), "source");
            ParameterExpression keyParam = Expression.Parameter(typeof(string), "key");
            ParameterExpression outValue = Expression.Variable(valueType, "foundValue");
            ParameterExpression foundFlag = Expression.Variable(typeof(bool), "found");
            ConstructorInfo tupleCtor = typeof((bool, object?)).GetConstructor([typeof(bool), typeof(object)])!;

            BlockExpression body = Expression.Block(
                [outValue, foundFlag],
                Expression.Assign(foundFlag, Expression.Call(Expression.Convert(sourceParam, contract), tryGetValue, keyParam, outValue)),
                Expression.New(
                    tupleCtor,
                    foundFlag,
                    Expression.Condition(foundFlag, Expression.Convert(outValue, typeof(object)), Expression.Constant(null, typeof(object)))
                )
            );

            return Expression.Lambda<Func<object, string, (bool Found, object? Value)>>(body, sourceParam, keyParam).Compile();
        }

        return null;
    }

    private static Func<object, int, (bool Found, object? Value)>? BuildIndexedListReader(Type sourceType)
    {
        foreach (Type contract in sourceType.GetInterfaces())
        {
            if (!contract.IsGenericType || contract.GetGenericTypeDefinition() != typeof(IReadOnlyList<>))
                continue;

            PropertyInfo? countProp = typeof(IReadOnlyCollection<>).MakeGenericType(contract.GetGenericArguments()[0]).GetProperty(nameof(IReadOnlyCollection<>.Count));
            PropertyInfo? indexer = contract.GetProperty("Item", [typeof(int)]);

            if (countProp?.GetMethod is null || indexer?.GetMethod is null)
                continue;

            ParameterExpression sourceParam = Expression.Parameter(typeof(object), "source");
            ParameterExpression indexParam = Expression.Parameter(typeof(int), "index");
            ParameterExpression typedSource = Expression.Variable(contract, "typed");
            ParameterExpression inRange = Expression.Variable(typeof(bool), "inRange");
            ConstructorInfo tupleCtor = typeof((bool, object?)).GetConstructor([typeof(bool), typeof(object)])!;

            BlockExpression body = Expression.Block(
                [typedSource, inRange],
                Expression.Assign(typedSource, Expression.Convert(sourceParam, contract)),
                Expression.Assign(
                    inRange,
                    Expression.AndAlso(
                        Expression.GreaterThanOrEqual(indexParam, Expression.Constant(0)),
                        Expression.LessThan(indexParam, Expression.Property(typedSource, countProp))
                    )
                ),
                Expression.New(
                    tupleCtor,
                    inRange,
                    Expression.Condition(inRange, Expression.Convert(Expression.Call(typedSource, indexer.GetMethod, indexParam), typeof(object)), Expression.Constant(null, typeof(object)))
                )
            );

            return Expression.Lambda<Func<object, int, (bool Found, object? Value)>>(body, sourceParam, indexParam).Compile();
        }

        return null;
    }

    /// <summary>
    /// Attempts to read a dotted property path (<c>Customer.Address.City</c>) of any object, a step at a time as
    /// <see cref="TryReadProperty(object?, string, out object?)"/> reads one; false where a step cannot be read or is empty.
    /// </summary>
    public static bool TryReadPath(object? item, string path, out object? value)
    {
        ArgumentNullException.ThrowIfNull(path);

        value = item;

        // A lone "." is the item itself, as a template's is.
        if (path == ".")
            return TryReadProperty(item, path, out value);

        var start = 0;

        while (true)
        {
            var dot = path.IndexOf('.', start, StringComparison.Ordinal);
            var end = dot < 0 ? path.Length : dot;

            if (path.AsSpan(start, end - start).IsWhiteSpace() || !TryReadProperty(value, start == 0 && dot < 0 ? path : path[start..end], out value))
            {
                value = null;
                return false;
            }

            if (dot < 0)
                return true;

            start = dot + 1;
        }
    }

    /// <summary>
    /// Attempts to read a property of the item by name.
    /// </summary>
    public bool TryReadProperty(string propertyName, out object? value)
        => TryReadProperty(Item, propertyName, out value);

    /// <summary>
    /// Attempts to read a property of any object by name: a dictionary entry, else a public instance property.
    /// </summary>
    /// <remarks>
    /// A dictionary is a record as the wire carries one, which leaves a null out: a key it does not hold reads as null, as the page
    /// reads it. An object's type says what it has, so a property the type lacks is not read.
    /// </remarks>
    public static bool TryReadProperty(object? item, string propertyName, out object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

        value = null;

        if (item is null)
            return false;

        if (propertyName == ".")
        {
            value = item;
            return true;
        }

        if (item is IReadOnlyDictionary<string, object?> or IDictionary<string, object?>)
        {
            _ = TryReadDictionary(item, propertyName, out value);
            return true;
        }

        if (ResolveCachedProperty(item.GetType(), propertyName) is not { } cached)
            return false;

        // A text property's whole value as the page is handed it: an author's text as its plain string, as its JSON carries it.
        value = UIPhrase.AsValue(cached.Getter(item));
        return true;
    }

    /// <summary>
    /// Reads a property out of a dictionary item by exact, then camelCase, then case-insensitive key, whichever of the two dictionary
    /// interfaces it wears — an <c>ExpandoObject</c> wears only the mutable one.
    /// </summary>
    private static bool TryReadDictionary(object item, string propertyName, out object? value)
    {
        if (TryGetEntry(item, propertyName, out value))
            return true;

        if (TryGetEntry(item, ToCamelCase(propertyName), out value))
            return true;

        foreach (KeyValuePair<string, object?> entry in (IEnumerable<KeyValuePair<string, object?>>)item)
        {
            if (string.Equals(entry.Key, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool TryGetEntry(object item, string key, out object? value)
        => item is IReadOnlyDictionary<string, object?> readOnlyDictionary
            ? readOnlyDictionary.TryGetValue(key, out value)
            : ((IDictionary<string, object?>)item).TryGetValue(key, out value);

    private static string ToCamelCase(string value)
    {
        if (value.Length == 0 || !char.IsUpper(value[0]))
            return value;

        return string.Concat(char.ToLowerInvariant(value[0]).ToString(), value.AsSpan(1));
    }

    /// <summary>Resolves the public instance property named <paramref name="propertyName"/> on <paramref name="type"/>, cached per type and name.</summary>
    public static PropertyInfo? ResolveProperty(Type type, string propertyName)
        => ResolveCachedProperty(type, propertyName)?.Property;

    private static CachedProperty? ResolveCachedProperty(Type type, string propertyName)
        => PropertyCache.GetOrAdd((type, propertyName), static key => FindProperty(key.Type, key.Name) is { } property ? new CachedProperty(property, CreateGetter(property)) : null);

    private static Func<object, object?> CreateGetter(PropertyInfo property)
    {
        if (property.DeclaringType is { ContainsGenericParameters: false } declaringType && property.GetMethod is { IsStatic: false })
        {
            ParameterExpression target = Expression.Parameter(typeof(object), "target");
            Expression instance = declaringType.IsValueType
                ? Expression.Unbox(target, declaringType)
                : Expression.Convert(target, declaringType);
            UnaryExpression body = Expression.Convert(Expression.Property(instance, property), typeof(object));

            return Expression.Lambda<Func<object, object?>>(body, target).Compile();
        }

        return property.GetValue;
    }

    /// <summary>
    /// The public instance property of that name: the exact name first, else the one name it matches ignoring case — none where two
    /// differ only in case. A property a derived type hides with <c>new</c> is the derived one; an indexer is no property here.
    /// </summary>
    public static PropertyInfo? FindProperty(Type type, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        PropertyInfo? exact = null;
        PropertyInfo? folded = null;
        var foldedTwice = false;

        // Walked rather than asked of GetProperty, which throws on a hidden property and on two names differing only in case.
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length > 0)
                continue;

            if (string.Equals(property.Name, propertyName, StringComparison.Ordinal))
            {
                exact = MoreDerived(exact, property);
            }
            else if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                foldedTwice |= folded is not null && !string.Equals(folded.Name, property.Name, StringComparison.Ordinal);
                folded = MoreDerived(folded, property);
            }
        }

        return exact ?? (foldedTwice ? null : folded);
    }

    /// <summary>Of two properties of one name, the one the more derived type declares.</summary>
    private static PropertyInfo MoreDerived(PropertyInfo? current, PropertyInfo candidate)
        => current?.DeclaringType is { } declaring && candidate.DeclaringType is { } other && declaring.IsSubclassOf(other) ? current : candidate;

    /// <inheritdoc />
    public bool Equals(ItemContext other)
        => Equals(Item, other.Item);

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is ItemContext other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => Item?.GetHashCode() ?? 0;

    /// <summary>Determines whether two <see cref="ItemContext"/> values hold equal items.</summary>
    public static bool operator ==(ItemContext left, ItemContext right)
        => left.Equals(right);

    /// <summary>Determines whether two <see cref="ItemContext"/> values hold unequal items.</summary>
    public static bool operator !=(ItemContext left, ItemContext right)
        => !left.Equals(right);
}
