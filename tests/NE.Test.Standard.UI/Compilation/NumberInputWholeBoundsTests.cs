using System;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A number input taking whole values only refuses a fractional bound, whichever of the two is set last.</summary>
public sealed class NumberInputWholeBoundsTests
{
    [Fact]
    public void AFractionalBoundIsRefusedUnderWholeValues()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetAllowDecimals(false).SetMin(0.5m));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetAllowDecimals(false).SetMax(9.5m));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetAllowDecimals(false).SetRange(1, 9.5m));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetMin(0.5m).SetAllowDecimals(false));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new NumberInputComponent().SetMax(9.5m).SetAllowDecimals(false));
    }

    [Fact]
    public void AWholeBoundStandsUnderWholeValuesAndAFractionalOneWithDecimals()
    {
        NumberInputComponent whole = new NumberInputComponent().SetAllowDecimals(false).SetRange(1, 40);
        NumberInputComponent fractional = new NumberInputComponent().SetRange(0.5m, 9.5m);

        Assert.Equal((1m, 40m), (whole.Min!.Value, whole.Max!.Value));
        Assert.Equal((0.5m, 9.5m), (fractional.Min!.Value, fractional.Max!.Value));
    }
}
