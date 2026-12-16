using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Primitives.Constants;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the file-glyph parity check; <c>Client/tests/file-glyphs.test.ts</c> is the other, and both read
/// <c>Client/tests/file-glyph-corpus.json</c>.
/// </summary>
public sealed class UIFileGlyphsParityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static TheoryData<string, string, string> Cases()
    {
        TheoryData<string, string, string> cases = [];

        foreach (FileGlyphCase corpusCase in ReadCorpus())
            cases.Add(corpusCase.Name, corpusCase.Type, corpusCase.Glyph);

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void BothSidesShouldShowAFileByTheSameGlyph(string name, string type, string glyph)
        => Assert.Equal(glyph, UIFileGlyphs.For(name, type));

    [Fact]
    public void EveryGlyphTheCorpusAnswersIsOneTheFaceHas()
    {
        HashSet<string> glyphs = [.. typeof(UIGlyphs).GetFields().Where(static field => field.IsLiteral).Select(static field => (string)field.GetValue(null)!)];

        Assert.All(ReadCorpus(), corpusCase => Assert.Contains(corpusCase.Glyph, glyphs));
    }

    private static List<FileGlyphCase> ReadCorpus()
    {
        var path = RepositoryPaths.SharedFile("file-glyph-corpus.json");
        FileGlyphCorpus? corpus = JsonSerializer.Deserialize<FileGlyphCorpus>(File.ReadAllText(path), JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private sealed class FileGlyphCorpus
    {
        public List<FileGlyphCase> Cases { get; set; } = [];
    }

    private sealed class FileGlyphCase
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string Glyph { get; set; } = "";
    }
}
