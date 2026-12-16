using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>An address or a reference never constructed — a default, a dictionary's empty slot — is one without row keys, not a crash.</summary>
public sealed class UIComponentAddressTests
{
    [Fact]
    public void ADefaultAddressHashesComparesAndReadsAsOneWithoutKeys()
    {
        UIComponentAddress address = default;

        Assert.Empty(address.DynamicParameters);
        Assert.False(address.HasDynamicParameters);
        Assert.Equal(default(UIComponentAddress).GetHashCode(), address.GetHashCode());
        Assert.Equal(default, address);
        Assert.NotEqual(new UIComponentAddress(new UIComponentId(7), ["row"]), address);
        Assert.NotNull(address.ToString());
    }

    [Fact]
    public void ADefaultReferenceHashesComparesAndReadsAsOneWithoutKeys()
    {
        UIComponentReference reference = default;

        Assert.Empty(reference.DynamicParameters);
        Assert.False(reference.HasDynamicParameters);
        Assert.Equal(default(UIComponentReference).GetHashCode(), reference.GetHashCode());
        Assert.Equal(default, reference);
        Assert.NotEqual(new UIComponentReference("save", [1]), reference);
    }
}
