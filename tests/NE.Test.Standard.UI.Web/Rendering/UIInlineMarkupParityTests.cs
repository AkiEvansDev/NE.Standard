using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Web.Abstractions.Html;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the inline-markup parity check; <c>Client/tests/inline-markup.test.ts</c> is the other,
/// and both execute against <c>Client/tests/inline-markup-corpus.json</c>.
/// </summary>
public sealed class UIInlineMarkupParityTests
{
    private sealed record CorpusSegment(string Text, int Styles, string? Url, string? Icon = null, string? Fold = null);

    private sealed record CorpusCase(string Name, string Input, CorpusSegment[] Segments, bool Autolinks);

    public static TheoryData<string> CaseNames
    {
        get
        {
            TheoryData<string> data = [];

            foreach (CorpusCase corpusCase in ReadCorpus())
                data.Add(corpusCase.Name);

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ParseShouldMatchTheCorpus(string name)
    {
        CorpusCase corpusCase = ReadCorpus().Single(entry => entry.Name == name);

        IReadOnlyList<UIInlineSegment> actual = UIInlineMarkup.Parse(corpusCase.Input, corpusCase.Autolinks);

        Assert.Equal(
            corpusCase.Segments.Select(segment => (segment.Text, segment.Styles, segment.Url, segment.Icon, segment.Fold)),
            actual.Select(segment => (segment.Text, (int)segment.Styles, segment.Url, segment.Icon, segment.Fold)));
    }

    /// <summary>The shapes that must never regress are named here rather than left to whoever edits the corpus.</summary>
    [Theory]
    [InlineData("[click](javascript:alert(1))")]
    [InlineData("[x](data:text/html,<script>)")]
    [InlineData("[x](vbscript:msgbox)")]
    [InlineData("[x](JavaScript:alert(1))")]
    public void UnsafeSchemesShouldNeverBecomeLinks(string input)
    {
        foreach (UIInlineSegment segment in UIInlineMarkup.Parse(input))
            Assert.Null(segment.Url);
    }

    [Theory]
    [InlineData("3 * 4 = 12")]
    [InlineData("deploy_log_file")]
    [InlineData("a ~ b")]
    [InlineData("**unclosed")]
    [InlineData("a * b * c")]
    public void ProseShouldStayProse(string input)
        => Assert.Equal(input, UIInlineMarkup.ToPlainText(input));

    [Theory]
    [InlineData("see https://nova.dev/__a__ now")]
    [InlineData("(at https://nova.dev/x_(y)).")]
    public void PlainTextKeepsAnAddressReadAsALinkAsItIsWritten(string input)
        => Assert.Equal(input, UIInlineMarkup.ToPlainText(input, autolinks: true));

    [Fact]
    public void AFoldReadsAddressesWhereItsSentenceDoes()
    {
        UIInlineSegment fold = Assert.Single(UIInlineMarkup.Parse("[More]{at https://nova.dev}", autolinks: true));

        Assert.Contains(UIInlineMarkup.Parse(fold.Text, autolinks: true), segment => segment.Url == "https://nova.dev");
        Assert.Equal("More at https://nova.dev", UIInlineMarkup.ToPlainText("[More]{at https://nova.dev}", autolinks: true));
    }

    [Fact]
    public void PlainTextReadsAFoldUnfolded()
        => Assert.Equal("Frozen. Why? The branch is re-cut, and how by the pipeline.", UIInlineMarkup.ToPlainText("Frozen. [Why?]{The **branch** is re-cut, [and how]{by the pipeline}.}"));

    [Fact]
    public void MarksLeftOpenCostASinglePass()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        foreach (var input in new[] { new string('[', 200_000), string.Concat(Enumerable.Repeat("https://a ", 50_000)), string.Concat(Enumerable.Repeat("(http://", 50_000)), string.Concat(Enumerable.Repeat("(http://a.b", 30_000)), string.Concat(Enumerable.Repeat("[a](", 50_000)), string.Concat(Enumerable.Repeat("**a ", 50_000)), string.Concat(Enumerable.Repeat("[a]{", 50_000)) })
            _ = UIInlineMarkup.Parse(input, autolinks: true);

        // Linear: a few milliseconds each. The quadratic scan this guards against took minutes on the same inputs.
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void FoldsNestedPastTheCapReadAsTextInsteadOfRecursing()
    {
        const int Depth = 20_000;

        var input = string.Concat(Enumerable.Repeat("[a]{", Depth)) + "x" + new string('}', Depth);

        Assert.EndsWith("x" + new string('}', Depth - 8), UIInlineMarkup.ToPlainText(input), StringComparison.Ordinal);
    }

    [Fact]
    public void EscapeShouldSurviveTheRoundTrip()
    {
        const string Raw = "100% *literal* [text](x) __here__ [a]{b}";

        Assert.Equal(Raw, UIInlineMarkup.ToPlainText(UIInlineMarkup.Escape(Raw)));
        Assert.False(UIInlineMarkup.HasMarkup(UIInlineMarkup.Escape(Raw)));
    }

    [Fact]
    public void EscapeShouldMatchTheCorpusAndReadBackAsTheValue()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(CorpusPath()));
        JsonElement cases = document.RootElement.GetProperty("escape");

        Assert.NotEqual(0, cases.GetArrayLength());

        foreach (JsonElement escapeCase in cases.EnumerateArray())
        {
            var input = escapeCase.GetProperty("input").GetString() ?? string.Empty;
            var escaped = escapeCase.GetProperty("escaped").GetString() ?? string.Empty;

            Assert.Equal(escaped, UIInlineMarkup.Escape(input));
            Assert.Equal(input, UIInlineMarkup.ToPlainText(escaped));
        }
    }

