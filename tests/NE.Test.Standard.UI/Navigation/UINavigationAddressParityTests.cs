using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>
/// The server half of the query-parameters parity check; <c>Client/tests/query-parameters.test.ts</c> is the other, and both read
/// <c>Client/tests/query-parameters-corpus.json</c>.
/// </summary>
public sealed class UINavigationAddressParityTests
{
    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (QueryCase corpusCase in ReadCorpus())
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void BothPortsShouldReadTheCorpusTheSameWay(string name)
    {
        QueryCase corpusCase = ReadCorpus().Single(entry => entry.Name == name);
        UINavigationRequest request = UINavigationAddress.Parse("/items" + corpusCase.Search);

        Assert.Equal("/items", request.Route);
        Assert.Equal(ReadParameters(corpusCase.Parameters), request.Parameters?.ToDictionary(static pair => pair.Key, static pair => pair.Value));
    }

    [Fact]
    public void AnAddressFormatWroteReadsBackToItsParameters()
    {
        UINavigationRequest written = new() { Route = "/items", Parameters = new Dictionary<string, object?> { ["role"] = new[] { "db", "web" }, ["q"] = "a b+c" } };
        UINavigationRequest read = UINavigationAddress.Parse(UINavigationAddress.Format(written));

        Assert.Equal(["db", "web"], Assert.IsType<string[]>(read.Parameters!["role"]));
        Assert.Equal("a b+c", read.Parameters["q"]);
    }

    [Fact]
    public void AFragmentIsNoPartOfTheQuery()
        => Assert.Equal("1", UINavigationAddress.Parse("/items?id=1#details").Parameters!["id"]);

    private static Dictionary<string, object?>? ReadParameters(JsonElement element)
        => element.ValueKind == JsonValueKind.Null
            ? null
            : element.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.ValueKind == JsonValueKind.Array
                ? (object?)property.Value.EnumerateArray().Select(static value => value.GetString()).ToArray()
                : property.Value.GetString());

    private static List<QueryCase> ReadCorpus()
    {
        QueryCorpus? corpus = JsonSerializer.Deserialize<QueryCorpus>(File.ReadAllText(GetCorpusPath()), JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath([CallerFilePath] string testFilePath = "")
        => RepositoryPaths.SharedFile("query-parameters-corpus.json", testFilePath);

    private sealed class QueryCorpus
    {
        public List<QueryCase> Cases { get; set; } = [];
    }

    private sealed class QueryCase
    {
        public string Name { get; set; } = "";

        public string Search { get; set; } = "";

        public JsonElement Parameters { get; set; }
    }
}
