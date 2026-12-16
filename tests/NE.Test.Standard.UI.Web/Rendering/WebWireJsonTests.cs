using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>Pins the enum, property-naming and number conventions the hub payload and the render metadata must share.</summary>
public sealed class WebWireJsonTests
{
    // Numbers as JSON writes them and texts the built-in converter reads, or refuses, as numbers.
    private static readonly string[] Numbers =
    [
        "1.5", "1e400", "null", "\"1.5\"", "\"-2.5e3\"", "\"+1.5\"", "\".5\"", "\"5.\"", "\"-0\"", "\"NaN\"", "\"Infinity\"", "\"-Infinity\"",
        "\"nan\"", "\"INFINITY\"", "\"+Infinity\"", "\" 1.5\"", "\"1e400\"", "\"0x10\"", "\"1,5\"", "\"\\u0031.5\""
    ];

    [Fact]
    public void EnumsShouldTravelAsTheirName()
    {
        var json = JsonSerializer.Serialize(new TestItem { Kind = TestKind.Separator }, WebWireJson.CreateOptions());

        Assert.Contains("\"kind\":\"Separator\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void EnumNamesShouldReadBack()
    {
        TestItem? item = JsonSerializer.Deserialize<TestItem>("{\"kind\":\"Separator\"}", WebWireJson.CreateOptions());

        Assert.Equal(TestKind.Separator, item?.Kind);
    }

    [Fact]
    public void PropertiesShouldTravelCamelCased()
    {
        var json = JsonSerializer.Serialize(new TestItem { LongPropertyName = "x" }, WebWireJson.CreateOptions());

        Assert.Contains("\"longPropertyName\":", json, StringComparison.Ordinal);
    }

    /// <summary>
    /// A number reads as the built-in converter reads it under every handling: a quoted one by its digits where the options read
    /// numbers from text, NaN and the infinities by name there and where they take named literals, nothing else.
    /// </summary>
    [Theory]
    [InlineData(JsonNumberHandling.Strict)]
    [InlineData(JsonNumberHandling.AllowReadingFromString)]
    [InlineData(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    [InlineData(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    public void ANumberReadsAsTheBuiltInConverterReadsIt(JsonNumberHandling handling)
    {
        JsonSerializerOptions wire = WebWireJson.CreateOptions();
        JsonSerializerOptions builtIn = new(JsonSerializerDefaults.Web) { NumberHandling = handling };

        wire.NumberHandling = handling;

        foreach (var json in Numbers)
        {
            Assert.Equal(Read<double>(json, builtIn), Read<double>(json, wire));
            Assert.Equal(Read<float>(json, builtIn), Read<float>(json, wire));
            Assert.Equal(Read<double?>(json, builtIn), Read<double?>(json, wire));
        }
    }

    /// <summary>What a read gives, as text — or that it throws, which is what the built-in converter does with a text it refuses.</summary>
    private static string Read<T>(string json, JsonSerializerOptions options)
    {
        try
        {
            return Convert.ToString(JsonSerializer.Deserialize<T>(json, options), CultureInfo.InvariantCulture) ?? "null";
        }
        catch (JsonException)
        {
            return "throws";
        }
    }

    /// <summary>
    /// A member's own number handling, or its type's, is read as the built-in converter reads it — a converter of the options never
    /// sees it — a strict one over the options' too; what it holds is still written as the wire writes a number, a NaN as null.
    /// </summary>
    [Fact]
    public void AMembersOwnNumberHandlingIsHonoured()
    {
        JsonSerializerOptions strict = WebWireJson.CreateOptions();

        strict.NumberHandling = JsonNumberHandling.Strict;

        Quoted quoted = JsonSerializer.Deserialize<Quoted>(/*lang=json,strict*/ """{"value":"1.5","maybe":"NaN","single":"-2.5","none":null}""", strict)!;
        QuotedType typed = JsonSerializer.Deserialize<QuotedType>(/*lang=json,strict*/ """{"value":"Infinity","maybe":"2"}""", strict)!;

        Assert.Equal(1.5, quoted.Value);
        Assert.True(double.IsNaN(quoted.Maybe!.Value));
        Assert.Equal(-2.5f, quoted.Single);
        Assert.Null(quoted.None);
        Assert.Equal(double.PositiveInfinity, typed.Value);
        Assert.Equal(2f, typed.Maybe);
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Unquoted>(/*lang=json,strict*/ """{"value":"1.5"}""", WebWireJson.CreateOptions()));
        Assert.Equal(/*lang=json,strict*/ """{"value":null,"maybe":null,"single":null,"none":2.5}""", JsonSerializer.Serialize(new Quoted { Value = double.NaN, Maybe = double.PositiveInfinity, Single = float.NegativeInfinity, None = 2.5f }, strict));
    }

    private sealed class Quoted
    {
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public double Value { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public double? Maybe { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public float Single { get; init; }

        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public float? None { get; init; }
    }

    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    private sealed class QuotedType
    {
        public double Value { get; init; }

        public float? Maybe { get; init; }
    }

    private sealed class Unquoted
    {
        [JsonNumberHandling(JsonNumberHandling.Strict)]
        public double Value { get; init; }
    }

    private enum TestKind
    {
        Item = 0,
        Header = 1,
        Separator = 2
    }

    private sealed class TestItem
    {
        public TestKind Kind { get; init; }

        public string? LongPropertyName { get; init; }
    }
}
