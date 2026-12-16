using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// The stylesheet holds what a grid can hold — a star's floor, a content track's floor or ceiling — and the rest of a
/// track's bounds travel on the container for the splitter's clamp.
/// </summary>
public sealed class WebCssValuesGridUnitTests
{
    [Fact]
    public void AStarsFloorIsTheMinmaxFloor()
        => Assert.Equal("minmax(160px, 2fr)", WebCssValues.GridUnit(UIGridUnit.Star(2, min: 160)));

    [Fact]
    public void AStarsCeilingIsNotWritten()
        => Assert.Equal("minmax(0, 1fr)", WebCssValues.GridUnit(UIGridUnit.Star(max: 400)));

    [Fact]
    public void AFixedTrackIsItsPixelsWhateverItsBounds()
        => Assert.Equal("220px", WebCssValues.GridUnit(UIGridUnit.Absolute(220, min: 160, max: 420)));

    [Fact]
    public void AContentTrackWithACeilingAloneIsFitContent()
        => Assert.Equal("fit-content(300px)", WebCssValues.GridUnit(UIGridUnit.Auto(max: 300)));

    [Fact]
    public void AContentTrackWithAFloorKeepsMinmax()
    {
        Assert.Equal("minmax(80px, auto)", WebCssValues.GridUnit(UIGridUnit.Auto(min: 80)));
        Assert.Equal("minmax(80px, auto)", WebCssValues.GridUnit(UIGridUnit.Auto(min: 80, max: 300)));
    }

    [Fact]
    public void TrackLimitsNameEveryBoundedTrackOneBased()
    {
        UIGridUnit[] units = [UIGridUnit.Absolute(220, min: 160, max: 420), UIGridUnit.Auto(), UIGridUnit.Star(max: 300)];

        Assert.Equal("1:160:420 3::300", WebCssValues.GridTrackLimits(units));
    }

    [Fact]
    public void TrackLimitsAreEmptyWhereNoTrackIsBounded()
        => Assert.Equal(string.Empty, WebCssValues.GridTrackLimits([UIGridUnit.Star(), UIGridUnit.Auto()]));

    [Fact]
    public void ResponsiveTrackLimitsAppendOnlyWiderTiersWhoseBoundsDiffer()
    {
        UIResponsive<UIGridUnit>[] uniform = [UIGridUnit.Absolute(220, min: 160, max: 420), UIGridUnit.Auto()];
        UIResponsive<UIGridUnit>[] tiered =
        [
            UIResponsive<UIGridUnit>.Create(UIGridUnit.Star(), xl: UIGridUnit.Absolute(240, min: 180, max: 420)),
            UIResponsive<UIGridUnit>.Create(UIGridUnit.Auto())
        ];

        Assert.Equal("1:160:420", WebCssValues.ResponsiveGridTrackLimits(uniform));
        Assert.Equal("|xl=1:180:420", WebCssValues.ResponsiveGridTrackLimits(tiered));
    }

    public static TheoryData<string> CorpusCaseNames()
    {
        TheoryData<string> names = [];

        foreach (GridTrackCase corpusCase in ReadCorpus())
            names.Add(corpusCase.Name);

        return names;
    }

    /// <summary>
    /// The server's track is the corpus's CSS, which <c>Client/tests/grid-track-corpus.test.ts</c> holds the client's converter and
    /// the splitter's reading to: three ports of one syntax, so a form one writes and another cannot read fails here.
    /// </summary>
    [Theory]
    [MemberData(nameof(CorpusCaseNames))]
    public void ATrackIsWrittenAsTheCorpusSays(string name)
    {
        GridTrackCase corpusCase = ReadCorpus().Find(candidate => candidate.Name == name)!;
        GridTrackUnit unit = corpusCase.Unit;
        UIGridUnit track = unit.Unit switch
        {
            "Star" => UIGridUnit.Star(unit.Value ?? 1d, unit.MinValue, unit.MaxValue),
            "Absolute" => UIGridUnit.Absolute(unit.Value ?? 0d, unit.MinValue, unit.MaxValue),
            "Auto" => UIGridUnit.Auto(unit.MinValue, unit.MaxValue),
            _ => throw new InvalidOperationException($"The corpus names an unknown unit '{unit.Unit}'.")
        };

        Assert.Equal(corpusCase.Css, WebCssValues.GridUnit(track));
    }

    private static List<GridTrackCase> ReadCorpus()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("grid-track-corpus.json"));
        GridTrackCorpus? corpus = JsonSerializer.Deserialize<GridTrackCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Cases);

        return corpus.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class GridTrackCorpus
    {
        public List<GridTrackCase> Cases { get; set; } = [];
    }

    private sealed class GridTrackCase
    {
        public string Name { get; set; } = "";

        public GridTrackUnit Unit { get; set; } = new();

        public string Css { get; set; } = "";
    }

    private sealed class GridTrackUnit
    {
        public string Unit { get; set; } = "";

        public double? Value { get; set; }

        public double? MinValue { get; set; }

        public double? MaxValue { get; set; }
    }
}
