using NE.Standard.UI.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A return address is followed only when it is a path of this site, whatever a browser would make of it otherwise.</summary>
public sealed class UIRoutePathLocalTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/screens/account")]
    [InlineData("/items?tab=2")]
    public void LocalPathIsLocal(string route)
        => Assert.True(UIRoutePath.IsLocal(route));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\n/evil.example")]
    [InlineData("/\r\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("screens/account")]
    public void AnythingElseIsNot(string? route)
        => Assert.False(UIRoutePath.IsLocal(route));
}
