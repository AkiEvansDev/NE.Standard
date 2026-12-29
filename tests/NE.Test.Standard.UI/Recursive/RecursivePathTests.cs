using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class RecursivePathTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("Title", "Title")]
    [InlineData("Child.Leaf.Value", "Child.Leaf.Value")]
    [InlineData("Items[0].Title", "Items[0].Title")]
    [InlineData("Items[item].Title", "Items[\"item\"].Title")]
    [InlineData("Items[\"item.with.dots\"].Title", "Items[\"item.with.dots\"].Title")]
    [InlineData("Items[\"0\"].Title", "Items[\"0\"].Title")]
    [InlineData("Items[\"a\\\"b\"].Title", "Items[\"a\\\"b\"].Title")]
    [InlineData("Items[0][1].Title", "Items[0][1].Title")]
    [InlineData("Items[\"a\"][0].Title", "Items[\"a\"][0].Title")]
    [InlineData("Items[+1].Title", "Items[\"+1\"].Title")]
    [InlineData("Items[ 1 ].Title", "Items[\" 1 \"].Title")]
    [InlineData("Items[-a].Title", "Items[\"-a\"].Title")]
    public void ParseShouldRoundTripValidPaths(string path, string expected)
    {
        RecursivePath parsed = RecursivePath.Parse(path);

        Assert.Equal(expected, parsed.ToString());
    }

    [Fact]
    public void AppendShouldCreateExpectedPath()
    {
        RecursivePath path = RecursivePath.Empty
            .AppendProperty("Items")
            .AppendKey("item-1")
            .AppendProperty("Title");

        Assert.Equal("Items[\"item-1\"].Title", path.ToString());
        Assert.Equal(3, path.Count);
        Assert.Equal(PathSegmentKind.Property, path[0].Kind);
        Assert.Equal(PathSegmentKind.Key, path[1].Kind);
        Assert.Equal(PathSegmentKind.Property, path[2].Kind);
    }

    [Fact]
    public void EqualsShouldUseSegments()
    {
        RecursivePath left = RecursivePath.Parse("Items[\"item-1\"].Title");
        RecursivePath right = RecursivePath.Empty
            .AppendProperty("Items")
            .AppendKey("item-1")
            .AppendProperty("Title");

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Theory]
    [InlineData(".Items")]
    [InlineData("Items.")]
    [InlineData("Items..Title")]
    [InlineData("Items[")]
    [InlineData("Items[]")]
    [InlineData("Items[-1]")]
    [InlineData("Items[\"unterminated]")]
    [InlineData("Items[\"bad\"")]
    [InlineData("Items[\"bad\"bad")]
    [InlineData("Items[\"\"].Title")]
    [InlineData("Items.[0]")]
    [InlineData("Items[0]Title")]
    public void ParseShouldRejectInvalidPaths(string path)
        => _ = Assert.Throws<FormatException>(() => RecursivePath.Parse(path));

    [Fact]
    public void SkipShouldDropTheLeadingSegments()
    {
        RecursivePath path = RecursivePath.Parse("Items[\"item-1\"].Title");

        Assert.Equal(RecursivePath.Parse("Title"), path.Skip(2));
        Assert.Same(path, path.Skip(0));
        Assert.Equal(RecursivePath.Empty, path.Skip(path.Count));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => path.Skip(path.Count + 1));
    }

    [Fact]
    public void FromExpressionShouldBuildPropertyAndIndexerPaths()
    {
        var capturedIndex = 2;
        var shortIndex = (short)1;
        var longIndex = 3L;
        SampleStep step = SampleStep.Second;
        ImplicitKey implicitKey = new("beta");
        object boxedKey = "gamma";
        var capturedKey = "alpha";

        Assert.Equal("", RecursivePath.FromExpression<SampleRoot>(r => r).ToString());
        Assert.Equal("Count", RecursivePath.FromExpression<SampleRoot>(r => r.Count).ToString());
        Assert.Equal("Child.Title", RecursivePath.FromExpression<SampleRoot>(r => ((DerivedLeaf)r.Child).Title).ToString());
        Assert.Equal("Array[0].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Array[0].Title).ToString());
        Assert.Equal("Items[2].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Items[capturedIndex].Title).ToString());
        Assert.Equal("Items[1].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Items[shortIndex].Title).ToString());
        Assert.Equal("Items[3].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Items[(int)longIndex].Title).ToString());
        Assert.Equal("Items[1].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Items[(int)step].Title).ToString());
        Assert.Equal("Map[\"alpha\"].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Map[capturedKey].Title).ToString());
        Assert.Equal("Map[\"beta\"].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Map[implicitKey].Title).ToString());
        Assert.Equal("Map[\"gamma\"].Title", RecursivePath.FromExpression<SampleRoot>(r => r.Map[(boxedKey as string)!].Title).ToString());
    }

    [Fact]
    public void FromExpressionShouldRejectNonPathExpressions()
    {
        _ = Assert.Throws<ArgumentException>(() => RecursivePath.FromExpression<SampleRoot>(r => r.Child.ToString()));
        _ = Assert.Throws<ArgumentException>(() => RecursivePath.FromExpression<SampleRoot>(r => r.Items[r.Count].Title));
        _ = Assert.Throws<ArgumentException>(() => RecursivePath.FromExpression<SampleRoot>(r => r.Items[r is object ? 0 : 1].Title));
        _ = Assert.Throws<ArgumentException>(() => RecursivePath.FromExpression<SampleRoot>(r => r.Map[new[] { r.Key }[0]].Title));
        _ = Assert.Throws<ArgumentException>(() => RecursivePath.FromExpression<SampleRoot>(_ => "constant"));
    }

    private enum SampleStep
    {
        First = 0,
        Second = 1
    }

    private readonly record struct ImplicitKey(string Value)
    {
        public static implicit operator string(ImplicitKey key) => key.Value;
    }

    private class SampleLeaf
    {
        public string Title { get; set; } = string.Empty;
    }

    private sealed class DerivedLeaf : SampleLeaf;

    private sealed class SampleRoot
    {
        public int Count { get; set; }
        public string Key { get; set; } = "k";
        public SampleLeaf Child { get; set; } = new();
        public SampleLeaf[] Array { get; set; } = [];
        public List<SampleLeaf> Items { get; set; } = [];
        public Dictionary<string, SampleLeaf> Map { get; set; } = [];
    }
}
