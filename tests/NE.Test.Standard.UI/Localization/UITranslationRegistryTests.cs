using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// The translator's listing, its key prefixes, its plural forms and its report of missing words.
/// </summary>
public sealed class UITranslationRegistryTests
{
    /// <summary>The listing is the lookup precomputed: every word it lists is what a lookup of that key answers.</summary>
    [Fact]
    public void ListedWordsShouldBeWhatTheLookupAnswers()
    {
        UITranslationRegistry registry = new("en", [CreateSource(), CreateOverride()]);

        foreach (var language in new[] { "en", "ru", "de" })
        {
            UIWordTable table = registry.ListWords(language);

            Assert.True(table.Complete);

            foreach (KeyValuePair<string, string> word in table.Words)
                Assert.Equal(registry.Translate(language, word.Key), word.Value);
        }

        UIWordTable ru = registry.ListWords("ru");

        Assert.Equal("Карты", ru.Words["page.cards"]);
        Assert.Equal("Save it", ru.Words["common.save"]);
        Assert.Equal("English only", ru.Words["only.en"]);
        Assert.Equal("Сегодня", ru.Words[UIStrings.PickerToday]);
        Assert.Equal("Clear", ru.Words[UIStrings.PickerClear]);
        Assert.Same(ru, registry.ListWords("ru"));
    }

    [Fact]
    public void ASourceThatCannotListShouldLeaveTheTableIncomplete()
    {
        UITranslationRegistry registry = new("en", [CreateSource(), new UnlistedSource()]);

        UIWordTable table = registry.ListWords("ru");

        Assert.False(table.Complete);
        Assert.Equal("Карты", table.Words["page.cards"]);
        Assert.Equal("Unlisted", registry.Translate("ru", "unlisted.word"));
    }

    [Fact]
    public void ATranslatorThatCannotListShouldSayItsTableIsIncomplete()
    {
        ITranslator translator = new MinimalTranslator();

        Assert.Same(UIWordTable.Unlisted, translator.ListWords("ru"));
        Assert.False(translator.ListWords("ru").Complete);
    }

    /// <summary>Content equal to a key stays content once prefixes say what a key looks like; a phrase is a key whatever its name.</summary>
    [Fact]
    public void UnderPrefixesAPlainStringShouldBeLookedUpOnlyWhenPrefixed()
    {
        UITranslationRegistry registry = new("en", [CreateSource()], keyPrefixes: ["page."]);

        Assert.Equal("Human", registry.Translate("ru", "Human"));
        Assert.Equal("Карты", registry.Translate("ru", "page.cards"));
        Assert.Equal("Сегодня", registry.Translate("ru", UIStrings.PickerToday));
        Assert.Equal("Человек", registry.Translate("ru", "Human", arguments: null));
        Assert.Equal(["page.", "ui."], registry.ListWords("ru").KeyPrefixes.Order(StringComparer.Ordinal));
        Assert.Empty(new UITranslationRegistry("en", [CreateSource()]).ListWords("ru").KeyPrefixes);
    }

    [Fact]
    public void ACountShouldPickThePluralFormThenOtherThenTheKey()
    {
        UITranslationRegistry translator = new("en", [CreateSource()]);

        Assert.Equal("1 файл", translator.Translate("ru", "files", Count(1)));
        Assert.Equal("3 файла", translator.Translate("ru", "files", Count(3)));
        Assert.Equal("5 файлов", translator.Translate("ru", "files", Count(5)));
        Assert.Equal("2 files", translator.Translate("en", "files", Count(2)));
        Assert.Equal("7 things", translator.Translate("ru", "things", Count(7)));
        Assert.Equal("{count} files", translator.Translate("en", "files"));
    }

    /// <summary>A translator of an application's own gets forms, slots and nested phrases from the interface, with no code of its own.</summary>
    [Fact]
    public void ATranslatorOfItsOwnShouldGetFormsAndSlotsForFree()
    {
        ITranslator translator = new MinimalTranslator();

        Assert.Equal("1 file", translator.Translate("en", "files", Count(1)));
        Assert.Equal("4 files", translator.Translate("en", "files", Count(4)));
        Assert.Equal("Cards · Editor", translator.Translate("en", "title", new Dictionary<string, object?> { ["page"] = new UIPhrase("page.cards") }));
        Assert.Equal("nowhere", translator.Translate("en", "nowhere", Count(1)));
    }

