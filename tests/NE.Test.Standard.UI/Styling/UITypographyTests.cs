using System;
using NE.Standard.UI.Abstractions.Styling.Theme;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>
/// A font family name never needs a control character or any of <c>&lt; &gt; { } ; " '</c>; a cap height is a share of the size,
/// above 0 and below 1.
/// </summary>
public sealed class UITypographyTests
{
    [Fact]
    public void ValidateAcceptsAnOrdinaryFontFamily()
        => new UITypography { FontFamily = "Geist, sans-serif" }.Validate();

    [Fact]
    public void ValidateRefusesAngleBracketsInFontFamily()
        => Assert.Throws<InvalidOperationException>(() => new UITypography { FontFamily = "<script>" }.Validate());

    [Fact]
    public void ValidateRefusesASemicolonInFontFamily()
        => Assert.Throws<InvalidOperationException>(() => new UITypography { FontFamily = "Geist;drop" }.Validate());

    [Theory]
    [InlineData(",")]
    [InlineData(" , ,")]
    public void ValidateRefusesAFontFamilyListThatNamesNoFamily(string fontFamily)
        => Assert.Throws<InvalidOperationException>(() => new UITypography { FontFamily = fontFamily }.Validate());

    [Fact]
    public void ValidateRefusesAControlCharacterInFontFamily()
        => Assert.Throws<InvalidOperationException>(() => new UITypography { FontFamily = "Geist" + (char)1 }.Validate());

    [Fact]
    public void ValidateAcceptsAnotherFacesCapHeight()
        => new UITypography { FontFamily = "Georgia", CapHeight = 0.69 }.Validate();

    [Theory]
    [InlineData(0d)]
    [InlineData(1d)]
    [InlineData(double.PositiveInfinity)]
    public void ValidateRefusesACapHeightOutsideTheSize(double capHeight)
        => Assert.Throws<InvalidOperationException>(() => new UITypography { CapHeight = capHeight }.Validate());
}
