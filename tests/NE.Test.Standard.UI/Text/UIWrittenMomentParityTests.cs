using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Primitives.Text;
using Xunit;

namespace NE.Test.Standard.UI.Text;

/// <summary>
/// The server half of the written-moment parity check; the client half is <c>Client/tests/temporal-format.test.ts</c>, and both read
/// <c>Client/tests/written-moment-corpus.json</c>.
/// </summary>
public sealed class UIWrittenMomentParityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (MomentCase corpusCase in ReadCorpus().Cases)
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void AMomentShouldReadTheSameOnBothSides(string name)
    {
        MomentCase corpusCase = ReadCorpus().Cases.Single(entry => entry.Name == name);
        var read = UIWrittenMoment.TryRead(corpusCase.Text, out DateTime moment);

        Assert.Equal(corpusCase.Expected is not null, read);

        if (corpusCase.Expected is not WrittenFields expected)
            return;

        Assert.Equal(new DateTime(expected.Year, expected.Month, expected.Day, expected.Hour, expected.Minute, expected.Second, expected.Millisecond, DateTimeKind.Unspecified), moment);
        Assert.Equal(DateTimeKind.Unspecified, moment.Kind);
    }

    [Fact]
    public void NoTextNamesNoMoment()
        => Assert.False(UIWrittenMoment.TryRead(null, out _));

    private static MomentCorpus ReadCorpus()
    {
        MomentCorpus? corpus = JsonSerializer.Deserialize<MomentCorpus>(File.ReadAllText(RepositoryPaths.SharedFile("written-moment-corpus.json")), JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus;
    }

    private sealed class MomentCorpus
    {
        public List<MomentCase> Cases { get; set; } = [];
    }

    private sealed class MomentCase
    {
        public string Name { get; set; } = "";
        public string Text { get; set; } = "";
        public WrittenFields? Expected { get; set; }
    }

    private sealed class WrittenFields
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public int Day { get; set; }
        public int Hour { get; set; }
        public int Minute { get; set; }
        public int Second { get; set; }
        public int Millisecond { get; set; }
    }
}
