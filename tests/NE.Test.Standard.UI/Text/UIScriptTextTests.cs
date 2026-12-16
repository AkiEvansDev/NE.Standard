using System;
using NE.Standard.UI.Primitives.Text;
using Xunit;

namespace NE.Test.Standard.UI.Text;

/// <summary>A value written as the page's script writes it: <c>String(value)</c> over the value as the wire carries it.</summary>
public sealed class UIScriptTextTests
{
    [Fact]
    public void NothingIsWrittenEmpty()
        => Assert.Equal(string.Empty, UIScriptText.Of(null));

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public void AFlagIsWrittenInTheWiresWords(bool flag, string expected)
        => Assert.Equal(expected, UIScriptText.Of(flag));

    [Fact]
    public void ADecimalIsWrittenAsThePageHoldsItsNumber()
    {
        Assert.Equal("1.5", UIScriptText.Of(1.50m));
        Assert.Equal("2", UIScriptText.Of(2.0m));
    }

    [Fact]
    public void AMomentIsWrittenAsTheWireWritesIt()
        => Assert.Equal("2026-01-02T03:04:05Z", UIScriptText.Of(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)));

    [Fact]
    public void AListIsItsElementsJoinedByCommasANullOneEmpty()
        => Assert.Equal("1,,a,1.5", UIScriptText.Of(new object?[] { 1, null, "a", 1.50m }));
}
