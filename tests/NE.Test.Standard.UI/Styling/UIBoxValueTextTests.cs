using NE.Standard.UI.Abstractions.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>The two box-shaped style values read back as CSS writes them, collapsed where the sides repeat.</summary>
public sealed class UIBoxValueTextTests
{
    [Fact]
    public void UniformThicknessReadsAsOneNumber()
        => Assert.Equal("4", UIThickness.Uniform(4).ToString());

    [Fact]
    public void SymmetricThicknessReadsAsVerticalThenHorizontal()
        => Assert.Equal("4 8", UIThickness.Symmetric(horizontal: 8, vertical: 4).ToString());

    [Fact]
    public void FourSidedThicknessReadsClockwiseFromTop()
        => Assert.Equal("20 24 4 24", UIThickness.All(left: 24, top: 20, right: 24, bottom: 4).ToString());

    [Fact]
    public void UniformCornerRadiusReadsAsOneNumber()
        => Assert.Equal("6", UICornerRadius.Uniform(6).ToString());

    [Fact]
    public void FourCorneredRadiusReadsClockwiseFromTopLeft()
        => Assert.Equal("1 2 3 4", new UICornerRadius(1, 2, 3, 4).ToString());

    [Fact]
    public void AspectRatioReadsAsRatioOrAuto()
    {
        Assert.Equal("1 / 1", UIAspectRatio.Square.ToString());
        Assert.Equal("16 / 9", UIAspectRatio.Of(16, 9).ToString());
        Assert.Equal("Auto", UIAspectRatio.Auto().ToString());
    }
}
