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
/// The server half of the number-format parity check; the client half is <c>Client/tests/number-format.test.ts</c>, and both
/// read <c>Client/tests/number-format-corpus.json</c>, whose expected texts .NET itself wrote from the packs in it.
/// </summary>
public sealed class NumberFormatParityTests
{
    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (NumberCase corpusCase in ReadCorpus().Cases)
            names.Add(corpusCase.Name);

        return names;
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void AFormatShouldRenderTheSameOnBothSides(string name)
    {
        NumberCorpus corpus = ReadCorpus();
        NumberCase corpusCase = corpus.Cases.Single(entry => entry.Name == name);
        UINumberCulturePack culture = corpus.Cultures[corpusCase.Culture];

        var real = double.Parse(corpusCase.Value, CultureInfo.InvariantCulture);

        // Every value is the double's, as the client reads it; one a decimal holds is the decimal's too.
        if (decimal.TryParse(corpusCase.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && (double)value == real)
            Assert.Equal(corpusCase.Expected, WebNumberFormat.Format(value, corpusCase.Format, culture));

        Assert.Equal(corpusCase.Expected, WebNumberFormat.Format(real, corpusCase.Format, culture));
    }

    [Fact]
    public void APackReadsBackAsTheCultureItCameFrom()
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("de-DE");
        UINumberCulturePack pack = UINumberCulturePack.FromCulture(culture);

        Assert.Equal(culture.NumberFormat.NumberDecimalSeparator, pack.DecimalSeparator);
        Assert.Equal(1234567.891m.ToString("N2", culture), WebNumberFormat.Format(1234567.891m, "N2", pack));
        Assert.Equal((-1234.5m).ToString("C", culture), WebNumberFormat.Format(-1234.5m, "C", pack));
    }

    /// <summary>A pack's formatting is built once and kept by the pack: a copy with another symbol, a money column's, writes its own.</summary>
    [Fact]
    public void APackCopiedWithAnotherSymbolFormatsByItsOwn()
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("de-DE");
        UINumberCulturePack pack = UINumberCulturePack.FromCulture(culture);
        var original = WebNumberFormat.Format(-1234.5m, "C", pack);
        UINumberCulturePack euro = pack with { CurrencySymbol = "EUR" };

        Assert.Equal((-1234.5m).ToString("C", culture), original);
        Assert.Equal((-1234.5m).ToString("C", euro.ToNumberFormatInfo()), WebNumberFormat.Format(-1234.5m, "C", euro));
        Assert.Contains("EUR", WebNumberFormat.Format(-1234.5, "C", euro), StringComparison.Ordinal);
        Assert.Equal(original, WebNumberFormat.Format(-1234.5m, "C", pack));
    }

    /// <summary>The wire carries a NaN or an infinity as null, so the first paint writes it as the page shows a null number: nothing.</summary>
    [Theory]
    [InlineData(double.NaN, null)]
    [InlineData(double.PositiveInfinity, "N2")]
    [InlineData(double.NegativeInfinity, "C")]
    public void ANumberJsonHasNoLiteralForIsNothing(double value, string? format)
        => Assert.Equal("", WebNumberFormat.Format(value, format, UINumberCulturePack.FromCulture(CultureInfo.InvariantCulture)));

    /// <summary>Past a long's range too, where a double on the client no longer holds every digit, so the corpus cannot carry it.</summary>
    [Fact]
    public void AnyDecimalFormatsAsAnInteger()
    {
        UINumberCulturePack pack = UINumberCulturePack.FromCulture(CultureInfo.InvariantCulture);

        Assert.Equal("79228162514264337593543950335", WebNumberFormat.Format(decimal.MaxValue, "D", pack));
        Assert.Equal("-0079228162514264337593543950335", WebNumberFormat.Format(decimal.MinValue, "D31", pack));
        Assert.Equal("9223372036854775809", WebNumberFormat.Format(9223372036854775808.5m, "D", pack));
        Assert.Equal("0", WebNumberFormat.Format(-0.4m, "D", pack));
    }

    [Fact]
    public void AFormatOutsideTheSubsetIsRefused()
    {
        UINumberCulturePack pack = UINumberCulturePack.FromCulture(CultureInfo.InvariantCulture);

        Assert.False(WebNumberFormat.IsSupported("E3"));
        Assert.False(WebNumberFormat.IsSupported("N123"));
        _ = Assert.Throws<ArgumentException>(() => WebNumberFormat.Format(1m, "#,##0.00", pack));
    }

    private static NumberCorpus ReadCorpus()
    {
        var json = File.ReadAllText(GetCorpusPath());
        NumberCorpus? corpus = JsonSerializer.Deserialize<NumberCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string GetCorpusPath()
        => RepositoryPaths.SharedFile("number-format-corpus.json");

    private sealed class NumberCorpus
    {
        public Dictionary<string, UINumberCulturePack> Cultures { get; set; } = [];

        public List<NumberCase> Cases { get; set; } = [];
    }

    private sealed class NumberCase
    {
        public string Name { get; set; } = "";

        public string Culture { get; set; } = "";

        public string Value { get; set; } = "";

        public string Format { get; set; } = "";

        public string Expected { get; set; } = "";
    }
}
