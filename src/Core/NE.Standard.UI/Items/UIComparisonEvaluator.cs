using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Text;

namespace NE.Standard.UI.Items;

/// <summary>Applies a <see cref="UIComparisonOperator"/> to a pair of values.</summary>
/// <remarks>
/// Follows JavaScript's comparison rules, not .NET's, since that's what the rules already mean on the web: text unless the
/// operator is numeric, <see langword="null"/> as an empty string.
/// </remarks>
public static class UIComparisonEvaluator
{
    // A pattern arriving from an author is still a pattern that can backtrack for ever.
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);
    private const int MaxCachedRegexes = 128;
    private static readonly ConcurrentDictionary<string, Regex> RegexCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Evaluates <paramref name="left"/> against <paramref name="right"/> under <paramref name="operator"/>.
    /// </summary>
    public static bool Evaluate(object? left, UIComparisonOperator @operator, object? right)
    {
        // As the page holds them: a NaN or an infinity travels as null, which Number() reads as zero and Required as nothing.
        if (UIScriptNumber.ReadsAsNull(left))
            left = null;

        if (UIScriptNumber.ReadsAsNull(right))
            right = null;

        left = Comparable(left);
        right = Comparable(right);

        return @operator switch
        {
            UIComparisonOperator.Required => left is not null and not false && !string.IsNullOrWhiteSpace(UIScriptText.Of(left)),
            UIComparisonOperator.Equal => string.Equals(UIScriptText.Of(left), UIScriptText.Of(right), StringComparison.Ordinal),
            UIComparisonOperator.NotEqual => !string.Equals(UIScriptText.Of(left), UIScriptText.Of(right), StringComparison.Ordinal),
            UIComparisonOperator.Greater => IsOrdered(left, right, static order => order > 0),
            UIComparisonOperator.GreaterOrEqual => IsOrdered(left, right, static order => order >= 0),
            UIComparisonOperator.Less => IsOrdered(left, right, static order => order < 0),
            UIComparisonOperator.LessOrEqual => IsOrdered(left, right, static order => order <= 0),
            UIComparisonOperator.Like => UIScriptText.Of(left).Contains(UIScriptText.Of(right), StringComparison.Ordinal),
            UIComparisonOperator.LikeIgnoreCase => UIScriptText.Of(left).Contains(UIScriptText.Of(right), StringComparison.OrdinalIgnoreCase),
            UIComparisonOperator.In => IsIn(left, right),
            UIComparisonOperator.Regex => IsRegexMatch(UIScriptText.Of(left), right),
            UIComparisonOperator.RegexEach => IsEveryRegexMatch(left, right),
            _ => false
        };
    }

    // A bindable item (such as a tag badge in a row's collection) compares by its identity, matching the client's `comparable`.
    private static object? Comparable(object? value)
    {
        if (value is IBindableItem item)
            return item.Id;

        if (value is IReadOnlyDictionary<string, object?> or IDictionary<string, object?>
            && ItemContext.TryReadProperty(value, nameof(IBindableItem.Id), out var id)
            && id is string idText)
        {
            return idText;
        }

        return value;
    }

    /// <summary>
    /// Whether the pair stands in the order asked: as numbers, or — when neither text reads as a number — as ordinal text.
    /// </summary>
    private static bool IsOrdered(object? left, object? right, Func<int, bool> asked)
    {
        var leftNumber = AsNumber(left);
        var rightNumber = AsNumber(right);

        if (!double.IsNaN(leftNumber) && !double.IsNaN(rightNumber))
            return asked(leftNumber.CompareTo(rightNumber));

        // One side a number and the other not stays incomparable, as in JavaScript; two texts order as text, which is what
        // dates in the wire's ISO shape need.
        return double.IsNaN(leftNumber) && double.IsNaN(rightNumber) && IsText(left) && IsText(right) && asked(string.CompareOrdinal(UIScriptText.Of(left), UIScriptText.Of(right)));
    }

    /// <summary>
    /// The value as a number, matching what JavaScript's <c>Number(x)</c> would answer, or <see cref="double.NaN"/> when it is not one.
    /// </summary>
    private static double AsNumber(object? value)
    {
        switch (value)
        {
            case null:
                // Number(null) is 0, so an unset numeric source reads as zero rather than as incomparable.
                return 0;
            case bool flag:
                return flag ? 1 : 0;
            case Enum or DateTime or DateTimeOffset or DateOnly or TimeOnly or UIPhrase:
                return double.NaN;
            default:
                if (UIScriptNumber.TryRead(value, out var wireNumber))
                    return wireNumber;

                break;
        }

        var text = UIScriptText.Of(value).Trim();

        if (text.Length == 0)
            return 0;

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : double.NaN;
    }

    /// <summary>Whether the value travels as text on the wire (strings, characters, enums, moments, phrases).</summary>
    private static bool IsText(object? value)
        => value is string or char or Enum or DateTime or DateTimeOffset or DateOnly or TimeOnly or UIPhrase;

    private static bool IsIn(object? left, object? right)
    {
        if (right is not IEnumerable candidates || right is string)
            return false;

        if (left is IEnumerable items and not string and not IReadOnlyDictionary<string, object?> and not IDictionary<string, object?>)
        {
            foreach (var item in items)
            {
                if (IsMember(UIScriptText.Of(Comparable(item)), candidates))
                    return true;
            }

            return false;
        }

        return IsMember(UIScriptText.Of(left), candidates);
    }

    private static bool IsMember(string text, IEnumerable candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.Equals(UIScriptText.Of(Comparable(candidate)), text, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsRegexMatch(string text, object? right)
    {
        if (!TryGetRegex(UIScriptText.Of(right), out Regex? regex))
            return false;

        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static bool TryGetRegex(string pattern, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Regex? regex)
    {
        if (RegexCache.TryGetValue(pattern, out regex))
            return true;

        try
        {
            regex = new Regex(pattern, RegexOptions.None, RegexTimeout);
        }
        catch (ArgumentException)
        {
            regex = null;
            return false;
        }

        if (RegexCache.Count >= MaxCachedRegexes)
            RegexCache.Clear();

        _ = RegexCache.TryAdd(pattern, regex);
        return true;
    }

    /// <summary>Whether every item of a list matches; text is one item, and nothing an empty list, which <c>Required</c> is for.</summary>
    private static bool IsEveryRegexMatch(object? left, object? right)
    {
        if (left is null)
            return true;

        if (left is string or IReadOnlyDictionary<string, object?> or IDictionary<string, object?> || left is not IEnumerable items)
            return IsRegexMatch(UIScriptText.Of(left), right);

        if (!TryGetRegex(UIScriptText.Of(right), out Regex? regex))
            return false;

        var started = Stopwatch.GetTimestamp();

        foreach (var item in items)
        {
            if (Stopwatch.GetElapsedTime(started) >= RegexTimeout)
                return false;

            var value = UIScriptNumber.ReadsAsNull(item) ? null : Comparable(item);

            try
            {
                if (!regex.IsMatch(UIScriptText.Of(value)))
                    return false;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        return true;
    }
}
