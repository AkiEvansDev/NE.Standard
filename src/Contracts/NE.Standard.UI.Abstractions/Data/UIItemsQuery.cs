using System;
using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;

namespace NE.Standard.UI.Abstractions.Data;

/// <summary>
/// One resolved filter term: an item property compared against a value the UI already worked out.
/// </summary>
public readonly record struct UIItemFilterTerm
{
    /// <summary>
    /// Creates a filter term.
    /// </summary>
    // Named for the serializer: a struct has a parameterless constructor too, and the wire's query is rebuilt through this one.
    [JsonConstructor]
    public UIItemFilterTerm(string itemProperty, UIComparisonOperator @operator, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemProperty);

        ItemProperty = itemProperty;
        Operator = @operator;
        Value = value;
    }

    /// <summary>
    /// Gets the item property the term applies to.
    /// </summary>
    public string ItemProperty { get; }

    /// <summary>
    /// Gets the comparison operator.
    /// </summary>
    public UIComparisonOperator Operator { get; }

    /// <summary>
    /// Gets the value compared against the item property.
    /// </summary>
    public object? Value { get; }

    /// <inheritdoc />
    public bool Equals(UIItemFilterTerm other)
        => string.Equals(ItemProperty, other.ItemProperty, StringComparison.Ordinal)
            && Operator == other.Operator
            && FilterValuesEqual(Value, other.Value);

    private const int JsonObjectHashSeed = 0x5F3759DF;

    private static bool FilterValuesEqual(object? left, object? right)
    {
        if (TryUnwrapScalarJson(left, out var leftScalar))
            left = leftScalar;

        if (TryUnwrapScalarJson(right, out var rightScalar))
            right = rightScalar;

        if (left is JsonElement { ValueKind: JsonValueKind.Array } leftJsonArray)
        {
            return right switch
            {
                JsonElement { ValueKind: JsonValueKind.Array } rightJsonArray => JsonArraysEqual(leftJsonArray, rightJsonArray),
                IList rightListForJson and not IDictionary => JsonArrayEqualsList(leftJsonArray, rightListForJson),
                _ => false
            };
        }

        if (right is JsonElement { ValueKind: JsonValueKind.Array } rightJsonArrayOnly)
            return left is IList leftListForJson and not IDictionary && JsonArrayEqualsList(rightJsonArrayOnly, leftListForJson);

        if (left is JsonElement { ValueKind: JsonValueKind.Object } leftJsonObject)
            return right is JsonElement { ValueKind: JsonValueKind.Object } rightJsonObject && JsonObjectsEqual(leftJsonObject, rightJsonObject);

        if (right is JsonElement { ValueKind: JsonValueKind.Object })
            return false;

        if (Equals(left, right))
            return true;

        if (left is null || right is null)
            return false;

        if (left is IList leftList and not IDictionary && right is IList rightList and not IDictionary)
        {
            if (leftList.Count != rightList.Count)
                return false;

            for (var i = 0; i < leftList.Count; i++)
            {
                if (!FilterValuesEqual(leftList[i], rightList[i]))
                    return false;
            }

            return true;
        }

        if (TryReadExactDecimal(left, out var leftDecimal) && TryReadExactDecimal(right, out var rightDecimal))
            return leftDecimal == rightDecimal;

        if (TryReadFloatingDouble(left, out var leftDouble) && TryReadFloatingDouble(right, out var rightDouble))
            return leftDouble.Equals(rightDouble);

        if (TryReadExactDecimal(left, out leftDecimal) && TryReadFloatingDouble(right, out rightDouble))
            return AreExactAndFloatingEqual(leftDecimal, rightDouble);

        if (TryReadFloatingDouble(left, out leftDouble) && TryReadExactDecimal(right, out rightDecimal))
            return AreExactAndFloatingEqual(rightDecimal, leftDouble);

        return false;
    }

    private static bool TryUnwrapScalarJson(object? value, out object? unwrapped)
    {
        if (value is not JsonElement element)
        {
            unwrapped = value;
            return true;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                unwrapped = null;
                return true;
            case JsonValueKind.True:
                unwrapped = true;
                return true;
            case JsonValueKind.False:
                unwrapped = false;
                return true;
            case JsonValueKind.String:
                unwrapped = element.GetString();
                return true;
            case JsonValueKind.Number:
                if (element.TryGetInt64(out var int64))
                    unwrapped = int64;
                else if (element.TryGetUInt64(out var uint64))
                    unwrapped = uint64;
                else if (element.TryGetDecimal(out var exact))
                    unwrapped = exact;
                else
                    unwrapped = element.GetDouble();

                return true;
            case JsonValueKind.Array:
            case JsonValueKind.Object:
            default:
                unwrapped = null;
                return false;
        }
    }

    private static bool JsonArraysEqual(JsonElement left, JsonElement right)
    {
        if (left.GetArrayLength() != right.GetArrayLength())
            return false;

        JsonElement.ArrayEnumerator leftEnumerator = left.EnumerateArray();
        JsonElement.ArrayEnumerator rightEnumerator = right.EnumerateArray();

        while (leftEnumerator.MoveNext() && rightEnumerator.MoveNext())
        {
            if (!FilterValuesEqual(leftEnumerator.Current, rightEnumerator.Current))
                return false;
        }

        return true;
    }

    private static bool JsonArrayEqualsList(JsonElement jsonArray, IList list)
    {
        if (jsonArray.GetArrayLength() != list.Count)
            return false;

        var index = 0;

        foreach (JsonElement child in jsonArray.EnumerateArray())
        {
            if (!FilterValuesEqual(child, list[index++]))
                return false;
        }

        return true;
    }

    private static bool JsonObjectsEqual(JsonElement left, JsonElement right)
    {
        var leftCount = 0;

        foreach (JsonProperty property in left.EnumerateObject())
        {
            leftCount++;

            if (!right.TryGetProperty(property.Name, out JsonElement rightValue) || !FilterValuesEqual(property.Value, rightValue))
                return false;
        }

        var rightCount = 0;

        foreach (JsonProperty _ in right.EnumerateObject())
            rightCount++;

        return leftCount == rightCount;
    }

    private static bool TryReadExactDecimal(object value, out decimal number)
    {
        switch (value)
        {
            case byte v:
                number = v;
                return true;
            case sbyte v:
                number = v;
                return true;
            case short v:
                number = v;
                return true;
            case ushort v:
                number = v;
                return true;
            case int v:
                number = v;
                return true;
            case uint v:
                number = v;
                return true;
            case long v:
                number = v;
                return true;
            case ulong v:
                number = v;
                return true;
            case decimal v:
                number = v;
                return true;
            default:
                number = default;
                return false;
        }
    }

    private static bool TryReadFloatingDouble(object value, out double number)
    {
        switch (value)
        {
            case float v:
                number = v;
                return true;
            case double v:
                number = v;
                return true;
            default:
                number = default;
                return false;
        }
    }

    private static bool AreExactAndFloatingEqual(decimal exact, double floating)
    {
        if (!double.IsFinite(floating))
            return false;

        try
        {
            return (decimal)floating == exact && (double)exact == floating;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(ItemProperty ?? string.Empty, StringComparer.Ordinal);
        hash.Add(Operator);
        AddValueHash(ref hash, Value);
        return hash.ToHashCode();
    }

    private static void AddValueHash(ref HashCode hash, object? value)
    {
        if (value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                hash.Add(element.GetArrayLength());

                foreach (JsonElement child in element.EnumerateArray())
                    AddValueHash(ref hash, child);

                return;
            }

            if (element.ValueKind == JsonValueKind.Object)
            {
                var count = 0;
                var combined = 0;

                foreach (JsonProperty property in element.EnumerateObject())
                {
                    count++;
                    HashCode entry = new();
                    entry.Add(property.Name, StringComparer.Ordinal);
                    AddValueHash(ref entry, property.Value);
                    combined = unchecked(combined + entry.ToHashCode());
                }

                hash.Add(JsonObjectHashSeed);
                hash.Add(count);
                hash.Add(combined);
                return;
            }

            _ = TryUnwrapScalarJson(element, out value);
        }

        if (value is null)
        {
            hash.Add(0);
            return;
        }

        if (value is IList list and not IDictionary)
        {
            hash.Add(list.Count);

            for (var i = 0; i < list.Count; i++)
                AddValueHash(ref hash, list[i]);

            return;
        }

        if (TryReadExactDecimal(value, out var exact))
        {
            var asDouble = (double)exact;

            if (AreExactAndFloatingEqual(exact, asDouble))
                hash.Add(asDouble == 0d ? 0d : asDouble);
            else
                hash.Add(exact);

            return;
        }

        if (TryReadFloatingDouble(value, out var floating))
        {
            hash.Add(floating == 0d ? 0d : floating);
            return;
        }

        hash.Add(value);
    }
}

