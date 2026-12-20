using System;
using System.Collections;
using System.Globalization;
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

    private static bool FilterValuesEqual(object? left, object? right)
    {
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

        if (IsNumeric(left) && IsNumeric(right))
        {
            var leftNumber = Convert.ToDouble(left, CultureInfo.InvariantCulture);
            var rightNumber = Convert.ToDouble(right, CultureInfo.InvariantCulture);

            return leftNumber.Equals(rightNumber);
        }

        return false;
    }

    private static bool IsNumeric(object value)
        => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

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

        if (IsNumeric(value))
        {
            hash.Add(Convert.ToDouble(value, CultureInfo.InvariantCulture));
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
