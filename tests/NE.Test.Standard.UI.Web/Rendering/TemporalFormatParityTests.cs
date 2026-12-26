using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The server half of the temporal-format parity check — a value formatted, a field's placeholder written, a day input's marked days
/// written; the client half is <c>Client/tests/temporal-format.test.ts</c>, and both read <c>Client/tests/temporal-format-corpus.json</c>.
/// </summary>
public sealed class TemporalFormatParityTests
{
    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (TemporalCase corpusCase in ReadCorpus().Cases)
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void AFormatShouldRenderTheSameOnBothSides(string name)
    {
        TemporalCorpus corpus = ReadCorpus();
        TemporalCase corpusCase = corpus.Cases.Single(entry => entry.Name == name);
        CulturePack pack = corpus.Cultures[corpusCase.Culture];
        UITemporalCulturePack culture = new(pack.MonthNames, pack.MonthGenitiveNames, pack.AbbreviatedMonthNames, pack.DayNames, pack.AbbreviatedDayNames, pack.AmDesignator, pack.PmDesignator);
        DateTime value = DateTime.ParseExact(corpusCase.Value, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

        Assert.Equal(corpusCase.Expected, WebTemporalFormat.Format(value, corpusCase.Format, culture));
    }

    public static TheoryData<string> PlaceholderNames()
    {
        TheoryData<string> names = [];

        foreach (PlaceholderCase corpusCase in ReadCorpus().Placeholders)
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(PlaceholderNames))]
    public void APlaceholderShouldReadTheSameOnBothSides(string name)
    {
        TemporalCorpus corpus = ReadCorpus();
        PlaceholderCase corpusCase = corpus.Placeholders.Single(entry => entry.Name == name);
        Letters letters = corpus.Letters[corpusCase.Letters];

        Assert.Equal(corpusCase.Expected, WebTemporalFormat.Placeholder(corpusCase.Format, new WebTemporalLetters(letters.Year, letters.Month, letters.Day, letters.Hour, letters.Minute, letters.Second)));
    }

    public static TheoryData<string> MarkedDaysNames()
    {
        TheoryData<string> names = [];

        foreach (MarkedDaysCase corpusCase in ReadCorpus().MarkedDays)
            names.Add(corpusCase.Name);

        return names;
    }

    /// <summary>A day input's marked days as the render writes them; the page's converter writes a pushed set the same way.</summary>
    [Theory]
    [MemberData(nameof(MarkedDaysNames))]
    public void MarkedDaysShouldReadTheSameOnBothSides(string name)
    {
        MarkedDaysCase corpusCase = ReadCorpus().MarkedDays.Single(entry => entry.Name == name);
        List<DateOnly> days = [.. corpusCase.Days.Select(static day => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture))];

        Assert.Equal(corpusCase.Expected, WebTemporalFormat.Days(days));
    }

    [Fact]
    public void TheFormatsOwnLettersAreTheInvariantOnes()
    {
        Letters letters = ReadCorpus().Letters["format"];

        Assert.Equal(WebTemporalLetters.Invariant, new WebTemporalLetters(letters.Year, letters.Month, letters.Day, letters.Hour, letters.Minute, letters.Second));
    }

    private static TemporalCorpus ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        TemporalCorpus? corpus = JsonSerializer.Deserialize<TemporalCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath()
        => RepositoryPaths.SharedFile("temporal-format-corpus.json");

    private sealed class TemporalCorpus
    {
        public Dictionary<string, CulturePack> Cultures { get; set; } = [];
        public List<TemporalCase> Cases { get; set; } = [];
        public Dictionary<string, Letters> Letters { get; set; } = [];
        public List<PlaceholderCase> Placeholders { get; set; } = [];
        public List<MarkedDaysCase> MarkedDays { get; set; } = [];
    }

    private sealed class MarkedDaysCase
    {
        public string Name { get; set; } = "";
        public List<string> Days { get; set; } = [];
        public string Expected { get; set; } = "";
    }

    private sealed class Letters
    {
        public string Year { get; set; } = "";
        public string Month { get; set; } = "";
        public string Day { get; set; } = "";
        public string Hour { get; set; } = "";
        public string Minute { get; set; } = "";
        public string Second { get; set; } = "";
    }

    private sealed class PlaceholderCase
    {
        public string Name { get; set; } = "";
        public string Letters { get; set; } = "";
        public string Format { get; set; } = "";
        public string Expected { get; set; } = "";
    }

    private sealed class CulturePack
    {
        public List<string> MonthNames { get; set; } = [];
        public List<string> MonthGenitiveNames { get; set; } = [];
        public List<string> AbbreviatedMonthNames { get; set; } = [];
        public List<string> DayNames { get; set; } = [];
        public List<string> AbbreviatedDayNames { get; set; } = [];
        public string AmDesignator { get; set; } = "";
        public string PmDesignator { get; set; } = "";
    }

    private sealed class TemporalCase
    {
        public string Name { get; set; } = "";
        public string Culture { get; set; } = "";
        public string Value { get; set; } = "";
        public string Format { get; set; } = "";
        public string Expected { get; set; } = "";
    }
}
