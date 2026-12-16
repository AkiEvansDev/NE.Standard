using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// The server half of the plural rules parity check; the client's <c>plural-rules</c> tests are the other, and both read
/// <c>Client/tests/plural-corpus.json</c>.
/// </summary>
public sealed class UIPluralRulesParityTests
{
    private static readonly Lazy<JsonDocument> Corpus = new(static () => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.SharedFile("plural-corpus.json"))));

    public static TheoryData<int> Cases()
        => [.. Enumerable.Range(0, Corpus.Value.RootElement.GetProperty("cases").GetArrayLength())];

    [Theory]
    [MemberData(nameof(Cases))]
    public void BothSidesShouldChooseTheCorpusCategory(int index)
    {
        JsonElement entry = Corpus.Value.RootElement.GetProperty("cases")[index];
        var language = entry.GetProperty("language").GetString();
        var number = entry.GetProperty("number").GetDouble();

        UIPluralCategory category = UIPluralRules.Select(language, number);

        Assert.True(string.Equals(entry.GetProperty("expected").GetString(), category.ToString(), StringComparison.OrdinalIgnoreCase), $"{language} {number}: {category}");
    }

    /// <summary>
    /// <see cref="UIPluralRules.HasForm"/> names exactly the forms <see cref="UIPluralRules.Select"/> answers over the corpus, per
    /// language: a language added to one and not the other would leave its table's gaps unreported, or report forms it never picks.
    /// </summary>
    [Fact]
    public void HasFormShouldNameTheFormsSelectAnswers()
    {
        foreach (IGrouping<string, JsonElement> language in Corpus.Value.RootElement.GetProperty("cases").EnumerateArray().GroupBy(static entry => PrimarySubtag(entry.GetProperty("language").GetString()!)))
        {
            HashSet<UIPluralCategory> answered = [.. language.Select(entry => UIPluralRules.Select(language.Key, entry.GetProperty("number").GetDouble()))];

            foreach (UIPluralCategory category in Enum.GetValues<UIPluralCategory>())
                Assert.True(answered.Contains(category) == UIPluralRules.HasForm(language.Key, category), $"{language.Key} {category}: Select {(answered.Contains(category) ? "answers" : "never answers")} it, HasForm says {UIPluralRules.HasForm(language.Key, category)}.");
        }
    }

    // A region's cases are its language's: en-GB answers only what en does, and the corpus lists en-GB for one number alone.
    private static string PrimarySubtag(string language)
        => language.Split('-', '_')[0].ToLowerInvariant();

    [Fact]
    public void TheCorpusShouldNameItsCldrVersion()
        => Assert.False(string.IsNullOrWhiteSpace(Corpus.Value.RootElement.GetProperty("cldr").GetString()));

    [Fact]
    public void ANumberThatIsNoNumberShouldBeOther()
    {
        Assert.Equal(UIPluralCategory.Other, UIPluralRules.Select("ru", double.NaN));
        Assert.Equal(UIPluralCategory.Other, UIPluralRules.Select("en", double.PositiveInfinity));
        Assert.Equal(UIPluralCategory.Other, UIPluralRules.Select(null, 1));
    }
}
