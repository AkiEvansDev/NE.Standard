using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// Words read as inline markup take every argument the wire carries as text escaped — a string, and any value it writes as its text —
/// as the client escapes it, so a first paint and a later patch show it alike; a number, a flag, a moment and nothing stay.
/// </summary>
public sealed class UIWordsMarkupArgumentTests
{
    [Fact]
    public void EveryArgumentTheWireCarriesAsTextIsEscapedAsThePageEscapesIt()
    {
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal)
        {
            ["text"] = "[a](b)",
            ["character"] = '*',
            ["address"] = new Uri("https://example.com/a_(b)"),
            ["id"] = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"),
            ["day"] = DayOfWeek.Friday,
            ["value"] = new Shown("**bold**"),
            ["count"] = 3,
            ["ratio"] = 0.5,
            ["missing"] = double.NaN,
            ["flag"] = true,
            ["none"] = null,
            ["moment"] = new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero)
        };
        using JsonDocument wire = JsonDocument.Parse(JsonSerializer.Serialize(new UIPhrase("page.signed", arguments)));
        IReadOnlyDictionary<string, object?> escaped = UIWords.EscapeMarkup(arguments, static text => text)!;

        foreach (JsonProperty argument in wire.RootElement.GetProperty("args").EnumerateObject())
        {
            var slot = $"{{{argument.Name}}}";
            // The client escapes what arrives as a string and formats anything else as the server does.
            var shown = argument.Value.ValueKind == JsonValueKind.String ? UIInlineMarkup.Escape(argument.Value.GetString()) : UIWords.Format(slot, arguments);

            Assert.Equal(shown, UIWords.Format(slot, escaped));
        }

        Assert.Equal("\\*", escaped["character"]);
        Assert.Equal("https://example.com/a\\_\\(b\\)", escaped["address"]);
        Assert.Equal(3, escaped["count"]);
    }

    [Fact]
    public void ANestedPhrasesArgumentWrittenAsTextIsEscapedAndArgumentsWithNoneAreKept()
    {
        Dictionary<string, object?> nested = new(StringComparer.Ordinal) { ["inner"] = UIPhrase.Of("page.inner", ("mark", '_')) };
        Dictionary<string, object?> numbers = new(StringComparer.Ordinal) { ["count"] = 2, ["flag"] = false };

        UIPhrase inner = Assert.IsType<UIPhrase>(UIWords.EscapeMarkup(nested, static text => text)!["inner"]);

        Assert.Equal("\\_", inner.Arguments!["mark"]);
        Assert.Same(numbers, UIWords.EscapeMarkup(numbers, static text => text));
    }

    /// <summary>A value object the wire writes as its text.</summary>
    private sealed class Shown(string text)
    {
        public override string ToString()
            => text;
    }
}
