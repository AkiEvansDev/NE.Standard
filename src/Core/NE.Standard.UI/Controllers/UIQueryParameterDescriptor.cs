using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Controllers;

namespace NE.Standard.UI.Controllers;

/// <summary>
/// Metadata and value marshaling for one <see cref="UIQueryParameterAttribute"/> property on a controller type.
/// </summary>
internal sealed class UIQueryParameterDescriptor
{
    private static readonly ConcurrentDictionary<Type, UIQueryParameterDescriptor[]> Cache = new();

    private readonly PropertyInfo _property;
    private readonly bool _isString;
    private readonly bool _isStringList;

    private UIQueryParameterDescriptor(PropertyInfo property, string key, bool isString, bool isStringList)
    {
        _property = property;
        Key = key;
        PropertyName = property.Name;
        PropertyType = property.PropertyType;
        _isString = isString;
        _isStringList = isStringList;
    }

    public string Key { get; }

    public string PropertyName { get; }

    public Type PropertyType { get; }

    public static UIQueryParameterDescriptor[] ForController(Type? controllerType)
        => controllerType is null ? [] : Cache.GetOrAdd(controllerType, Discover);

    private static UIQueryParameterDescriptor[] Discover(Type controllerType)
    {
        List<UIQueryParameterDescriptor>? found = null;
        Dictionary<string, string>? seenPropertiesByKey = null;
        HashSet<string>? visitedPropertyNames = null;
        var requiresRecursiveMember = typeof(UIControllerBase).IsAssignableFrom(controllerType);

        for (Type? current = controllerType; current is not null && current != typeof(object); current = current.BaseType)
        {
            PropertyInfo[] properties = current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            for (var i = 0; i < properties.Length; i++)
            {
                PropertyInfo property = properties[i];

                if (!(visitedPropertyNames ??= [with(StringComparer.Ordinal)]).Add(property.Name))
                    continue;

                UIQueryParameterAttribute? attribute = property.GetCustomAttribute<UIQueryParameterAttribute>(inherit: true);

                if (attribute is null)
                    continue;

                ValidateProperty(controllerType, property, requiresRecursiveMember, out var isString, out var isStringList);

                var key = attribute.Name is { } explicitName
                    ? explicitName.Trim()
                    : JsonNamingPolicy.CamelCase.ConvertName(property.Name);

                if (string.IsNullOrWhiteSpace(key))
                    throw new InvalidOperationException($"Property '{controllerType.Name}.{property.Name}' declares a blank query parameter key.");

                seenPropertiesByKey ??= [with(StringComparer.Ordinal)];

                if (!seenPropertiesByKey.TryAdd(key, property.Name))
                    throw new InvalidOperationException($"Controller '{controllerType.Name}' binds query parameter '{key}' on both '{seenPropertiesByKey[key]}' and '{property.Name}'; each [UIQueryParameter] key must be unique.");

                (found ??= []).Add(new UIQueryParameterDescriptor(property, key, isString, isStringList));
            }
        }

        return found is null ? [] : [.. found];
    }

    private static void ValidateProperty(Type controllerType, PropertyInfo property, bool requiresRecursiveMember, out bool isString, out bool isStringList)
    {
        if (property.GetIndexParameters().Length > 0 || !property.CanRead || property.SetMethod is null || IsInitOnly(property.SetMethod))
            throw new InvalidOperationException($"Property '{controllerType.Name}.{property.Name}' carries [UIQueryParameter] and must have both a getter and a non-init setter.");

        if (requiresRecursiveMember && property.GetCustomAttribute<RecursiveMemberAttribute>(inherit: true) is not { Generate: true })
            throw new InvalidOperationException($"Property '{controllerType.Name}.{property.Name}' carries [UIQueryParameter] without [RecursiveMember]; mark it [RecursiveMember] partial so changes update the page's address.");

        Type type = property.PropertyType;
        Type underlying = Nullable.GetUnderlyingType(type) ?? type;

        isString = underlying == typeof(string);
        isStringList = type == typeof(string[]) || type == typeof(IReadOnlyList<string>);

        if (!isString && !isStringList && !IsSupportedScalarType(underlying))
            throw new InvalidOperationException($"Property '{controllerType.Name}.{property.Name}' has unsupported [UIQueryParameter] type '{type.Name}'; use string, string[], IReadOnlyList<string>, bool, numbers, enums, Guid, TimeSpan, DateOnly, TimeOnly, DateTime or DateTimeOffset.");
    }

