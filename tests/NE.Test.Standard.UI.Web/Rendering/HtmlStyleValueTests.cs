using System;
using System.IO;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Html;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An inline style is one declaration: a bound string that would end it and add its own is left out, while a quoted string, which
/// is where the framework's own text and addresses go, holds whatever it quotes.
/// </summary>
public sealed class HtmlStyleValueTests
{
    [Theory]
    [InlineData("red; background: url(https://evil.example/track)")]
    [InlineData("red} body{display:none")]
    [InlineData("red{")]
    [InlineData("\\3b color: red")]
    [InlineData("\"unclosed")]
    [InlineData("\"line\nbreak\"")]
    [InlineData("\"ends on an escape\\")]
    [InlineData("red /*")]
    public void AValueThatWouldEndItsDeclarationIsLeftOut(string value)
        => Assert.DoesNotContain("style=", Write("color", value), StringComparison.Ordinal);

    [Theory]
    [InlineData("12px")]
    [InlineData("var(--ui-color-primary, #fff)")]
    [InlineData("url(\"/_ne/pic.png?a=1;b=2\")")]
    [InlineData("\"a; b { c } \\\" d\"")]
    [InlineData("'single; quoted'")]
    [InlineData("calc(100% * 2 / 3)")]
    [InlineData("\"/* quoted */\"")]
    public void AValueOfOneDeclarationIsWritten(string value)
        => Assert.Contains("style=", Write("content", value), StringComparison.Ordinal);

    /// <summary>
    /// A comment opened by one value would hide the next declaration's end, so a second value's quoted text would stand as declarations
    /// of its own; the opening is refused, and the quoted value goes alone.
    /// </summary>
    [Fact]
    public void ACommentOpenedAcrossTwoValuesAddsNoDeclaration()
    {
        HtmlElementBuilder element = new("span");

        _ = element.Style("color", "red /*").Style("--x", "\"*/;position:fixed;inset:0\"");

        using StringWriter writer = new();

        element.WriteTo(writer);

        Assert.DoesNotContain("/*", writer.ToString(), StringComparison.Ordinal);
    }

    /// <summary>What <see cref="WebCssValues.CssString"/> writes always stays one declaration, whatever text it quotes.</summary>
    [Theory]
    [InlineData("a; b")]
    [InlineData("} body {")]
    [InlineData("back\\slash \" quote")]
    [InlineData("line\nbreak")]
    public void AQuotedStringIsOneDeclaration(string text)
        => Assert.True(HtmlElementBuilder.IsOneDeclarationValue(WebCssValues.CssString(text)));

    [Fact]
    public void APropertyNameWithADelimiterIsRefused()
        => Assert.Throws<ArgumentException>(() => new HtmlElementBuilder("span").Style("color: red; background", "blue"));

    private static string Write(string name, string value)
    {
        HtmlElementBuilder element = new("span");

        _ = element.Style(name, value);

        using StringWriter writer = new();

        element.WriteTo(writer);

        return writer.ToString();
    }
}
