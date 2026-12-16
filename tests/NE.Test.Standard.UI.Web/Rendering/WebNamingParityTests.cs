using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the kebab-case parity check; <c>Client/tests/kebab-case.test.ts</c> is the other, and
/// both read <c>Client/tests/kebab-case-corpus.json</c>.
/// </summary>
public sealed class WebNamingParityTests
{
    public static TheoryData<string> CaseInputs()
    {
        TheoryData<string> inputs = [];

        foreach (KebabCase corpusCase in ReadCorpus())
            inputs.Add(corpusCase.Input);

        return inputs;
    }

    [Theory]
    [MemberData(nameof(CaseInputs))]
    public void BothSidesShouldSpellTheCorpusTheSameWay(string input)
    {
        KebabCase corpusCase = ReadCorpus().Single(entry => entry.Input == input);

        Assert.Equal(corpusCase.Expected, WebNaming.ToKebabCase(input));
    }

    private static List<KebabCase> ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        KebabCorpus? corpus = JsonSerializer.Deserialize<KebabCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath()
        => RepositoryPaths.SharedFile("kebab-case-corpus.json");

    private sealed class KebabCorpus
    {
        public List<KebabCase> Cases { get; set; } = [];
    }

    private sealed class KebabCase
    {
        public string Input { get; set; } = "";
        public string Expected { get; set; } = "";
    }
}
