using System;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Security;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A role or permission list that names nothing is refused, never read as no requirement — which would admit any signed-in user.</summary>
public sealed class UIAccessRuleTests
{
    [Theory]
    [InlineData(",")]
    [InlineData(" , ")]
    [InlineData("")]
    [InlineData("   ")]
    public void ARoleListNamingNothingIsRefused(string roles)
        => Assert.Throws<ArgumentException>(() => UIAccessRule.FromAttributes([new UIAuthorizeAttribute(roles)]));

    [Fact]
    public void APermissionListNamingNothingIsRefused()
        => Assert.Throws<ArgumentException>(() => UIAccessRule.FromAttributes([new UIAuthorizeAttribute { Permissions = "," }]));

    [Fact]
    public void NoListIsNoRequirementAndAListIsItsValues()
    {
        UIAccessRule signedIn = Assert.Single(UIAccessRule.FromAttributes([new UIAuthorizeAttribute()]));
        UIAccessRule admins = Assert.Single(UIAccessRule.FromAttributes([new UIAuthorizeAttribute(" admin , ,owner ")]));

        Assert.Null(signedIn.Roles);
        Assert.Null(signedIn.Permissions);
        Assert.Equal<string>(["admin", "owner"], admins.Roles);
    }
}
