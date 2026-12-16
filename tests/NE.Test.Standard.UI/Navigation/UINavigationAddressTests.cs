using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A return address is written as the page's own <c>buildNavigationUrl</c> writes one, so a redirect lands where the page was.</summary>
public sealed class UINavigationAddressTests
{
    [Fact]
    public void ABooleanIsWrittenAsThePageWritesIt()
        => Assert.Equal("/items?showAll=true&archived=false", Format(new Dictionary<string, object?> { ["showAll"] = true, ["archived"] = false }));

    [Fact]
    public void ANumberIsWrittenInvariant()
        => Assert.Equal("/items?page=3&ratio=1.5", Format(new Dictionary<string, object?> { ["page"] = 3L, ["ratio"] = 1.5d }));

    [Fact]
    public void AnObjectIsWrittenAsItsJson()
        => Assert.Equal("/items?filter=%7B%22kind%22%3A%22a%22%7D", Format(new Dictionary<string, object?> { ["filter"] = new Dictionary<string, object?> { ["kind"] = "a" } }));

    [Fact]
    public void AListIsWrittenOnePairPerValue()
        => Assert.Equal("/items?tag=a&tag=b", Format(new Dictionary<string, object?> { ["tag"] = new object?[] { "a", null, "b" } }));

    private static string Format(Dictionary<string, object?> parameters)
        => UINavigationAddress.Format(new UINavigationRequest { Route = "/items", Parameters = parameters });
}
