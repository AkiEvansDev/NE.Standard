using NE.Standard.UI.Shell.Files;
using Xunit;

namespace NE.Test.Standard.UI.Files;

/// <summary>Covers the address a content key is served at: a key may hold slashes, and each of its segments is escaped alone.</summary>
public sealed class UIContentAddressTests
{
    [Fact]
    public void SlashesInAKeyStayPathSeparators()
        => Assert.Equal("/_ne/content/planner/abc/123", new UIContentAddress("/_ne/content").AddressOf("planner/abc/123"));

    [Fact]
    public void EachSegmentIsEscaped()
        => Assert.Equal("/_ne/content/a%20b/c%3Fd", new UIContentAddress("/_ne/content/").AddressOf("a b/c?d"));
}
