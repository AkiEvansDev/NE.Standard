using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// The server half of the size parity check: a component's <c>Fill</c> is the parent's room less its own margins on that axis, and its
/// margin carries its sides summed for that room; a scroller's padding carries the overlay bar's room past it.
/// <c>Client/tests/fill-size.test.ts</c> is the other, and both read
/// <c>Client/tests/layout-size-corpus.json</c>.
/// </summary>
public sealed class WebCssValuesFillTests
{
    public static TheoryData<int> SizeIndexes()
        => Indexes(ReadCorpus().Sizes.Count);

    public static TheoryData<int> SumIndexes()
        => Indexes(ReadCorpus().ThicknessSums.Count);

    public static TheoryData<int> PaddingIndexes()
        => Indexes(ReadCorpus().Paddings.Count);

    [Theory]
    [MemberData(nameof(SizeIndexes))]
    public void ASizeIsWrittenAsTheCorpusSays(int index)
    {
        SizeCase size = ReadCorpus().Sizes[index];
        UILayoutLength length = new(Enum.Parse<UILayoutLengthKind>(size.Kind), size.Value);

        Assert.Equal(size.Css, WebCssValues.ResponsiveSize(length, Axis(size.Axis)));
    }

    [Theory]
    [MemberData(nameof(SumIndexes))]
    public void AMarginsSidesAreSummedAsTheCorpusSays(int index)
    {
        SumCase sum = ReadCorpus().ThicknessSums[index];

        Assert.Equal(sum.Css, WebCssValues.ThicknessSum(new UIThickness(sum.Left, sum.Top, sum.Right, sum.Bottom), Axis(sum.Axis)));
    }

    [Theory]
    [MemberData(nameof(PaddingIndexes))]
    public void APaddingYieldsToTheBarsRoomAsTheCorpusSays(int index)
    {
        SumCase padding = ReadCorpus().Paddings[index];

        Assert.Equal(padding.Css, WebCssValues.Padding(new UIThickness(padding.Left, padding.Top, padding.Right, padding.Bottom)));
    }

    [Fact]
    public void APlainLengthStillFillsTheWholeRoom()
        => Assert.Equal("100%", WebCssValues.ResponsiveLayoutLength(UILayoutLength.Fill()));

    private static UIOrientation Axis(string axis)
        => axis == "horizontal" ? UIOrientation.Horizontal : UIOrientation.Vertical;

    private static TheoryData<int> Indexes(int count)
    {
        TheoryData<int> indexes = [];

        for (var i = 0; i < count; i++)
            indexes.Add(i);

        return indexes;
    }

    private static SizeCorpus ReadCorpus()
    {
        var json = File.ReadAllText(RepositoryPaths.SharedFile("layout-size-corpus.json"));
        SizeCorpus? corpus = JsonSerializer.Deserialize<SizeCorpus>(json, JsonOptions);

        Assert.NotNull(corpus);
        Assert.NotEmpty(corpus.Sizes);
        Assert.NotEmpty(corpus.ThicknessSums);
        Assert.NotEmpty(corpus.Paddings);

        return corpus;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed class SizeCorpus
    {
        public List<SizeCase> Sizes { get; set; } = [];

        public List<SumCase> ThicknessSums { get; set; } = [];

        public List<SumCase> Paddings { get; set; } = [];
    }

    private sealed class SizeCase
    {
        public string Kind { get; set; } = "";

        public double Value { get; set; }

        public string Axis { get; set; } = "";

        public string Css { get; set; } = "";
    }

    private sealed class SumCase
    {
        public double Left { get; set; }

        public double Top { get; set; }

        public double Right { get; set; }

        public double Bottom { get; set; }

        public string Axis { get; set; } = "";

        public string Css { get; set; } = "";
    }
}
