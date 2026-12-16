using NE.Standard.UI.Web.Abstractions.Html;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An image source is judged as the browser reads the address, so no spelling of another host passes as a path of this site;
/// <c>Client/tests/url-safety.test.ts</c> holds the client's half, and the icon-value corpus both.
/// </summary>
public sealed class WebUrlSafetyTests
{
    [Theory]
    [InlineData("/media/a.png")]
    [InlineData(" https://example.test/a.png ")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("\u0001/media/a.png")]
    [InlineData("ht\ttps://example.test/a.png")]
    public void APathOfThisSiteTheWebOrAnInlinePictureIsAnImageSource(string address)
        => Assert.True(WebUrlSafety.IsSafeImageSource(address));

    [Theory]
    [InlineData("//evil.test/a.png")]
    [InlineData("/\\evil.test/a.png")]
    [InlineData("/\t/evil.test/a.png")]
    [InlineData("/\r\n\\evil.test/a.png")]
    [InlineData("\\\\evil.test/a.png")]
    [InlineData("\u0001//evil.test/a.png")]
    [InlineData("/")]
    [InlineData("java\tscript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("")]
    [InlineData(null)]
    public void AnotherHostOrSchemeIsNoImageSource(string? address)
        => Assert.False(WebUrlSafety.IsSafeImageSource(address));
}
