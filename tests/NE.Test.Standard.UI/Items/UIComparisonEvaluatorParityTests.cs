using System;
using System.Collections.Generic;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// The server half of the comparison parity check; <c>Client/tests/comparison-evaluator.test.ts</c> is the
/// other, and both read <c>Client/tests/comparison-corpus.json</c>.
/// </summary>
public sealed class UIComparisonEvaluatorParityTests
{
    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (ComparisonCase corpusCase in ReadCorpus())
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void BothPortsShouldAnswerTheCorpusTheSameWay(string name)
    {
        ComparisonCase corpusCase = ReadCorpus().Single(entry => entry.Name == name);
        UIComparisonOperator @operator = Enum.Parse<UIComparisonOperator>(corpusCase.Operator);

        Assert.Equal(corpusCase.Expected, UIComparisonEvaluator.Evaluate(ReadValue(corpusCase.Left), @operator, ReadValue(corpusCase.Right)));
    }

    /// <summary>
    /// A moment orders as its ISO text, as on the page, where <c>Number()</c> reads it as NaN — and is read so without an exception
    /// thrown and caught per operand, which a date filter over a grid's rows would pay once a row.
    /// </summary>
    [Fact]
    public void MomentsOrderAsTextWithoutAnExceptionPerOperand()
    {
        DateTime earlier = new(2026, 10, 14, 9, 0, 0, DateTimeKind.Utc);
        DateTime later = new(2026, 10, 15, 9, 0, 0, DateTimeKind.Utc);
        var thread = Environment.CurrentManagedThreadId;
        var thrown = 0;

        // Counted on this thread alone: other tests throw on theirs meanwhile.
        void Count(object? sender, FirstChanceExceptionEventArgs args)
        {
            if (Environment.CurrentManagedThreadId == thread)
                thrown++;
        }

        bool laterIsGreater;
        bool earlierIsGreater;
        bool earlierIsAtMostItsText;

        AppDomain.CurrentDomain.FirstChanceException += Count;

        try
        {
            laterIsGreater = UIComparisonEvaluator.Evaluate(later, UIComparisonOperator.Greater, earlier);
            earlierIsGreater = UIComparisonEvaluator.Evaluate(earlier, UIComparisonOperator.Greater, later);
            earlierIsAtMostItsText = UIComparisonEvaluator.Evaluate(earlier, UIComparisonOperator.LessOrEqual, "2026-10-14T09:00:00Z");
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Count;
        }

        Assert.True(laterIsGreater);
        Assert.False(earlierIsGreater);
        Assert.True(earlierIsAtMostItsText);
        Assert.Equal(0, thrown);
    }

    /// <summary>
    /// A character is a one-character string on the page: <c>Number("7")</c> is 7 and <c>Number(" ")</c> is 0, and a letter orders as
    /// text against text and as nothing against a number.
    /// </summary>
    [Fact]
    public void ACharacterComparesAsItsOneCharacterText()
    {
        Assert.True(UIComparisonEvaluator.Evaluate('7', UIComparisonOperator.Greater, 5));
        Assert.True(UIComparisonEvaluator.Evaluate(' ', UIComparisonOperator.LessOrEqual, 0));
        Assert.True(UIComparisonEvaluator.Evaluate(' ', UIComparisonOperator.GreaterOrEqual, 0));
        Assert.True(UIComparisonEvaluator.Evaluate('b', UIComparisonOperator.Greater, 'a'));
        Assert.True(UIComparisonEvaluator.Evaluate('b', UIComparisonOperator.Greater, "a"));
        Assert.False(UIComparisonEvaluator.Evaluate('b', UIComparisonOperator.Greater, 1));
        Assert.False(UIComparisonEvaluator.Evaluate('b', UIComparisonOperator.Less, 1));
    }

    private static readonly string[] MatchingRowIds = ["row-2", "row-4"];
    private static readonly string[] NonMatchingRowIds = ["row-2"];

    [Fact]
    public void ExpandoObjectAndBindableItemsShouldCompareByIdInInAndRegexEach()
    {
        ExpandoObject expando = new();
        IDictionary<string, object?> dict = expando;
        dict["Id"] = "row-4";

        Assert.True(UIComparisonEvaluator.Evaluate(expando, UIComparisonOperator.In, MatchingRowIds));
        Assert.False(UIComparisonEvaluator.Evaluate(expando, UIComparisonOperator.In, NonMatchingRowIds));

        SampleBindableItem[] items = [new("tag-alpha"), new("tag-beta")];
        Assert.True(UIComparisonEvaluator.Evaluate(items, UIComparisonOperator.RegexEach, "^tag-[a-z]+$"));
        Assert.False(UIComparisonEvaluator.Evaluate(items, UIComparisonOperator.RegexEach, "^num-[0-9]+$"));
    }

    /// <summary>
    /// A corpus value as the serializer would produce it: a JSON number is a <see cref="long"/> when it fits, else a double; a phrase's
    /// shape (a key, or an author's text) is the <see cref="UIPhrase"/> a model's text holds.
    /// </summary>
    private static object? ReadValue(JsonElement element)
        => element.ValueKind switch
        {
            JsonValueKind.Object when element.TryGetProperty("key", out _) || element.TryGetProperty("text", out _) => element.Deserialize<UIPhrase>(JsonOptions),
            JsonValueKind.Object => element.EnumerateObject().ToDictionary(static property => property.Name, property => ReadValue(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().Select(ReadValue).ToList(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var whole) ? whole : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };

    private static List<ComparisonCase> ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        ComparisonCorpus? corpus = JsonSerializer.Deserialize<ComparisonCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath([CallerFilePath] string testFilePath = "")
        => RepositoryPaths.SharedFile("comparison-corpus.json", testFilePath);

    private sealed class ComparisonCorpus
    {
        public List<ComparisonCase> Cases { get; set; } = [];
    }

    private sealed class ComparisonCase
    {
        public string Name { get; set; } = "";
        public JsonElement Left { get; set; }
        public string Operator { get; set; } = "";
        public JsonElement Right { get; set; }
        public bool Expected { get; set; }
    }

    private sealed record SampleBindableItem(string Id) : IBindableItem;
}