    private static bool IsInitOnly(MethodInfo setter)
    {
        Type[] modifiers = setter.ReturnParameter.GetRequiredCustomModifiers();

        for (var i = 0; i < modifiers.Length; i++)
        {
            if (string.Equals(modifiers[i].FullName, "System.Runtime.CompilerServices.IsExternalInit", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsSupportedScalarType(Type type)
        => type.IsEnum
            || type == typeof(bool)
            || type == typeof(byte)
            || type == typeof(sbyte)
            || type == typeof(short)
            || type == typeof(ushort)
            || type == typeof(int)
            || type == typeof(uint)
            || type == typeof(long)
            || type == typeof(ulong)
            || type == typeof(float)
            || type == typeof(double)
            || type == typeof(decimal)
            || type == typeof(Guid)
            || type == typeof(TimeSpan)
            || type == typeof(DateOnly)
            || type == typeof(TimeOnly)
            || type == typeof(DateTime)
            || type == typeof(DateTimeOffset);

    public object? Read(IUIController controller)
        => _property.GetValue(controller);

    public void Write(IUIController controller, object? value)
        => _property.SetValue(controller, value);

    public object? ResolveFromNavigation(IReadOnlyDictionary<string, object?>? parameters, object? defaultValue)
    {
        if (parameters is null || !parameters.TryGetValue(Key, out var raw) || raw is null)
            return CloneDefault(defaultValue);

        if (_isString)
            return ExtractScalarString(raw) ?? CloneDefault(defaultValue);

        if (_isStringList)
            return CoerceStringList(raw, out var values) ? values : CloneDefault(defaultValue);

        var candidate = UnwrapFirstScalar(raw);

        if (candidate is null or string { Length: 0 })
            return CloneDefault(defaultValue);

        return RecursiveValueCoercion.TryCoerce(candidate, PropertyType, out var coerced)
            ? coerced
            : CloneDefault(defaultValue);
    }

    private static object? CloneDefault(object? defaultValue)
        => defaultValue is string[] array ? (string[])array.Clone() : defaultValue;

    private static object? UnwrapFirstScalar(object raw)
        => raw switch
        {
            string text => text,
            string[] strings => strings.Length == 0 ? null : strings[0],
            IReadOnlyList<string> strings => strings.Count == 0 ? null : strings[0],
            IReadOnlyList<object?> list => list.Count == 0 ? null : list[0],
            Array array => array.Length == 0 ? null : array.GetValue(0),
            _ => raw
        };

    private static string? ExtractScalarString(object raw)
    {
        var scalar = UnwrapFirstScalar(raw);

        return scalar switch
        {
            null => null,
            string text => text,
            _ => FormatScalar(scalar)
        };
    }

    private static bool CoerceStringList(object raw, out string[]? values)
    {
        if (raw is string single)
        {
            values = single.Length == 0 ? [] : [single];
            return true;
        }

        if (raw is string[] strings)
        {
            values = [.. strings];
            return true;
        }

        if (RecursiveValueCoercion.TryCoerce(raw, typeof(string[]), out var coerced) && coerced is string[] typed)
        {
            values = typed;
            return true;
        }

        values = null;
        return false;
    }

    /// <summary>
    /// Formats <paramref name="current"/> for the page's query string, or <see langword="null"/> when it matches <paramref name="defaultValue"/> so default state leaves the address clean.
    /// </summary>
    public object? FormatForQuery(object? current, object? defaultValue)
    {
        if (_isString)
        {
            var currentText = current as string;
            var defaultText = defaultValue as string;

            if (string.IsNullOrEmpty(currentText) && string.IsNullOrEmpty(defaultText))
                return null;

            return string.Equals(currentText, defaultText, StringComparison.Ordinal) ? null : currentText;
        }

        if (_isStringList)
        {
            var currentItems = ReadItems(current);
            var defaultItems = ReadItems(defaultValue);

            if (StringSequenceEquals(currentItems, defaultItems))
                return null;

            return currentItems.Length == 0 ? null : currentItems;
        }

        if (Equals(current, defaultValue) || current is null)
            return null;

        return FormatScalar(current);
    }

    private static string[] ReadItems(object? source)
    {
        if (source is null)
            return [];

        if (source is string[] array)
            return array;

        if (source is IReadOnlyList<string> list)
        {
            if (list.Count == 0)
                return [];

            var copy = new string[list.Count];

            for (var i = 0; i < copy.Length; i++)
                copy[i] = list[i];

            return copy;
        }

        if (source is IEnumerable enumerable and not string)
        {
            List<string> items = [];

            foreach (var entry in enumerable)
            {
                if (entry is not null)
                    items.Add(FormatScalar(entry));
            }

            return [.. items];
        }

        return [];
    }

    private static bool StringSequenceEquals(string[] left, string[] right)
    {
        if (left.Length != right.Length)
            return false;

        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static string FormatScalar(object value)
        => value switch
        {
            string text => text,
            bool flag => flag ? "true" : "false",
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly time => time.Second == 0 && time.Millisecond == 0 && time.Microsecond == 0
                ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
                : time.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
            DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
            DateTimeOffset offset => offset.ToString("O", CultureInfo.InvariantCulture),
            Enum enumValue => enumValue.ToString(),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };

    public static bool QueryEntriesEqual(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left is null || right is null)
            return false;

        if (left is string leftText && right is string rightText)
            return string.Equals(leftText, rightText, StringComparison.Ordinal);

        if (left is string[] leftItems && right is string[] rightItems)
            return StringSequenceEquals(leftItems, rightItems);

        return Equals(left, right);
    }
}
