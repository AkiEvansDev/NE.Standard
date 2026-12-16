using System;
using System.Globalization;
using NE.Standard.UI.Abstractions.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Styling;

/// <summary>A track's floor and ceiling are carried on every kind of track, and a fixed track has to lie between its own.</summary>
public sealed class UIGridUnitTests
{
    [Fact]
    public void StarCarriesItsBounds()
    {
        UIGridUnit unit = UIGridUnit.Star(2, min: 160, max: 420);

        unit.Validate();

        Assert.True(unit.HasBounds);
        Assert.Equal("2* [160..420]", unit.ToString());
    }

    [Fact]
    public void AbsoluteWithinItsBoundsIsValid()
        => UIGridUnit.Absolute(220, min: 160, max: 420).Validate();

    [Fact]
    public void AbsoluteOutsideItsBoundsIsRefused()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIGridUnit.Absolute(100, min: 160).Validate());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIGridUnit.Absolute(500, max: 420).Validate());
    }

    [Fact]
    public void AFloorAboveTheCeilingIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIGridUnit.Star(1, min: 400, max: 200).Validate());

    [Fact]
    public void ANegativeBoundIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIGridUnit.Auto(min: -1).Validate());

    [Fact]
    public void AnUnboundedTrackReadsAsItsSizeAlone()
    {
        Assert.Equal("1*", UIGridUnit.Star().ToString());
        Assert.Equal("220", UIGridUnit.Absolute(220).ToString());
        Assert.Equal("auto", UIGridUnit.Auto().ToString());
        Assert.False(UIGridUnit.Auto().HasBounds);
    }

    [Fact]
    public void AFractionalShareReadsTheSameInEveryCulture()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal("1.5* [10..20.5]", UIGridUnit.Star(1.5, min: 10, max: 20.5).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
