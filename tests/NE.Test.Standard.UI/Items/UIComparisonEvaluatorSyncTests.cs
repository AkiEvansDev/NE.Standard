using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>Pins <see cref="UIComparisonEvaluator"/> against <c>interaction-evaluator.ts</c>'s <c>evaluateOperator</c>.</summary>
public sealed partial class UIComparisonEvaluatorSyncTests
{
    private static readonly string[] Letters = ["a", "b"];
    private static readonly string[] MatchingLetters = ["c", "b"];
    private static readonly string[] DisjointLetters = ["c", "d"];
    private static readonly int[] Numbers = [1, 2];

    [Fact]
    public void EveryOperatorIsHandledOnBothSides()
    {
        HashSet<string> declared = [.. Enum.GetNames<UIComparisonOperator>()];
        HashSet<string> typeScript = GetTypeScriptOperators();
        HashSet<string> csharp = GetCSharpOperators();

        Assert.NotEmpty(declared);

        string[] missingFromTypeScript = [.. declared.Except(typeScript)];
        string[] strayInTypeScript = [.. typeScript.Except(declared)];
        string[] missingFromCSharp = [.. declared.Except(csharp)];
        string[] strayInCSharp = [.. csharp.Except(declared)];

        Assert.True(missingFromTypeScript.Length == 0 && strayInTypeScript.Length == 0 && missingFromCSharp.Length == 0 && strayInCSharp.Length == 0,
            "UIComparisonEvaluator.cs and interaction-evaluator.ts have drifted from UIComparisonOperator. " +
            $"Missing from interaction-evaluator.ts: [{string.Join(", ", missingFromTypeScript)}]. " +
            $"Unknown in interaction-evaluator.ts: [{string.Join(", ", strayInTypeScript)}]. " +
            $"Missing from UIComparisonEvaluator.cs: [{string.Join(", ", missingFromCSharp)}]. " +
            $"Unknown in UIComparisonEvaluator.cs: [{string.Join(", ", strayInCSharp)}].");
    }

    private static HashSet<string> GetTypeScriptOperators()
    {
        var source = File.ReadAllText(GetEvaluatorTypeScriptPath());

        Match functionMatch = EvaluateOperatorRegex().Match(source);
        Assert.True(functionMatch.Success, "Could not locate 'export function evaluateOperator' in interaction-evaluator.ts — its shape may have changed.");

        IEnumerable<string> names = TypeScriptCaseRegex().Matches(functionMatch.Groups[1].Value)
            .Select(match => match.Groups[1].Value);

        return [.. names];
    }

    private static string GetEvaluatorTypeScriptPath([CallerFilePath] string testFilePath = "") =>
        Path.Combine(RepositoryPaths.Root(testFilePath), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "interactions", "interaction-evaluator.ts");

    // Read from source, not reflection: an assembly cannot be asked which switch arms exist.
    private static HashSet<string> GetCSharpOperators()
    {
        var source = File.ReadAllText(GetEvaluatorCSharpPath());

        IEnumerable<string> names = CSharpArmRegex().Matches(source)
            .Select(match => match.Groups[1].Value);

        return [.. names];
    }

    private static string GetEvaluatorCSharpPath([CallerFilePath] string testFilePath = "") =>
        Path.Combine(RepositoryPaths.Root(testFilePath), "src", "Core", "NE.Standard.UI", "Items", "UIComparisonEvaluator.cs");