/// <summary>
/// One resolved sort term.
/// </summary>
public readonly record struct UIItemSortTerm
{
    /// <summary>
    /// Creates a sort term.
    /// </summary>
    [JsonConstructor]
    public UIItemSortTerm(string itemProperty, UIItemsSortDirection direction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemProperty);

        ItemProperty = itemProperty;
        Direction = direction;
    }

    /// <summary>
    /// Gets the item property to sort by.
    /// </summary>
    public string ItemProperty { get; }

    /// <summary>
    /// Gets the sort direction.
    /// </summary>
    public UIItemsSortDirection Direction { get; }
}

/// <summary>
/// The filtering, free-text search and ordering a window request carries, resolved down to plain terms.
/// </summary>
public sealed class UIItemsQuery : IEquatable<UIItemsQuery>
{
    /// <summary>
    /// Gets a query with no terms.
    /// </summary>
    public static UIItemsQuery Empty { get; } = new([], []);

    /// <summary>
    /// Creates a query from filter terms, sort terms and an optional free-text search.
    /// </summary>
    [JsonConstructor]
    public UIItemsQuery(UIItemFilterTerm[] filters, UIItemSortTerm[] sorts, string? search = null)
    {
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(sorts);

        Filters = filters;
        Sorts = sorts;
        Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
    }

