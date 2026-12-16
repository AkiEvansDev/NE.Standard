using NE.Standard.UI.Abstractions.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>A responsive value read one tier at a time: its own value there, and the value in force there.</summary>
public sealed class UIResponsiveTests
{
    private static readonly UIResponsive<int> Spacing = UIResponsive<int>.Create(4, md: 8, xxl: 12);

    [Fact]
    public void ATierGivesItsOwnValueOrNothing()
    {
        Assert.Equal(4, Spacing.Get(UIResponsiveTier.Base));
        Assert.Null(Spacing.Get(UIResponsiveTier.Sm));
        Assert.Equal(8, Spacing.Get(UIResponsiveTier.Md));
        Assert.Null(Spacing.Get(UIResponsiveTier.Xl));
        Assert.Equal(12, Spacing.Get(UIResponsiveTier.Xxl));
    }

    [Fact]
    public void ATierResolvesToTheNearestNarrowerOneSet()
    {
        Assert.Equal(4, Spacing.Resolve(UIResponsiveTier.Sm));
        Assert.Equal(8, Spacing.Resolve(UIResponsiveTier.Md));
        Assert.Equal(8, Spacing.Resolve(UIResponsiveTier.Xl));
        Assert.Equal(12, Spacing.Resolve(UIResponsiveTier.Xxl));
        Assert.Equal(4, UIResponsive<int>.FromValue(4).Resolve(UIResponsiveTier.Xxl));
    }

    [Fact]
    public void ItReadsAsItsTiers()
        => Assert.Equal("4 md:8 xxl:12", Spacing.ToString());
}
