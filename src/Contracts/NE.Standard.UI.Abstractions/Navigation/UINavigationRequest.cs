using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using NE.Standard.UI.Abstractions.Recursive;

namespace NE.Standard.UI.Abstractions.Navigation;

/// <summary>
/// Represents a request to navigate to a UI route.
/// </summary>
public sealed class UINavigationRequest
{
    /// <summary>
    /// Gets the requested route.
    /// </summary>
    public required string Route { get; init; }

    /// <summary>
    /// Gets route parameters supplied with the navigation request.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Parameters { get; init; }

    /// <summary>
    /// Attempts to read a parameter as a string: its own value (the first when repeated), or, for any other primitive, its invariant text.
    /// </summary>
    public bool TryGetParameter(string name, [NotNullWhen(true)] out string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        value = null;

        if (Parameters is null || !Parameters.TryGetValue(name, out var raw) || !TryUnwrapScalar(raw, out var scalar))
            return false;

        value = scalar as string ?? Convert.ToString(scalar, CultureInfo.InvariantCulture);

        return value is not null;
    }

    /// <summary>
    /// Attempts to read a parameter and coerce it into <typeparamref name="T"/> — one of the primitives
    /// <see cref="RecursiveValueCoercion"/> knows; as a string, it reads as the untyped overload does.
    /// </summary>
    public bool TryGetParameter<T>(string name, out T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        value = default!;

        // The coercion turns nothing into text on purpose, for bound text properties; a route's "id" = 5 is still the text "5".
        if (typeof(T) == typeof(string))
        {
            if (!TryGetParameter(name, out var text))
                return false;

            value = (T)(object)text;
            return true;
        }

        if (Parameters is null || !Parameters.TryGetValue(name, out var raw) || raw is null)
            return false;

        if (typeof(T) == typeof(string[]) || typeof(T) == typeof(IReadOnlyList<string>))
        {
            if (raw is string single)
            {
                string[] items = single.Length == 0 ? [] : [single];
                value = (T)(object)items;
                return true;
            }

            return RecursiveValueCoercion.TryCoerce(raw, out value);
        }

        return TryUnwrapScalar(raw, out var scalar)
            && RecursiveValueCoercion.TryCoerce(scalar, out value);
    }

    private static bool TryUnwrapScalar(object? raw, [NotNullWhen(true)] out object? scalar)
    {
        scalar = raw switch
        {
            null => null,
            string text => text,
            string[] strings => strings.Length == 0 ? null : strings[0],
            IReadOnlyList<string> strings => strings.Count == 0 ? null : strings[0],
            IReadOnlyList<object?> list => list.Count == 0 ? null : list[0],
            Array array => array.Length == 0 ? null : array.GetValue(0),
            _ => raw
        };

        return scalar is not null;
    }

    /// <summary>
    /// Validates the navigation request.
    /// </summary>
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Route);

        if (Parameters is null)
            return;

        foreach (KeyValuePair<string, object?> parameter in Parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(parameter.Key);

            if (parameter.Value is RecursiveValuePastLimits)
                throw new ArgumentException($"Navigation parameter '{parameter.Key}' exceeds the configured value limits.", nameof(Parameters));
        }
    }
}