    [Theory]
    // Required: present, not false, not blank. Number(0) is falsy in JavaScript but 0 !== false, so it passes.
    [InlineData(null, UIComparisonOperator.Required, null, false)]
    [InlineData("", UIComparisonOperator.Required, null, false)]
    [InlineData("   ", UIComparisonOperator.Required, null, false)]
    [InlineData(false, UIComparisonOperator.Required, null, false)]
    [InlineData(true, UIComparisonOperator.Required, null, true)]
    [InlineData(0, UIComparisonOperator.Required, null, true)]
    [InlineData("x", UIComparisonOperator.Required, null, true)]
    // Equal compares as text, and null reads as the empty string on both sides.
    [InlineData(null, UIComparisonOperator.Equal, "", true)]
    [InlineData(1, UIComparisonOperator.Equal, "1", true)]
    [InlineData(1.0, UIComparisonOperator.Equal, "1", true)]
    [InlineData(1.5, UIComparisonOperator.Equal, "1.5", true)]
    [InlineData(true, UIComparisonOperator.Equal, "true", true)]
    [InlineData("A", UIComparisonOperator.Equal, "a", false)]
    [InlineData("A", UIComparisonOperator.NotEqual, "a", true)]
    [InlineData(null, UIComparisonOperator.NotEqual, "", false)]
    // Numeric operators: a non-number is NaN, and every comparison against NaN is false, Less included.
    [InlineData(2, UIComparisonOperator.Greater, 1, true)]
    [InlineData("2", UIComparisonOperator.Greater, 1, true)]
    [InlineData(1, UIComparisonOperator.Greater, 1, false)]
    [InlineData(1, UIComparisonOperator.GreaterOrEqual, 1, true)]
    [InlineData(1, UIComparisonOperator.Less, 2, true)]
    [InlineData(1, UIComparisonOperator.LessOrEqual, 1, true)]
    [InlineData("abc", UIComparisonOperator.Greater, 1, false)]
    [InlineData("abc", UIComparisonOperator.GreaterOrEqual, 1, false)]
    [InlineData("abc", UIComparisonOperator.Less, 1, false)]
    [InlineData("abc", UIComparisonOperator.LessOrEqual, 1, false)]
    [InlineData(1, UIComparisonOperator.Less, "abc", false)]
    [InlineData(1, UIComparisonOperator.LessOrEqual, "abc", false)]
    // Number(null), Number("") and Number("  ") are all 0; Number(true) is 1.
    [InlineData(null, UIComparisonOperator.LessOrEqual, 0, true)]
    [InlineData("", UIComparisonOperator.Equal, 0, false)]
    [InlineData("", UIComparisonOperator.GreaterOrEqual, 0, true)]
    [InlineData("  ", UIComparisonOperator.LessOrEqual, 0, true)]
    [InlineData(true, UIComparisonOperator.Equal, 1, false)]
    [InlineData(true, UIComparisonOperator.GreaterOrEqual, 1, true)]
    // Substring, exact then case-insensitive.
    [InlineData("Hello", UIComparisonOperator.Like, "ell", true)]
    [InlineData("Hello", UIComparisonOperator.Like, "ELL", false)]
    [InlineData("Hello", UIComparisonOperator.LikeIgnoreCase, "ELL", true)]
    [InlineData("Hello", UIComparisonOperator.Like, "", true)]
    [InlineData(null, UIComparisonOperator.Like, "", true)]
    public void ComparisonsMatchJavaScriptSemantics(object? left, UIComparisonOperator @operator, object? right, bool expected)
        => Assert.Equal(expected, UIComparisonEvaluator.Evaluate(left, @operator, right));

    [Fact]
    public void AMomentOrdersAgainstTheTextTheWireWritesForIt()
    {
        // The client holds a moment as its ISO text, so a source comparing the row's own DateTime has to answer the same.
        DateTime ordered = new(2026, 9, 12, 10, 30, 0, DateTimeKind.Unspecified);

        Assert.True(UIComparisonEvaluator.Evaluate(ordered, UIComparisonOperator.GreaterOrEqual, "2025-01-01"));
        Assert.True(UIComparisonEvaluator.Evaluate(ordered, UIComparisonOperator.LessOrEqual, "2026-09-12T23:59:59"));
        Assert.False(UIComparisonEvaluator.Evaluate(ordered, UIComparisonOperator.Less, "2026-09-12"));
        Assert.True(UIComparisonEvaluator.Evaluate(ordered, UIComparisonOperator.Equal, "2026-09-12T10:30:00"));
        Assert.True(UIComparisonEvaluator.Evaluate(new DateOnly(2026, 9, 12), UIComparisonOperator.Greater, "2026-09-11"));
    }

    [Fact]
    public void InMatchesOnlyAgainstACollection()
    {
        // The client asks Array.isArray, so a string must answer false rather than match one of its characters.
        Assert.True(UIComparisonEvaluator.Evaluate("b", UIComparisonOperator.In, Letters));
        Assert.True(UIComparisonEvaluator.Evaluate(2, UIComparisonOperator.In, Numbers));
        Assert.False(UIComparisonEvaluator.Evaluate("c", UIComparisonOperator.In, Letters));
        Assert.False(UIComparisonEvaluator.Evaluate("a", UIComparisonOperator.In, "abc"));
        Assert.False(UIComparisonEvaluator.Evaluate("a", UIComparisonOperator.In, null));

        // A collection on the left matches when any of its items is in the right collection.
        Assert.True(UIComparisonEvaluator.Evaluate(MatchingLetters, UIComparisonOperator.In, Letters));
        Assert.False(UIComparisonEvaluator.Evaluate(DisjointLetters, UIComparisonOperator.In, Letters));
        Assert.False(UIComparisonEvaluator.Evaluate(Array.Empty<string>(), UIComparisonOperator.In, Letters));
    }

    [Fact]
    public void AnUnusablePatternMatchesNothing()
    {
        // Two different regex engines, agreeing only that an uncompilable pattern matches nothing.
        Assert.True(UIComparisonEvaluator.Evaluate("abc", UIComparisonOperator.Regex, "^a"));
        Assert.False(UIComparisonEvaluator.Evaluate("abc", UIComparisonOperator.Regex, "^b"));
        Assert.False(UIComparisonEvaluator.Evaluate("abc", UIComparisonOperator.Regex, "["));
    }

    // Up to the first brace closing at column 0: the switch inside closes indented, so this captures the whole function.
    [GeneratedRegex(@"export function evaluateOperator\b[\s\S]*?\{([\s\S]*?)\r?\n\}")]
    private static partial Regex EvaluateOperatorRegex();

    [GeneratedRegex(@"case ""([A-Za-z]+)"":")]
    private static partial Regex TypeScriptCaseRegex();

    [GeneratedRegex(@"UIComparisonOperator\.([A-Za-z]+) =>")]
    private static partial Regex CSharpArmRegex();
}