    /// <summary>
    /// Gets the filter terms, all of which the source must satisfy together.
    /// </summary>
    public UIItemFilterTerm[] Filters { get; }

    /// <summary>
    /// Gets the sort terms, in the order they are applied.
    /// </summary>
    public UIItemSortTerm[] Sorts { get; }

    /// <summary>
    /// Gets the viewer's free-text search across the row's columns; <see langword="null"/> when empty.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Search { get; }

    /// <summary>
    /// Gets whether the query asks for nothing in particular.
    /// </summary>
    /// <remarks>Computed, so it stays off the wire.</remarks>
    [JsonIgnore]
    public bool IsEmpty => Filters.Length == 0 && Sorts.Length == 0 && Search is null;

    /// <inheritdoc />
    public bool Equals(UIItemsQuery? other)
    {
        if (ReferenceEquals(this, other))
            return true;

        if (other is null
            || !string.Equals(Search, other.Search, StringComparison.Ordinal)
            || Filters.Length != other.Filters.Length
            || Sorts.Length != other.Sorts.Length)
        {
            return false;
        }

        return Filters.AsSpan().SequenceEqual(other.Filters) && Sorts.AsSpan().SequenceEqual(other.Sorts);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is UIItemsQuery other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Search, StringComparer.Ordinal);
        hash.Add(Filters.Length);

        for (var i = 0; i < Filters.Length; i++)
            hash.Add(Filters[i]);

        hash.Add(Sorts.Length);

        for (var i = 0; i < Sorts.Length; i++)
            hash.Add(Sorts[i]);

        return hash.ToHashCode();
    }
}
