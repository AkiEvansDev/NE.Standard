using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A file size as a phrase argument travels in its own shape — its bytes — reads back strictly, and where no page writes it reads as the
/// page's English: the server half of the file-size parity check (<c>Client/tests/file-size.test.ts</c> is the other, both reading
/// <c>Client/tests/file-size-corpus.json</c>).
/// </summary>
public sealed class UIFileSizeTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    public static TheoryData<long, string> CorpusCases()
    {
        using JsonDocument corpus = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.SharedFile("file-size-corpus.json")));
        TheoryData<long, string> cases = [];

        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
            cases.Add(entry.GetProperty("bytes").GetInt64(), entry.GetProperty("expected").GetString()!);

        return cases;
    }

    [Theory]
    [MemberData(nameof(CorpusCases))]
    public void BothSidesShouldPaintASizeTheSameWay(long bytes, string expected)
        => Assert.Equal(expected, new UIFileSize(bytes).ToString());

    [Fact]
    public void TheLargestSizeShouldBeWrittenInGigabytes()
        => Assert.Equal("8,589,934,592 GB", new UIFileSize(long.MaxValue).ToString());

    [Fact]
    public void ASizeShouldTravelAsItsBytes()
    {
        UIPhrase phrase = UIPhrase.Of("home.file", ("name", "report.pdf"), ("size", new UIFileSize(1536)));

        Assert.Equal(/*lang=json,strict*/ """{"key":"home.file","args":{"name":"report.pdf","size":{"fileSize":1536}}}""", JsonSerializer.Serialize(phrase, WebOptions));
    }

    [Fact]
    public void ASizeInANestedPhraseShouldReadBackAsTheSameSize()
    {
        UIPhrase phrase = UIPhrase.Of("home.sent", ("what", new UIFileSize(45).Phrase()));

        UIPhrase? read = JsonSerializer.Deserialize<UIPhrase>(JsonSerializer.Serialize(phrase, WebOptions), WebOptions);
        UIFileSize size = Assert.IsType<UIFileSize>(((UIPhrase)read!.Arguments!["what"]!).Arguments!["size"]);

        Assert.Equal(phrase, read);
        Assert.Equal(45, size.Bytes);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"size":{"fileSize":45,"unit":"kB"}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"size":{"fileSize":-1}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"size":{"fileSize":1.5}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"size":{"fileSize":"45"}}}""")]
    public void ASizeInAnyOtherShapeShouldBeRefused(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIPhrase>(json, WebOptions));

    [Fact]
    public void ANegativeSizeShouldBeRefusedWhereItIsMade()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new UIFileSize(-1));

    [Fact]
    public void ASizeShouldReadAsThePagesEnglishWhereNoPageWritesIt()
        => Assert.Equal("report.pdf · 1.5 MB", UIWords.Format("{name} · {size}", new Dictionary<string, object?> { ["name"] = "report.pdf", ["size"] = new UIFileSize(1_572_864) }));

    [Fact]
    public void ASizeShouldBeNoTextAWordReadAsMarkupEscapes()
    {
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal) { ["size"] = new UIFileSize(45) };

        Assert.Same(arguments, UIWords.EscapeMarkup(arguments, static text => text));
    }

    [Fact]
    public void ASizeAloneShouldBeTheFrameworksWordForIt()
    {
        UIPhrase phrase = new UIFileSize(2048).Phrase();

        Assert.Equal(UIStrings.FileSize, phrase.Key);
        Assert.Equal(new UIFileSize(2048), phrase.Arguments!["size"]);

        Assert.Equal("{size}", UIStrings.English[UIStrings.FileSize]);

        foreach (var language in UIStrings.Translations.Keys)
            Assert.Equal("{size}", UIStrings.List(language)[UIStrings.FileSize]);
    }
}
