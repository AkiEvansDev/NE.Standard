using NE.Standard.UI.Primitives.Text;
using Xunit;

namespace NE.Test.Standard.UI.Text;

/// <summary>A name written in code read as words: a capital starts a lower-cased word, a run of capitals is an acronym kept whole.</summary>
public sealed class UINamingTests
{
    [Theory]
    [InlineData("InProgress", "In progress")]
    [InlineData("inProgress", "in progress")]
    [InlineData("Status", "Status")]
    [InlineData("UICalculatorOperation", "UI calculator operation")]
    [InlineData("IOStream", "IO stream")]
    [InlineData("ParseHTML", "Parse HTML")]
    [InlineData("ParseHTMLText", "Parse HTML text")]
    [InlineData("UI", "UI")]
    [InlineData("URLs", "URLs")]
    [InlineData("IDsCount", "IDs count")]
    [InlineData("APIs", "APIs")]
    [InlineData("UIIsReady", "UI is ready")]
    [InlineData("PDFAsImage", "PDF as image")]
    [InlineData("PlanA", "Plan a")]
    [InlineData("Utf8Encoding", "Utf8 encoding")]
    [InlineData("", "")]
    public void ANameReadsAsWords(string name, string words)
        => Assert.Equal(words, UINaming.Humanize(name));
}
