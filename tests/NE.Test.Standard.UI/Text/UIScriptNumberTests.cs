using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Items;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Text;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Text;

/// <summary>
/// A number as the page reads it off the wire — a NaN or an infinity as the null the wire writes it as, a decimal from its digits —
/// and the server's texts written from one, a word's slot and a rule's comparison, which must read as the page's.
/// </summary>
public sealed class UIScriptNumberTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANumberJsonHasNoLiteralForReadsAsNull(double value)
    {
        Assert.True(UIScriptNumber.ReadsAsNull(value));
        Assert.True(UIScriptNumber.ReadsAsNull((float)value));
        Assert.False(UIScriptNumber.TryRead(value, out _));
        Assert.False(UIScriptNumber.TryRead((float)value, out _));
    }

    [Fact]
    public void NoneReadsAsNullAndAFiniteNumberOrATextDoesNot()
    {
        Assert.True(UIScriptNumber.ReadsAsNull(null));
        Assert.False(UIScriptNumber.ReadsAsNull(0d));
        Assert.False(UIScriptNumber.ReadsAsNull(double.MaxValue));
        Assert.False(UIScriptNumber.ReadsAsNull(float.MinValue));
        Assert.False(UIScriptNumber.ReadsAsNull("NaN"));
    }

    /// <summary>A decimal reads as the double nearest its digits, as the page's <c>JSON.parse</c> reads them: its own conversion rounds twice.</summary>
    [Theory]
    [InlineData("1522867936.0464371247640621", "1522867936.046437")]
    [InlineData("-2705204.165756035493866675", "-2705204.1657560356")]
    [InlineData("-9161944540940584375114.039", "-9.161944540940585e+21")]
    [InlineData("1.500", "1.5")]
    public void ADecimalReadsAsTheDoubleNearestItsDigits(string digits, string written)
    {
        var value = decimal.Parse(digits, CultureInfo.InvariantCulture);

        Assert.True(UIScriptNumber.TryRead(value, out var number));
        Assert.Equal(double.Parse(digits, CultureInfo.InvariantCulture), number);
        Assert.Equal(number, UIScriptNumber.Read(value));
        Assert.Equal(written, UIScriptNumber.Format(number));
    }

    /// <summary>
    /// A word's slot holding a NaN or an infinity is as empty as the page writes the null it travels as, and as a count it picks no
    /// plural form, as a null count picks none on the page.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void AWordsSlotHoldingANumberJsonHasNoLiteralForIsEmpty(double value)
    {
        ITranslator translator = new UITranslationRegistry("en", [new DictionaryTranslationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string> { ["files"] = "Files: {count}", ["files.other"] = "{count} files" }
        })]);

        Assert.Equal("[]", UIWords.Format("[{n}]", new Dictionary<string, object?> { ["n"] = value }));
        Assert.Equal("[]", UIWords.Format("[{n}]", new Dictionary<string, object?> { ["n"] = (float)value }));
        Assert.Equal("Files: ", translator.Translate("en", "files", new Dictionary<string, object?> { [UIWords.CountArgument] = value }));
    }

    [Fact]
    public void AWordsSlotHoldingADecimalIsWrittenAsThePageReadsItsDigits()
        => Assert.Equal("1522867936.046437", UIWords.Format("{n}", new Dictionary<string, object?> { ["n"] = 1522867936.0464371247640621m }));

    /// <summary>
    /// A rule over a NaN or an infinity answers as the page's does over the null it travels as, under every operator and on either
    /// side; a list's own NaN is the null <c>String([1, null])</c> leaves empty.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ARuleOverANumberJsonHasNoLiteralForAnswersAsOverNull(double value)
    {
        object?[] others = [null, 0, -1, 1, string.Empty, "a", "^$", "^a$", new[] { string.Empty, "a" }];

        foreach (UIComparisonOperator @operator in Enum.GetValues<UIComparisonOperator>())
        {
            foreach (var other in others)
            {
                Assert.Equal(UIComparisonEvaluator.Evaluate(null, @operator, other), UIComparisonEvaluator.Evaluate(value, @operator, other));
                Assert.Equal(UIComparisonEvaluator.Evaluate(other, @operator, null), UIComparisonEvaluator.Evaluate(other, @operator, value));
            }
        }

        Assert.True(UIComparisonEvaluator.Evaluate(new[] { 1, value }, UIComparisonOperator.Equal, "1,"));
    }

    [Fact]
    public void ARuleComparesADecimalAsThePageReadsItsDigits()
        => Assert.True(UIComparisonEvaluator.Evaluate(1522867936.0464371247640621m, UIComparisonOperator.Equal, "1522867936.046437"));
}
