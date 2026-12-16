using System;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A range slider holds its band's two ends in order, apart by its least distance and inside its bounds at authoring time.</summary>
public sealed class RangeSliderAuthoringTests
{
    [Fact]
    public void ABandInOrderIsAccepted()
    {
        SliderComponent slider = new SliderComponent()
            .SetIsRange()
            .SetRange(0, 300)
            .SetValue(20)
            .SetEndValue(80);

        Assert.True(slider.IsRange);
        Assert.Equal(20m, slider.Value);
        Assert.Equal(80m, slider.EndValue);
    }

    [Fact]
    public void AnEndBelowTheStartIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetValue(50).SetEndValue(40));

    /// <summary>The start set after the end is checked against it, as the end set after the start is.</summary>
    [Fact]
    public void AStartAboveTheEndIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetEndValue(40).SetValue(50));

    [Fact]
    public void TheEndIsHeldToTheBounds()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetEndValue(120).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetEndValue(80).SetMax(60));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetEndValue(10).SetMin(20));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetEndValue(80).SetRange(0, 50));

        Assert.Equal(120m, new SliderComponent().SetIsRange().SetMax(200).SetEndValue(120).EndValue);
        Assert.Equal(120m, new SliderComponent().SetIsRange().SetEndValue(120).SetMax(200).EndValue);
    }

    [Fact]
    public void TheEndsAreHeldTheLeastDistanceApart()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetMinDistance(10).SetValue(20).SetEndValue(25));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetValue(20).SetEndValue(25).SetMinDistance(10));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetMinDistance(-1));

        Assert.Equal(30m, new SliderComponent().SetIsRange().SetMinDistance(10).SetValue(20).SetEndValue(30).EndValue);
    }

    [Fact]
    public void AnEndWithNoStartIsAccepted()
        => Assert.Equal(40m, new SliderComponent().SetIsRange().SetEndValue(40).EndValue);

    /// <summary>The track is only so long: a least distance past the bounds' span, set or unset, could never be kept.</summary>
    [Fact]
    public void TheLeastDistanceFitsTheTrack()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetMinDistance(120).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetRange(0, 20).SetMinDistance(30));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetMinDistance(30).SetRange(0, 20));

        Assert.Equal(100m, new SliderComponent().SetIsRange().SetMinDistance(100).MinDistance);
        Assert.Equal(120m, new SliderComponent().SetIsRange().SetMinDistance(120).SetMax(200).MinDistance);
    }

    /// <summary>The ends lie on a step counted from the minimum, as the page steps and the server's gate holds them.</summary>
    [Fact]
    public void TheEndsLieOnAStep()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetStep(5).SetValue(12).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(12).SetStep(5).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetIsRange().SetStep(5).SetEndValue(42).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetStep(5).SetValue(10).SetMin(2));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetStep(0));

        Assert.Equal(12m, new SliderComponent().SetMin(2).SetStep(5).SetValue(12).Value);
        Assert.Equal(12m, new SliderComponent().SetStep(5).SetValue(12).SetMin(2).Value);
        Assert.Equal(0.3m, new SliderComponent().SetStep(0.1m).SetValue(0.3m).Value);
    }

    /// <summary>A setter holds an end to a step once the minimum and step are set; unset defaults apply at the compile, after every setter has run.</summary>
    [Fact]
    public void AnEndIsHeldToTheDefaultStepOnlyAtTheCompile()
    {
        Assert.Equal(0.5m, new SliderComponent().SetValue(0.5m).SetStep(0.5m).Value);
        Assert.Equal(0.5m, new SliderComponent().SetValue(0.5m).SetStep(0.3m).SetMin(0.2m).Value);
        Assert.Equal(0.5m, new SliderComponent().SetIsRange().SetEndValue(0.5m).SetStep(0.25m).EndValue);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(0.5m).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetMin(0).SetValue(0.5m).SetStep(0.3m));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(0.5m).SetStep(0.3m).ValidateConfiguration());
    }

    /// <summary>A bound bound is the source's: no end, no least distance and no step is held to the default the page would draw unbound.</summary>
    [Fact]
    public void ABoundBoundHoldsNothingAtAuthoring()
    {
        SliderComponent wide = new SliderComponent().SetIsRange().BindMax("Ceiling").SetMinDistance(200).SetEndValue(500);

        Assert.Equal(200m, wide.MinDistance);
        wide.ValidateConfiguration();

        SliderComponent low = new SliderComponent().BindMin("Floor").SetStep(5).SetValue(-3);

        Assert.Equal(-3m, low.Value);
        low.ValidateConfiguration();

        SliderComponent valueFirst = new SliderComponent().SetValue(-5).BindMin("Floor");

        Assert.Equal(-5m, valueFirst.Value);
        valueFirst.ValidateConfiguration();

        new SliderComponent().BindStep("Increment").SetValue(0.5m).ValidateConfiguration();
    }

    /// <summary>The bound that is set still holds: a bound maximum leaves the minimum's own check in place.</summary>
    [Fact]
    public void AStaticBoundBesideABoundOneStillHolds()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().BindMax("Ceiling").SetMin(10).SetValue(5));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().BindMin("Floor").SetValue(150).ValidateConfiguration());
    }
}