    [Fact]
    public void AWordMissingInTheLanguageAskedShouldBeRecordedAndLoggedOnce()
    {
        RecordingLogger logger = new();
        UIMissingWords missing = new(logger);
        UITranslationRegistry registry = new("en", [CreateSource()], missing: missing);

        _ = registry.Translate("ru", "only.en");
        _ = registry.Translate("ru", "only.en");
        _ = registry.Translate("ru", "page.cards");
        _ = registry.Translate("ru", "no.such.key");

        Assert.Equal([new UIMissingWord("ru", "only.en"), new UIMissingWord("ru", "no.such.key")], missing.Snapshot());
        Assert.Equal(2, logger.Warnings.Count);
    }

    [Fact]
    public void TheDefaultLanguageShouldMissOnlyAPrefixedKeyThatFellToItself()
    {
        UIMissingWords withoutPrefixes = new(new RecordingLogger());
        _ = new UITranslationRegistry("en", [CreateSource()], missing: withoutPrefixes).Translate("en", "Some content");

        Assert.Empty(withoutPrefixes.Snapshot());

        UIMissingWords withPrefixes = new(new RecordingLogger());
        UITranslationRegistry registry = new("en", [CreateSource()], keyPrefixes: ["page."], missing: withPrefixes);

        _ = registry.Translate("en", "Some content");
        _ = registry.Translate("en", "page.cards");
        _ = registry.Translate("en", "page.gone");

        Assert.Equal([new UIMissingWord("en", "page.gone")], withPrefixes.Snapshot());
    }

    [Fact]
    public void AnAuthorsTextAsAnArgumentShouldFollowThePrefixesAndMissNothing()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry translator = new("en", [CreateSource()], keyPrefixes: ["page."], missing: missing);

        Assert.Equal("Remove Monday", translator.Translate("en", UIStrings.SelectRemove, new Dictionary<string, object?> { ["label"] = UIPhrase.Text("Monday") }));
        Assert.Equal("Remove Cards", translator.Translate("en", UIStrings.SelectRemove, new Dictionary<string, object?> { ["label"] = UIPhrase.Text("page.cards") }));
        Assert.Empty(missing.Snapshot());

        // A phrase is a key, whatever the prefixes, so the same title as one is a miss in any language.
        _ = translator.Translate("en", UIStrings.SelectRemove, new Dictionary<string, object?> { ["label"] = new UIPhrase("Monday") });

