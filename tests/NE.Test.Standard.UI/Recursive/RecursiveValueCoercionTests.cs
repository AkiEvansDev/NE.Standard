using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Primitives.Text;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

/// <summary>
/// One coercion for every path: what a client sends, what a server update carries, and what a page render paints
/// all go through the same rule, so a plain value against a responsive property fits on all three.
/// </summary>
public sealed class RecursiveValueCoercionTests
{
    private static readonly JsonSerializerOptions InferredJsonOptions = new() { Converters = { new ObjectToInferredTypesConverter() } };

    /// <summary>A comma in a fractional number is a group separator nothing reads, not a decimal point: refused, not read as fifteen.</summary>
    [Fact]
    public void AFractionalNumberWithACommaIsRefused()
        => Assert.False(RecursiveValueCoercion.TryCoerce("1,5", typeof(double), out _));

    [Fact]
    public void AFractionalNumberWithAPointIsRead()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("1.5", typeof(double), out var number));
        Assert.Equal(1.5d, number);

        Assert.True(RecursiveValueCoercion.TryCoerce("1.5", typeof(decimal), out var amount));
        Assert.Equal(1.5m, amount);
    }

    /// <summary>A zone after a written moment is dropped, not shifted into the server's: the wall clock as the page reads it.</summary>
    [Theory]
    [InlineData("2026-09-29T10:00+02:00")]
    [InlineData("2026-09-29T10:00Z")]
    [InlineData("2026-09-29 10:00")]
    public void AWrittenMomentReadsAsItsWallClock(string text)
    {
        Assert.True(RecursiveValueCoercion.TryCoerce(text, typeof(DateTime), out var moment));
        Assert.Equal(new DateTime(2026, 9, 29, 10, 0, 0, DateTimeKind.Unspecified), moment);
        Assert.Equal(DateTimeKind.Unspecified, ((DateTime)moment!).Kind);
    }

    /// <summary>A moment in a shape the page cannot read back is refused, never stored.</summary>
    [Theory]
    [InlineData(typeof(DateTime), "09/29/2026")]
    [InlineData(typeof(DateOnly), "Sep 29 2026")]
    [InlineData(typeof(DateTimeOffset), "09/29/2026 10:00")]
    [InlineData(typeof(TimeOnly), "2:30 PM")]
    public void AMomentInAnotherShapeIsRefused(Type type, string text)
        => Assert.False(RecursiveValueCoercion.TryCoerce(text, type, out _));

    /// <summary>The offset the date-time input writes back names the instant, in every shape the wire writes one.</summary>
    [Theory]
    [InlineData("2026-09-29T10:00+02:00", 120)]
    [InlineData("2026-09-29T10:00:00+0530", 330)]
    [InlineData("2026-09-29T10:00:00-04", -240)]
    [InlineData("2026-09-29t10:00z", 0)]
    public void AnOffsetMomentKeepsItsOffset(string text, int offsetMinutes)
    {
        Assert.True(RecursiveValueCoercion.TryCoerce(text, typeof(DateTimeOffset), out var moment));
        Assert.Equal(new DateTimeOffset(2026, 9, 29, 10, 0, 0, TimeSpan.FromMinutes(offsetMinutes)), moment);
        Assert.Equal(TimeSpan.FromMinutes(offsetMinutes), ((DateTimeOffset)moment!).Offset);
    }

    /// <summary>Text without an offset — an older page's, a plain field's — stands in the server's zone, as it always has.</summary>
    [Fact]
    public void AMomentWithoutAnOffsetStandsInTheServersZone()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("2026-09-29T10:00:00", typeof(DateTimeOffset), out var moment));
        Assert.Equal(new DateTimeOffset(new DateTime(2026, 9, 29, 10, 0, 0, DateTimeKind.Local)), moment);
    }

    /// <summary>A whole-number property takes a whole number from a number or a text alike; a fraction is refused from both, never rounded.</summary>
    [Fact]
    public void AWholeNumberPropertyRefusesAFractionFromANumberAndATextAlike()
    {
        Assert.False(RecursiveValueCoercion.TryCoerce(2.5d, typeof(int), out _));
        Assert.False(RecursiveValueCoercion.TryCoerce("2.5", typeof(int), out _));
        Assert.False(RecursiveValueCoercion.TryCoerce(2.5m, typeof(long), out _));

        Assert.True(RecursiveValueCoercion.TryCoerce(2.0d, typeof(int), out var fromNumber));
        Assert.Equal(2, fromNumber);
        Assert.True(RecursiveValueCoercion.TryCoerce("2", typeof(int), out var fromText));
        Assert.Equal(2, fromText);
        Assert.True(RecursiveValueCoercion.TryCoerce(" -7.0 ", typeof(int?), out var fromWholeText));
        Assert.Equal(-7, fromWholeText);
        Assert.True(RecursiveValueCoercion.TryCoerce(12L, typeof(int), out var fromLong));
        Assert.Equal(12, fromLong);

        Assert.False(RecursiveValueCoercion.TryCoerce(300d, typeof(byte), out _));
        Assert.False(RecursiveValueCoercion.TryCoerce(double.NaN, typeof(int), out _));
        Assert.False(RecursiveValueCoercion.TryCoerce("1,5", typeof(int), out _));
    }

    [Fact]
    public void ADayAndAClockReadTheWiresShapes()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("2026-09-29", typeof(DateOnly), out var day));
        Assert.Equal(new DateOnly(2026, 9, 29), day);

        Assert.True(RecursiveValueCoercion.TryCoerce("14:30", typeof(TimeOnly), out var clock));
        Assert.Equal(new TimeOnly(14, 30), clock);

        Assert.True(RecursiveValueCoercion.TryCoerce("14:30:15.5", typeof(TimeOnly), out var precise));
        Assert.Equal(new TimeOnly(14, 30, 15, 500), precise);
    }

    [Fact]
    public void PlainValueWrapsIntoResponsive()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce(UIVisibility.Collapsed, out UIResponsive<UIVisibility>? responsive));
        Assert.Equal(UIVisibility.Collapsed, responsive!.Value);
    }

    [Fact]
    public void ClientScalarWrapsIntoResponsiveThroughTheElementType()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("Hidden", out UIResponsive<UIVisibility>? responsive));
        Assert.Equal(UIVisibility.Hidden, responsive!.Value);

        Assert.True(RecursiveValueCoercion.TryCoerce(12L, out UIResponsive<double>? width));
        Assert.Equal(12d, width!.Value);
    }

    [Fact]
    public void ResponsiveValueIsLeftAsItIs()
    {
        UIResponsive<UIVisibility> given = UIVisibility.Visible;

        Assert.True(RecursiveValueCoercion.TryCoerce(given, typeof(UIResponsive<UIVisibility>), out var result));
        Assert.Equal(given, result);
    }

    [Fact]
    public void ValueThatFitsNothingIsRefused()
    {
        Assert.False(RecursiveValueCoercion.TryCoerce("not a visibility", out UIResponsive<UIVisibility>? responsive));
        Assert.Null(responsive);
        Assert.False(RecursiveValueCoercion.TryCoerce(null, typeof(UIResponsive<UIVisibility>), out _));
    }

    [Fact]
    public void EnumNamesAndNumbersStillCoerce()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("Hidden", out UIVisibility named));
        Assert.Equal(UIVisibility.Hidden, named);

        Assert.True(RecursiveValueCoercion.TryCoerce(2L, out UIVisibility numbered));
        Assert.Equal((UIVisibility)2, numbered);
    }

    /// <summary>A client's object arrives as the hub's inferred dictionary, and a model type is rebuilt from it — the wire's own names, an enum by name.</summary>
    [Theory]
    [InlineData(99L)]
    [InlineData(-1L)]
    [InlineData("99")]
    [InlineData("Hidden,Collapsed")]
    public void AnEnumValueNoMemberNamesIsRefused(object value)
    {
        Assert.False(RecursiveValueCoercion.TryCoerce(value, out UIVisibility _));
        Assert.False(RecursiveValueCoercion.TryCoerce(value, out UIResponsive<UIVisibility>? _));
    }

    [Fact]
    public void AFlagsValueIsAUnionOfItsMembers()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("Bold, Italic", out UIInlineStyles union));
        Assert.Equal(UIInlineStyles.Bold | UIInlineStyles.Italic, union);
        Assert.True(RecursiveValueCoercion.TryCoerce(3L, out UIInlineStyles numbered));
        Assert.Equal(UIInlineStyles.Bold | UIInlineStyles.Italic, numbered);
        Assert.False(RecursiveValueCoercion.TryCoerce(1024L, out UIInlineStyles _));
    }

    [Theory]
    [InlineData("@999")]
    [InlineData("@1")]
    [InlineData("@Primary,Accent")]
    [InlineData("999/None/0/255")]
    public void AThemeColorNamesItsRoleOrPaletteColourByNameOnly(string text)
        => Assert.False(UIThemeColor.TryParse(text, out _));

    [Fact]
    public void AThemeColorRoleByNameStillParses()
    {
        Assert.True(UIThemeColor.TryParse("@Primary", out UIThemeColor color));
        Assert.Equal(UIThemeColor.Primary, color);
    }

    [Fact]
    public void ClientObjectBuildsAModel()
    {
        Dictionary<string, object?> document = new()
        {
            ["title"] = "Plan",
            ["nodes"] = new object?[] { new Dictionary<string, object?> { ["id"] = "a", ["x"] = 12L, ["kind"] = "Hidden" } }
        };

        Assert.True(RecursiveValueCoercion.TryCoerce(document, out CoercedDocument? result));
        Assert.Equal("Plan", result!.Title);
        Assert.Equal("a", Assert.Single(result.Nodes).Id);
        Assert.Equal(12, result.Nodes[0].X);
        Assert.Equal(UIVisibility.Hidden, result.Nodes[0].Kind);
    }

    /// <summary>The viewer's query, as the items-query reader sends it, becomes the wire's own query type with a typed filter value.</summary>
    [Fact]
    public void ClientQueryBuildsAnItemsQuery()
    {
        Dictionary<string, object?> query = new()
        {
            ["filters"] = new object?[] { new Dictionary<string, object?> { ["itemProperty"] = "Title", ["operator"] = "LikeIgnoreCase", ["value"] = "alp" } },
            ["sorts"] = new object?[] { new Dictionary<string, object?> { ["itemProperty"] = "Total", ["direction"] = "Descending" } }
        };

        Assert.True(RecursiveValueCoercion.TryCoerce(query, out UIItemsQuery? result));

        UIItemFilterTerm filter = Assert.Single(result!.Filters);
        Assert.Equal("Title", filter.ItemProperty);
        Assert.Equal(UIComparisonOperator.LikeIgnoreCase, filter.Operator);
        Assert.Equal("alp", filter.Value);
        Assert.Equal(UIItemsSortDirection.Descending, Assert.Single(result.Sorts).Direction);
    }

    [Fact]
    public void AnEnumReachesATextPropertyAsItsMembersName()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce(UIVisibility.Collapsed, out string? text));
        Assert.Equal("Collapsed", text);
    }

    [Fact]
    public void ClientObjectThatFitsNoModelIsRefused()
    {
        Dictionary<string, object?> document = new() { ["title"] = "Plan" };

        Assert.False(RecursiveValueCoercion.TryCoerce(document, out UIVisibility _));
        Assert.False(RecursiveValueCoercion.TryCoerce(document, out string? _));
    }

    /// <summary>Elements are counted through every level, list items and document fields alike, against the caller's limit.</summary>
    [Fact]
    public void ADocumentPastTheElementLimitIsOutsideIt()
    {
        Dictionary<string, object?> document = new()
        {
            ["title"] = "Plan",
            ["nodes"] = new object?[] { new Dictionary<string, object?> { ["id"] = "a" }, new Dictionary<string, object?> { ["id"] = "b" } }
        };

        Assert.True(RecursiveValueCoercion.IsWithinLimits(document, maxElements: 6, maxDepth: 32));
        Assert.False(RecursiveValueCoercion.IsWithinLimits(document, maxElements: 5, maxDepth: 32));
    }

    [Fact]
    public void ADocumentNestedPastTheDepthLimitIsOutsideIt()
    {
        Assert.True(RecursiveValueCoercion.IsWithinLimits(Nested(8), maxElements: 100, maxDepth: 8));
        Assert.False(RecursiveValueCoercion.IsWithinLimits(Nested(9), maxElements: 100, maxDepth: 8));
    }

    [Fact]
    public void AScalarOrATextIsAlwaysWithinTheLimits()
    {
        Assert.True(RecursiveValueCoercion.IsWithinLimits(new string('x', 1_000), maxElements: 1, maxDepth: 1));
        Assert.True(RecursiveValueCoercion.IsWithinLimits(42L, maxElements: 1, maxDepth: 1));
        Assert.True(RecursiveValueCoercion.IsWithinLimits(null, maxElements: 1, maxDepth: 1));
    }

    /// <summary>
    /// The reader counts as <see cref="RecursiveValueCoercion.IsWithinLimits"/> does, while it reads: past a limit it builds nothing more
    /// and answers the marker the check refuses.
    /// </summary>
    [Fact]
    public void TheLimitedReaderStopsWhereTheCheckWouldRefuse()
    {
        using JsonDocument document = JsonDocument.Parse("""{"title":"Plan","nodes":[{"id":"a"},{"id":"b"}]}""");

        var within = ObjectToInferredTypesConverter.ToInferredValue(document.RootElement, maxElements: 6, maxDepth: 32);
        var past = ObjectToInferredTypesConverter.ToInferredValue(document.RootElement, maxElements: 5, maxDepth: 32);
        var tooDeep = ObjectToInferredTypesConverter.ToInferredValue(document.RootElement, maxElements: 100, maxDepth: 2);

        Assert.True(RecursiveValueCoercion.IsWithinLimits(within, maxElements: 6, maxDepth: 32));
        Assert.Same(RecursiveValuePastLimits.Instance, past);
        Assert.Same(RecursiveValuePastLimits.Instance, tooDeep);
        Assert.False(RecursiveValueCoercion.IsWithinLimits(past, maxElements: int.MaxValue, maxDepth: int.MaxValue));
    }

    [Fact]
    public void JsonElementsCoerceAcrossScalarsEnumsNullsAndArrays()
    {
        using JsonDocument document = JsonDocument.Parse("""{"text":"hello","whole":42,"fraction":2.5,"flag":true,"enumName":"Hidden","empty":null,"strings":["a","b"],"numbers":[4,8]}""");
        JsonElement root = document.RootElement;

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("text"), out string? text));
        Assert.Equal("hello", text);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("whole"), out int whole));
        Assert.Equal(42, whole);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("fraction"), out double fraction));
        Assert.Equal(2.5d, fraction);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("flag"), out bool flag));
        Assert.True(flag);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("enumName"), out UIVisibility visibility));
        Assert.Equal(UIVisibility.Hidden, visibility);

        Assert.False(RecursiveValueCoercion.TryCoerce(root.GetProperty("empty"), out string? nullText));
        Assert.Null(nullText);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("strings"), out string[]? strings));
        Assert.Equal(["a", "b"], strings!);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("numbers"), out List<int>? numbers));
        Assert.Equal([4, 8], numbers!);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("whole"), out JsonElement keptElement));
        Assert.Equal(JsonValueKind.Number, keptElement.ValueKind);
    }

    [Fact]
    public void TimeSpanReadsInvariantTextAndRefusesGarbage()
    {
        Assert.True(RecursiveValueCoercion.TryCoerce("02:30:00", typeof(TimeSpan), out var duration));
        Assert.Equal(new TimeSpan(2, 30, 0), duration);

        Assert.True(RecursiveValueCoercion.TryCoerce("4.06:00:00", typeof(TimeSpan?), out var multiDay));
        Assert.Equal(new TimeSpan(4, 6, 0, 0), multiDay);

        Assert.False(RecursiveValueCoercion.TryCoerce("not-a-duration", typeof(TimeSpan), out _));
    }

    [Fact]
    public void JsonElementKeepsFullDecimalAndUInt64PrecisionAndSkipsNullStrings()
    {
        using JsonDocument document = JsonDocument.Parse("""{"bigDecimal":12345678901234567890.123456,"bigUnsigned":18446744073709551614,"strings":["a",null,"b"]}""");
        JsonElement root = document.RootElement;

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("bigDecimal"), out decimal exactDecimal));
        Assert.Equal(12345678901234567890.123456m, exactDecimal);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("bigDecimal"), out UIResponsive<decimal>? responsiveDecimal));
        Assert.Equal(12345678901234567890.123456m, responsiveDecimal!.Value);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("bigUnsigned"), out ulong exactUnsigned));
        Assert.Equal(18446744073709551614UL, exactUnsigned);

        Assert.True(RecursiveValueCoercion.TryCoerce(root.GetProperty("strings"), out string[]? strings));
        Assert.Equal(["a", "b"], strings!);
    }

    [Fact]
    public void ModelCoercionUsesWireConvertersAndAcceptsEnumerables()
    {
        Dictionary<string, object?> payload = new()
        {
            ["color"] = "@Primary",
            ["day"] = "2026-08-20",
            ["kind"] = "Hidden"
        };

        Assert.True(RecursiveValueCoercion.TryCoerce(payload, out CoercedStyledEntry? entry));
        Assert.Equal(UIThemeColor.Primary, entry!.Color);
        Assert.Equal(new DateOnly(2026, 8, 20), entry.Day);
        Assert.Equal(UIVisibility.Hidden, entry.Kind);

        Dictionary<string, object?> badEnum = new()
        {
            ["color"] = "@Primary",
            ["day"] = "2026-08-20",
            ["kind"] = 998L
        };

        Assert.False(RecursiveValueCoercion.TryCoerce(badEnum, out CoercedStyledEntry? _));

        List<Dictionary<string, object?>> list =
        [
            new() { ["id"] = "n2", ["x"] = 4L, ["kind"] = "Visible" }
        ];

        Assert.True(RecursiveValueCoercion.TryCoerce(list, out CoercedNode[]? nodes));
        Assert.Equal("n2", Assert.Single(nodes!).Id);
    }

    [Fact]
    public void InferredJsonNumbersPreferLongThenUInt64ThenDecimalThenDouble()
    {
        Dictionary<string, object?> payload = Assert.IsType<Dictionary<string, object?>>(
            JsonSerializer.Deserialize<object>("""{"whole":42,"unsigned":18446744073709551614,"exact":0.2,"highPrecision":12345678901234567890.42,"huge":1e100}""", InferredJsonOptions)
        );

        Assert.Equal(42L, Assert.IsType<long>(payload["whole"]));
        Assert.Equal(18446744073709551614UL, Assert.IsType<ulong>(payload["unsigned"]));
        Assert.Equal(0.2m, Assert.IsType<decimal>(payload["exact"]));
        Assert.Equal(12345678901234567890.42m, Assert.IsType<decimal>(payload["highPrecision"]));
        Assert.Equal(1e100d, Assert.IsType<double>(payload["huge"]));

        Assert.True(RecursiveValueCoercion.TryCoerce(payload["unsigned"], out ulong unsignedTarget));
        Assert.Equal(18446744073709551614UL, unsignedTarget);
        Assert.True(RecursiveValueCoercion.TryCoerce(payload["highPrecision"], out decimal decimalTarget));
        Assert.Equal(12345678901234567890.42m, decimalTarget);
    }

    [Fact]
    public void ClientModelShouldPreservePhraseArgumentsAndTextFlagAndBoundedConvertersShouldRefuseOversizedInputs()
    {
        const string json = /*lang=json,strict*/ """{"caption":{"key":"ui.items.count","args":{"count":4}},"note":{"text":"Literal note"}}""";
        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.True(RecursiveValueCoercion.TryCoerce(doc.RootElement, out CoercedPhraseHolder? fromElement));
        Assert.Equal(UIPhrase.Of("ui.items.count", ("count", 4L)), fromElement!.Caption);
        Assert.Equal(UIPhrase.Text("Literal note"), fromElement.Note);
        Assert.True(fromElement.Note.IsText);

        var inferred = JsonSerializer.Deserialize<object>(json, InferredJsonOptions);
        Assert.True(RecursiveValueCoercion.TryCoerce(inferred, out CoercedPhraseHolder? fromInferred));
        Assert.Equal(fromElement.Caption, fromInferred!.Caption);
        Assert.Equal(fromElement.Note, fromInferred.Note);

        JsonSerializerOptions boundedInferred = new() { Converters = { new ObjectToInferredTypesConverter(maxElements: 2, maxDepth: 2, throwOnLimit: true) } };
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<object>("""[1,2,3]""", boundedInferred));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<object>("""{"a":{"b":{"c":1}}}""", boundedInferred));

        JsonSerializerOptions boundedAddress = new() { Converters = { new UIDynamicParametersJsonConverter(maxParameters: 2) } };
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<object?[]>("""["a","b","c"]""", boundedAddress));
    }

    [Fact]
    public void JsonElementsEnforceElementAndDepthLimitsAndRefusePastLimitsSentinel()
    {
        using JsonDocument wideDoc = JsonDocument.Parse("""{"title":"Plan","nodes":[{"id":"a"},{"id":"b"}]}""");
        Assert.True(RecursiveValueCoercion.IsWithinLimits(wideDoc.RootElement, maxElements: 6, maxDepth: 8));
        Assert.False(RecursiveValueCoercion.IsWithinLimits(wideDoc.RootElement, maxElements: 4, maxDepth: 8));
        Assert.False(RecursiveValueCoercion.IsWithinLimits(wideDoc.RootElement, maxElements: 64, maxDepth: 2));

        var deepJson = new string('[', 70) + "0" + new string(']', 70);
        using JsonDocument deepDoc = JsonDocument.Parse(deepJson, new JsonDocumentOptions { MaxDepth = 128 });
        Assert.False(RecursiveValueCoercion.TryCoerce(deepDoc.RootElement, out object?[]? _));
        Assert.False(RecursiveValueCoercion.TryCoerce(deepDoc.RootElement, out object? _));

        Assert.False(RecursiveValueCoercion.TryCoerce(RecursiveValuePastLimits.Instance, out string? _));
        Assert.False(RecursiveValueCoercion.TryCoerce(RecursiveValuePastLimits.Instance, out object? _));
    }

    /// <summary>A document <paramref name="depth"/> levels deep, each level a node holding the next.</summary>
    private static Dictionary<string, object?> Nested(int depth)
    {
        Dictionary<string, object?> node = new() { ["id"] = "leaf" };

        for (var i = 1; i < depth; i++)
            node = new Dictionary<string, object?> { ["id"] = $"n{i}", ["child"] = node };

        return node;
    }

    private sealed record CoercedDocument(string Title, List<CoercedNode> Nodes);

    private sealed record CoercedNode(string Id, int X, UIVisibility Kind);

    private sealed record CoercedStyledEntry(UIThemeColor Color, DateOnly Day, UIVisibility Kind);

    private sealed record CoercedPhraseHolder(UIPhrase Caption, UIPhrase Note);
}
