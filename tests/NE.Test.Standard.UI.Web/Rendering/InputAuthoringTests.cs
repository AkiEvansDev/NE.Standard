using System;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A range and its value are checked against each other whichever is set last, as the renderer draws them.</summary>
public sealed class InputAuthoringTests
{
    [Fact]
    public void AValueOutsideTheRangeIsRefusedWhenSetLast()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetRange(0, 10).SetValue(50));

    [Fact]
    public void ARangeLeavingTheValueOutsideIsRefusedWhenSetLast()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetValue(50).SetRange(0, 10));

    [Fact]
    public void ADateOutsideTheRangeIsRefusedWhenSetLast()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetMax(new DateOnly(2026, 1, 1)).SetValue(new DateOnly(2027, 1, 1)));

    [Fact]
    public void ASlidersValueOutsideItsRangeIsRefusedWhenSetLast()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetRange(0, 10).SetValue(11));

    [Fact]
    public void AValueInsideTheRangeIsKept()
        => Assert.Equal(5m, new NumberInputComponent().SetRange(0, 10).SetValue(5).Value);
}
