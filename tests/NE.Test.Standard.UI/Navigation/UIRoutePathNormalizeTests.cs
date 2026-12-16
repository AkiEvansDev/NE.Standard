using NE.Standard.UI.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A route compares in one form: lowercase, one leading slash, no trailing one, the root a slash alone.</summary>
public sealed class UIRoutePathNormalizeTests
{
    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData(" ", "/")]
    [InlineData("/", "/")]
    [InlineData("//", "/")]
    [InlineData("///", "/")]
    [InlineData("Foo/", "/foo")]
    [InlineData("/Screens/Account//", "/screens/account")]
    [InlineData(" items ", "/items")]
    public void RouteNormalizesToOneForm(string? route, string expected)
        => Assert.Equal(expected, UIRoutePath.Normalize(route));
}
