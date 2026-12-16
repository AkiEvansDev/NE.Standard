using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A phrase travels as its key and its arguments, whatever serializer carries it, and formats the same on both sides.
/// </summary>
public sealed class UIPhraseTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void AKeyAloneShouldTravelWithoutArguments()
    {
        UIPhrase phrase = new("editor.cards");

        Assert.Equal(/*lang=json,strict*/ """{"key":"editor.cards"}""", JsonSerializer.Serialize(phrase, WebOptions));
    }

    [Fact]
    public void ArgumentsShouldTravelAsTheirJsonKindsAndANestedPhraseAsAPhrase()
    {
        UIPhrase phrase = UIPhrase.Of("editor.title", ("page", new UIPhrase("editor.cards")), ("count", 3), ("ratio", 1.5m), ("on", true), ("none", null), ("mode", UIThemeMode.Dark));

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize<object>(phrase, WebOptions));
        JsonElement arguments = document.RootElement.GetProperty("args");

        Assert.Equal("editor.title", document.RootElement.GetProperty("key").GetString());
        Assert.Equal("editor.cards", arguments.GetProperty("page").GetProperty("key").GetString());
        Assert.Equal(3, arguments.GetProperty("count").GetInt32());
        Assert.Equal(1.5, arguments.GetProperty("ratio").GetDouble());
        Assert.True(arguments.GetProperty("on").GetBoolean());
        Assert.Equal(JsonValueKind.Null, arguments.GetProperty("none").ValueKind);
        // What the server formats it as, so the page shows the same.
        Assert.Equal("Dark", arguments.GetProperty("mode").GetString());
    }

    [Fact]
    public void APhraseShouldReadBackEqual()
    {
        UIPhrase phrase = UIPhrase.Of("editor.title", ("page", new UIPhrase("editor.cards", new Dictionary<string, object?> { ["count"] = 2L })), ("name", "Ann"), ("on", false));

        UIPhrase? read = JsonSerializer.Deserialize<UIPhrase>(JsonSerializer.Serialize(phrase, WebOptions), WebOptions);

        Assert.Equal(phrase, read);
        _ = Assert.IsType<long>(((UIPhrase)read!.Arguments!["page"]!).Arguments!["count"]);
        Assert.Equal(phrase.GetHashCode(), read!.GetHashCode());
    }

    [Fact]
    public void PhrasesShouldBeEqualByKeyAndArguments()
    {
        Assert.Equal(UIPhrase.Of("a", ("n", 1)), UIPhrase.Of("a", ("n", 1)));
        Assert.NotEqual(UIPhrase.Of("a", ("n", 1)), UIPhrase.Of("a", ("n", 2)));
        Assert.NotEqual(UIPhrase.Of("a", ("n", 1)), new UIPhrase("a"));
        Assert.Equal(new UIPhrase("a"), UIPhrase.Of("a"));
        Assert.Equal(new UIPhrase("a", new Dictionary<string, object?>()), UIPhrase.Of("a"));
        // A string converts to the author's text, never to a key.
        Assert.Equal(UIPhrase.Text("a"), UIPhrase.FromString("a"));
        Assert.NotEqual(new UIPhrase("a"), UIPhrase.FromString("a"));
    }

    [Fact]
    public void AnAuthorsTextShouldTravelAsTextAndReadBackAsText()
    {
        UIPhrase phrase = UIPhrase.Of("ui.select.remove", ("label", UIPhrase.Text("Monday")));

        var json = JsonSerializer.Serialize(phrase, WebOptions);
        UIPhrase? read = JsonSerializer.Deserialize<UIPhrase>(json, WebOptions);

        Assert.Equal(/*lang=json,strict*/ """{"key":"ui.select.remove","args":{"label":{"text":"Monday"}}}""", json);
        Assert.Equal(phrase, read);
        Assert.True(((UIPhrase)read!.Arguments!["label"]!).IsText);
        Assert.NotEqual(UIPhrase.Text("Monday"), new UIPhrase("Monday"));
    }

    [Fact]
    public void ABlankKeyShouldBeRefused()
        => Assert.Throws<ArgumentException>(static () => new UIPhrase(" "));

    /// <summary>A bound phrase keeps its key and arguments on the wire, whatever the property declares.</summary>
    [Fact]
    public void ABoundPhraseShouldPassTheValueConverterUntouched()
    {
        UIPhrase phrase = UIPhrase.Of("files", ("count", 2));

        Assert.Same(phrase, UIBoundValueConverter.Convert(phrase, typeof(string)));
    }

    /// <summary>
    /// A number the server holds reads as the page reads it off the wire: a float and a decimal by their own shortest text, a NaN as
    /// the null it travels as.
    /// </summary>
    [Fact]
    public void NumbersOfEveryKindShouldFormatAsThePageShowsThem()
    {
        Dictionary<string, object?> arguments = new()
        {
            ["f"] = 0.1f,
            ["m"] = 1.50m,
            ["i"] = 42,
            ["l"] = -7L,
            ["d"] = double.NaN,
            ["z"] = -0.0
        };

        Assert.Equal("0.1 1.5 42 -7  0", UIWords.Format("{f} {m} {i} {l} {d} {z}", arguments));
    }

    [Fact]
    public void PositionalArgumentsShouldFillNumberedSlots()
        => Assert.Equal("3 of 7", UIWords.Format("{0} of {1}", UIWords.Positional(3, "7")));

    [Fact]
    public void PhraseArgumentsShouldCompareEqualAcrossDecimalAndDoubleWireNumbers()
    {
        Assert.Equal(UIPhrase.Of("ratio", ("v", 1.5m)), UIPhrase.Of("ratio", ("v", 1.5d)));
        Assert.Equal(UIPhrase.Of("ratio", ("v", 1m)), UIPhrase.Of("ratio", ("v", 1.0d)));
        Assert.NotEqual(UIPhrase.Of("ratio", ("v", 1.25m)), UIPhrase.Of("ratio", ("v", 1.5d)));
    }

    [Fact]
    public void ANestedPhraseWithoutATranslatorShouldBeItsKeyFilled()
        => Assert.Equal("[x 2]", UIWords.Format("[{t}]", new Dictionary<string, object?> { ["t"] = UIPhrase.Of("x {n}", ("n", 2)) }));
}
