using System;
using NE.Standard.UI.Abstractions.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class RecursivePathTemplateTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData(".", 0)]
    [InlineData("Title", 0)]
    [InlineData("Items[].Title", 1)]
    [InlineData("Items[][].Title", 2)]
    [InlineData("Items[].Children[].Title", 2)]
    public void ParseShouldAcceptValidTemplates(string template, int parameterCount)
    {
        RecursivePathTemplate parsed = RecursivePathTemplate.Parse(template);

        Assert.Equal(parameterCount, parsed.ParameterCount);
    }

    [Fact]
    public void FromPathShouldConvertIndexesAndKeysToParameters()
    {
        RecursivePath path = RecursivePath.Parse("Items[\"item-1\"].Children[3].Title");

        (RecursivePathTemplate template, var parameters) = RecursivePathTemplate.FromPath(path);

        Assert.Equal("Items[].Children[].Title", template.Template);
        Assert.Equal(2, template.ParameterCount);
        Assert.Equal(["item-1", 3], parameters);
    }

    [Fact]
    public void ShapeComparerMatchesPathsByPropertiesAndSlotsAndParametersReadEachPathsOwn()
    {
        RecursivePath first = RecursivePath.Parse("Rows[\"a\"].Cells[1].Text");
        RecursivePath second = RecursivePath.Parse("Rows[7].Cells[\"b\"].Text");
        RecursivePath other = RecursivePath.Parse("Rows[\"a\"].Cells[1].Note");

        Assert.True(RecursivePathTemplate.ShapeComparer.Equals(first, second));
        Assert.Equal(RecursivePathTemplate.ShapeComparer.GetHashCode(first), RecursivePathTemplate.ShapeComparer.GetHashCode(second));
        Assert.False(RecursivePathTemplate.ShapeComparer.Equals(first, other));
        Assert.Equal(["a", 1], RecursivePathTemplate.GetParameters(first));
        Assert.Equal([7, "b"], RecursivePathTemplate.GetParameters(second));
    }

    [Fact]
    public void MaterializeShouldCreatePathFromParameters()
    {
        RecursivePathTemplate template = RecursivePathTemplate.Parse("Items[].Children[].Title");

        RecursivePath path = template.Materialize("item-1", 3);

        Assert.Equal("Items[\"item-1\"].Children[3].Title", path.ToString());
    }

    [Fact]
    public void MaterializeShouldRejectWrongParameterCount()
    {
        RecursivePathTemplate template = RecursivePathTemplate.Parse("Items[].Title");

        _ = Assert.Throws<ArgumentException>(() => template.Materialize());
        _ = Assert.Throws<ArgumentException>(() => template.Materialize("item-1", "extra"));
    }

    [Fact]
    public void MaterializeShouldRejectUnsupportedParameterType()
    {
        RecursivePathTemplate template = RecursivePathTemplate.Parse("Items[].Title");

        _ = Assert.Throws<ArgumentException>(() => template.Materialize(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(".Items")]
    [InlineData("Items.")]
    [InlineData("Items..Title")]
    [InlineData("Items[0]")]
    [InlineData("Items[item]")]
    [InlineData("Items[\"key\"]")]
    [InlineData("Items[")]
    [InlineData("Items.[]")]
    [InlineData("Items[]Title")]
    public void ParseShouldRejectInvalidTemplates(string template)
        => _ = Assert.Throws<FormatException>(() => RecursivePathTemplate.Parse(template));
}