    [Fact]
    public void ALinkOpensBesideThePageWhenTheBrowserReadsItAsLeavingTheApplication()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(CorpusPath()));
        JsonElement links = document.RootElement.GetProperty("externalLinks");

        Assert.NotEqual(0, links.GetArrayLength());

        foreach (JsonElement link in links.EnumerateArray())
        {
            var url = link.GetProperty("url").GetString();

            Assert.True(link.GetProperty("external").GetBoolean() == WebUrlSafety.IsExternalLink(url), $"'{url}' is judged the other way.");
        }
    }

    private static string CorpusPath()
        => RepositoryPaths.SharedFile("inline-markup-corpus.json");

    private static CorpusCase[] ReadCorpus()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(CorpusPath()));

        List<CorpusCase> cases = [];

        foreach (JsonElement element in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            List<CorpusSegment> segments = [];

            foreach (JsonElement segment in element.GetProperty("segments").EnumerateArray())
            {
                segments.Add(new CorpusSegment(
                    segment.GetProperty("text").GetString() ?? string.Empty,
                    segment.GetProperty("styles").GetInt32(),
                    segment.GetProperty("url").ValueKind == JsonValueKind.Null ? null : segment.GetProperty("url").GetString(),
                    // Optional in the corpus: a case that leaves them out means "no icon", "no fold", not "unspecified".
                    segment.TryGetProperty("icon", out JsonElement icon) && icon.ValueKind != JsonValueKind.Null ? icon.GetString() : null,
                    segment.TryGetProperty("fold", out JsonElement fold) && fold.ValueKind != JsonValueKind.Null ? fold.GetString() : null
                ));
            }

            cases.Add(new CorpusCase(
                element.GetProperty("name").GetString() ?? string.Empty,
                element.GetProperty("input").GetString() ?? string.Empty,
                [.. segments],
                element.TryGetProperty("autolinks", out JsonElement autolinks) && autolinks.GetBoolean()
            ));
        }

        Assert.NotEmpty(cases);

        return [.. cases];
    }
}
