using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the badge-fit parity check: two cells make a circle, a narrow character one, an East Asian wide one or an emoji
/// two. <c>Client/tests/badge-fit.test.ts</c> is the other, and both read <c>Client/tests/badge-fit-corpus.json</c>.
/// </summary>
public sealed class BadgeFitParityTests
{
    public static TheoryData<int> CaseIndexes()
    {
        TheoryData<int> indexes = [];

        for (var i = 0; i < ReadCorpus().Count; i++)
            indexes.Add(i);

        return indexes;
    }

    [Theory]
    [MemberData(nameof(CaseIndexes))]
    public void BothSidesShouldFitTheCorpusTheSameWay(int index)
    {
        BadgeFitCase corpusCase = ReadCorpus()[index];
        HtmlElementBuilder parent = new("div");

        BadgeRenderer.RenderCountBadge(parent, UIBadgeVariant.Primary, corpusCase.Text);

        using StringWriter writer = new();

        parent.WriteTo(writer);

        Assert.Equal(corpusCase.Compact, writer.ToString().Contains($"{WebAttributes.BadgeTitle}=\"compact\"", StringComparison.Ordinal));
    }

    private static List<BadgeFitCase> ReadCorpus()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("badge-fit-corpus.json"));
        BadgeFitCorpus? corpus = JsonSerializer.Deserialize<BadgeFitCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class BadgeFitCorpus
    {
        public List<BadgeFitCase> Cases { get; set; } = [];
    }

    private sealed class BadgeFitCase
    {
        public string Text { get; set; } = "";

        public bool Compact { get; set; }
    }
}
