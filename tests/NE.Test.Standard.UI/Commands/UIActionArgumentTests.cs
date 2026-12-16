using System;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Commands;

/// <summary>An action argument carries what its kind is read by, so a kind that needs a value cannot be made without one.</summary>
public sealed class UIActionArgumentTests
{
    [Fact]
    public void AnEventKeyCarriesItsPlaceInTheChain()
    {
        UIActionArgument argument = UIActionArgument.EventKey(1);

        Assert.Equal(UIActionArgumentKind.EventKey, argument.Kind);
        Assert.Equal(1, argument.Value);
        Assert.Equal("{EventKey[1]}", argument.ToString());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIActionArgument.EventKey(-1));
    }

    [Fact]
    public void AnEventValueNamesNoPlaceOfItsOwnOrItsPlaceInAMultiValueEvent()
    {
        UIActionArgument argument = UIActionArgument.EventValue();
        UIActionArgument indexed = UIActionArgument.EventValue(1);

        Assert.Equal(UIActionArgumentKind.EventValue, argument.Kind);
        Assert.Null(argument.Value);
        Assert.Equal("{EventValue}", argument.ToString());
        Assert.Equal(UIActionArgumentKind.EventValue, new UIActionArgument(UIActionArgumentKind.EventValue).Kind);

        Assert.Equal(UIActionArgumentKind.EventValue, indexed.Kind);
        Assert.Equal(1, indexed.Value);
        Assert.Equal("{EventValue[1]}", indexed.ToString());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => UIActionArgument.EventValue(-1));
    }

    [Fact]
    public void AKindThatNeedsAValueIsRefusedWithoutOne()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIActionArgument(UIActionArgumentKind.EventKey));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIActionArgument(UIActionArgumentKind.Literal));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIActionArgument(UIActionArgumentKind.Binding));
        Assert.Equal(UIActionArgumentKind.CurrentItem, new UIActionArgument(UIActionArgumentKind.CurrentItem).Kind);
    }
}