        Assert.Equal([new UIMissingWord("en", "Monday")], missing.Snapshot());
    }

    [Fact]
    public void AProbeShouldAnswerAKeyWhateverThePrefixesAndMissNothing()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry translator = new("en", [CreateSource()], keyPrefixes: ["page."], missing: missing);

        Assert.True(translator.TryTranslate("ru", "files.one", out var one));
        Assert.Equal("{count} файл", one);
        Assert.False(translator.TryTranslate("ru", "files.zero", out _));
        Assert.Empty(missing.Snapshot());
    }

    [Fact]
    public void ALanguageIsListedWhereASourceNamesItOrItIsTheDefault()
    {
        ITranslator translator = new UITranslationRegistry("en", [CreateSource()]);

        Assert.True(translator.HasLanguage("en"));
        Assert.True(translator.HasLanguage("ru"));
        Assert.False(translator.HasLanguage("fr"));
        Assert.False(translator.HasLanguage("RU"));
    }

    [Fact]
    public void ThePluralFormsAreNamedInTheCategoriesOrder()
    {
        Assert.Equal(["zero", "one", "two", "few", "many", "other"], UIPluralRules.Forms);
        Assert.Equal("few", UIPluralRules.Forms[(int)UIPluralCategory.Few]);
    }

    [Fact]
    public void APluralLookupShouldCountItsKeyOnce()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry translator = new("en", [CreateSource()], missing: missing);

        _ = translator.Translate("ru", "things", Count(7));
        _ = translator.Translate("ru", "nothing", Count(7));

        Assert.Equal([new UIMissingWord("ru", "things"), new UIMissingWord("ru", "nothing")], missing.Snapshot());
    }

    [Fact]
    public void ListingATableShouldRecordWhatTheLanguageLacks()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry registry = new("en", [CreateSource()], missing: missing);

        _ = registry.ListWords("ru");
        _ = registry.ListWords("en");

        IReadOnlyList<UIMissingWord> recorded = missing.Snapshot();

        Assert.Contains(new UIMissingWord("ru", "only.en"), recorded);
        Assert.Contains(new UIMissingWord("ru", UIStrings.PickerClear), recorded);
        Assert.DoesNotContain(new UIMissingWord("ru", "page.cards"), recorded);
        Assert.DoesNotContain(recorded, static word => word.Language == "en");
    }

    /// <summary>zh has only the <c>other</c> form, so a table without <c>files.one</c> lacks nothing; de picks <c>one</c>, so it does.</summary>
    [Fact]
    public void ListingATableShouldNotRecordAFormTheLanguageNeverPicks()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry registry = new("en", [new DictionaryTranslationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["files.one"] = "{count} file",
                ["files.other"] = "{count} files",
                ["answer.one"] = "The only answer"
            },
            ["zh-Hans"] = new Dictionary<string, string>
            {
                ["files.other"] = "{count} 个文件",
                ["answer.one"] = "唯一的答案"
            },
            ["de"] = new Dictionary<string, string>
            {
                ["files.other"] = "{count} Dateien",
                ["answer.one"] = "Die einzige Antwort"
            },
            ["ja"] = new Dictionary<string, string>
            {
                ["files.other"] = "{count} 件のファイル"
            }
        })], missing: missing);

        _ = registry.ListWords("zh-Hans");
        _ = registry.ListWords("de");
        _ = registry.ListWords("ja");

        IReadOnlyList<UIMissingWord> recorded = missing.Snapshot();

        Assert.DoesNotContain(recorded, static word => word.Key.StartsWith("files.", StringComparison.Ordinal) && word.Language != "de");
        Assert.Contains(new UIMissingWord("de", "files.one"), recorded);
        Assert.Contains(new UIMissingWord("ja", "answer.one"), recorded);
    }

    /// <summary>ru picks <c>few</c> and <c>many</c>, which English never lists: a table holding only <c>one</c>/<c>other</c> lacks them.</summary>
    [Fact]
    public void ListingATableShouldRecordAFormTheLanguagePicksAndNoTableHolds()
    {
        UIMissingWords missing = new(new RecordingLogger());
        UITranslationRegistry registry = new("en", [new DictionaryTranslationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["files.one"] = "{count} file",
                ["files.other"] = "{count} files"
            },
            ["ru"] = new Dictionary<string, string>
            {
                ["files.one"] = "{count} файл",
                ["files.few"] = "{count} файла",
                ["files.other"] = "{count} файла"
            }
        })], missing: missing);

        _ = registry.ListWords("ru");

        IReadOnlyList<UIMissingWord> recorded = missing.Snapshot();

        Assert.Contains(new UIMissingWord("ru", "files.many"), recorded);
        Assert.DoesNotContain(new UIMissingWord("ru", "files.few"), recorded);
        Assert.DoesNotContain(recorded, static word => word.Key is "files.zero" or "files.two");
    }

    [Fact]
    public void RecordingShouldStopAtItsBoundWithOneLine()
    {
        RecordingLogger logger = new();
        UIMissingWords missing = new(logger);

        for (var i = 0; i < UIMissingWords.MaxRecorded + 10; i++)
            missing.Record("ru", $"key.{i}");

        Assert.Equal(UIMissingWords.MaxRecorded, missing.Snapshot().Count);
        Assert.Equal(UIMissingWords.MaxRecorded + 1, logger.Warnings.Count);

        missing.Clear();
        missing.Record("ru", "key.0");

        Assert.Equal([new UIMissingWord("ru", "key.0")], missing.Snapshot());
        Assert.Equal(UIMissingWords.MaxRecorded + 2, logger.Warnings.Count);
    }

    [Fact]
    public void ADictionarySourceShouldAnswerNoForABlankKeyOrLanguage()
    {
        DictionaryTranslationSource source = CreateSource();

        Assert.False(source.TryTranslate("ru", " ", out _));
        Assert.False(source.TryTranslate("", "page.cards", out _));
        Assert.Empty(source.ListWords("xx")!);
    }

    [Fact]
    public void TheFrameworkListShouldRefuseAWordDefinedTwice()
    {
        Assert.Same(UIStrings.English, UIStrings.List());
        Assert.Equal(UIStrings.English.Count + 1, UIStrings.List([new FixtureStrings()]).Count);
        _ = Assert.Throws<InvalidOperationException>(static () => UIStrings.List([new FixtureStrings(), new FixtureStrings()]));
    }

    [Fact]
    public void DiscoverShouldCreateEveryPublicSourceAnAssemblyDeclares()
    {
        IReadOnlyList<IUIStringsSource> found = UIStrings.Discover(typeof(UITranslationRegistryTests).Assembly);

        Assert.Contains(found, static source => source is FixtureStrings);
        Assert.DoesNotContain(found, static source => source is HiddenStrings);
    }

    [Fact]
    public void MissingShouldListTheFrameworkKeysASourceLacks()
    {
        IReadOnlyList<string> missing = UIStrings.Missing(CreateSource(), "ru", [new FixtureStrings()]);

        Assert.DoesNotContain(UIStrings.PickerToday, missing);
        Assert.Contains(UIStrings.PickerClear, missing);
        Assert.Contains(FixtureStrings.Key, missing);
        Assert.Equal(missing.Order(StringComparer.Ordinal), missing);
        Assert.Equal(UIStrings.English.Count, missing.Count);
    }

    private static Dictionary<string, object?> Count(double count)
        => new() { [UIWords.CountArgument] = count };

    private static DictionaryTranslationSource CreateSource()
        => new(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["page.cards"] = "Cards",
                ["common.save"] = "Save",
                ["only.en"] = "English only",
                ["files"] = "{count} files",
                ["files.one"] = "{count} file",
                ["things"] = "{count} things",
                ["Human"] = "Human"
            },
            ["ru"] = new Dictionary<string, string>
            {
                ["page.cards"] = "Карты",
                ["common.save"] = "Сохранить",
                ["files.one"] = "{count} файл",
                ["files.few"] = "{count} файла",
                ["files.many"] = "{count} файлов",
                ["Human"] = "Человек",
                [UIStrings.PickerToday] = "Сегодня"
            }
        });

    private static DictionaryTranslationSource CreateOverride()
        => new(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["ru"] = new Dictionary<string, string>
            {
                ["common.save"] = "Save it"
            }
        });

    private sealed class UnlistedSource : ITranslationSource
    {
        public IReadOnlyList<string> Languages { get; } = ["ru"];

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? value)
        {
            value = key == "unlisted.word" ? "Unlisted" : null;
            return value is not null;
        }
    }

    private sealed class MinimalTranslator : ITranslator
    {
        private readonly Dictionary<string, string> _words = new(StringComparer.Ordinal)
        {
            ["files.one"] = "{count} file",
            ["files.other"] = "{count} files",
            ["title"] = "{page} · Editor",
            ["page.cards"] = "Cards"
        };

        public string DefaultLanguage => "en";

        public IReadOnlyList<string> Languages { get; } = ["en"];

        public string? Translate(string language, string? key)
            => key is not null && _words.TryGetValue(key, out var word) ? word : key;

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? words)
            => _words.TryGetValue(key, out words);

        public string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
            => UIWords.Translate(this, language, key, arguments);

        public UIWordTable ListWords(string language)
            => UIWordTable.Unlisted;
    }
}

/// <summary>A package's words, found by <see cref="UIStrings.Discover"/>.</summary>
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "Discover finds public types only; this one stands for a package's.")]
public sealed class FixtureStrings : IUIStringsSource
{
    public const string Key = "ui.fixture.word";

    public IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string> { [Key] = "Fixture" };
}

/// <summary>Not public, so not found.</summary>
internal sealed class HiddenStrings : IUIStringsSource
{
    public IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string> { ["ui.hidden.word"] = "Hidden" };
}
