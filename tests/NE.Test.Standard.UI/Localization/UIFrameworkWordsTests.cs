using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NE.Standard.UI.Application;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// The framework's own words in the languages it ships, turned on by the application, and where they stand in a lookup: below the
/// application's words in the language asked, above the default language's.
/// </summary>
public sealed partial class UIFrameworkWordsTests
{
    private const string LanguageSwitchRu = "Язык: {language} ({code}), переключить на {other} ({otherCode})";

    /// <summary>A Russian application with English beside it: an English page reads the framework's English, not the Russian.</summary>
    [Fact]
    public void AnEnglishPageShouldReadTheFrameworksEnglishBeforeTheDefaultLanguage()
    {
        UITranslationRegistry registry = new("ru", [RussianApplication()]);

        Assert.Equal(UIStrings.English[UIStrings.LanguageSwitch], registry.Translate("en", UIStrings.LanguageSwitch));
        Assert.Equal(UIStrings.English[UIStrings.LanguageSwitch], registry.ListWords("en").Words[UIStrings.LanguageSwitch]);
        Assert.Equal(LanguageSwitchRu, registry.Translate("ru", UIStrings.LanguageSwitch));
        Assert.Equal("Home", registry.ListWords("en").Words["app.home"]);

        // The application's own word the English table lacks still falls to the default language.
        Assert.Equal("Только по-русски", registry.Translate("en", "app.russian-only"));
    }

    [Fact]
    public void AShippedLanguageShouldAnswerTheFrameworksWordsBelowTheApplications()
    {
        DictionaryTranslationSource application = new(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["app.home"] = "Home" },
            ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal) { [UIStrings.PickerClear] = "Стереть" }
        });

        UITranslationRegistry registry = new("en", [application], [new ShippedStrings()], frameworkLanguages: ["ru"]);
        UIWordTable table = registry.ListWords("ru");

        Assert.Equal(UIStrings.Translations["ru"][UIStrings.PickerToday], registry.Translate("ru", UIStrings.PickerToday));
        Assert.Equal("Стереть", registry.Translate("ru", UIStrings.PickerClear));
        Assert.Equal("Слово пакета", registry.Translate("ru", ShippedStrings.Key));
        Assert.Equal(UIStrings.English[UIStrings.PickerToday], registry.Translate("zh-Hans", UIStrings.PickerToday));

        foreach (KeyValuePair<string, string> word in table.Words)
            Assert.Equal(registry.Translate("ru", word.Key), word.Value);
    }

    /// <summary>The framework's Chinese outranks the Russian a Russian application holds for its default language.</summary>
    [Fact]
    public void AShippedLanguageShouldOutrankTheDefaultLanguagesWords()
    {
        UITranslationRegistry registry = new("ru", [RussianApplication()], frameworkLanguages: ["zh-Hans", "ru"]);

        Assert.Equal(UIStrings.Translations["zh-Hans"][UIStrings.LanguageSwitch], registry.Translate("zh-Hans", UIStrings.LanguageSwitch));
        Assert.Equal(UIStrings.Translations["zh-Hans"][UIStrings.LanguageSwitch], registry.ListWords("zh-Hans").Words[UIStrings.LanguageSwitch]);
        Assert.Equal(LanguageSwitchRu, registry.Translate("ru", UIStrings.LanguageSwitch));
        Assert.Equal(UIStrings.Translations["ru"][UIStrings.PickerToday], registry.Translate("de", UIStrings.PickerToday));
    }

    /// <summary>A value past its field's bound, or a typed one it writes back, is refused in words, in every language the framework ships.</summary>
    [Theory]
    [InlineData(UIStrings.ValueAtMost, "At most {max}.", "Не больше {max}.", "最多 {max}。")]
    [InlineData(UIStrings.ValueAtLeast, "At least {min}.", "Не меньше {min}.", "至少 {min}。")]
    [InlineData(UIStrings.ValueMinLength, "At least {min} characters.", "Минимум символов: {min}.", "至少 {min} 个字符。")]
    [InlineData(UIStrings.ValueMaxLength, "At most {max} characters.", "Максимум символов: {max}.", "最多 {max} 个字符。")]
    [InlineData(UIStrings.ValueRange, "Between {min} and {max}.", "От {min} до {max}.", "介于 {min} 与 {max} 之间。")]
    [InlineData(UIStrings.ValueNotAfter, "Not after {max}.", "Не позже {max}.", "不晚于 {max}。")]
    [InlineData(UIStrings.ValueNotBefore, "Not before {min}.", "Не раньше {min}.", "不早于 {min}。")]
    [InlineData(UIStrings.ValueEndTooNear, "The end no earlier than {min}.", "Конец — не раньше {min}.", "结束不早于 {min}。")]
    [InlineData(UIStrings.ValueStartTooNear, "The start no later than {max}.", "Начало — не позже {max}.", "开始不晚于 {max}。")]
    [InlineData(UIStrings.ValueDayNotOffered, "That day cannot be chosen.", "Этот день выбрать нельзя.", "不能选择这一天。")]
    public void AValuePastItsBoundShouldBeRefusedInWordsInEveryShippedLanguage(string key, string english, string russian, string chinese)
    {
        UITranslationRegistry registry = new("en", [], frameworkLanguages: ["ru", "zh-Hans"]);

        Assert.Equal(english, registry.Translate("en", key));
        Assert.Equal(russian, registry.Translate("ru", key));
        Assert.Equal(chinese, registry.Translate("zh-Hans", key));
    }

    [Fact]
    public void ShippedWordsShouldNotBeReportedMissing()
    {
        UIMissingWords missing = new(NullLogger.Instance);
        DictionaryTranslationSource application = new(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["app.home"] = "Home" },
            ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["app.home"] = "Главная" }
        });

        UITranslationRegistry registry = new("en", [application], [new ShippedStrings()], missing: missing, frameworkLanguages: ["ru"]);

        _ = registry.ListWords("ru");
        _ = registry.Translate("ru", UIStrings.PickerToday);

        Assert.Empty(missing.Snapshot());
    }

    [Fact]
    public void ALanguageNothingShipsShouldBeRefused()
    {
        _ = Assert.Throws<ArgumentException>(() => new UITranslationRegistry("en", frameworkLanguages: ["de"]));

        // English is the floor itself, so asking for it is no mistake.
        Assert.Equal("Today", new UITranslationRegistry("ru", frameworkLanguages: ["en"]).Translate("en", UIStrings.PickerToday));
    }

    [Fact]
    public void AddFrameworkWordsShouldTurnOnEveryRegisteredPackagesTable()
    {
        ServiceCollection services = new();

        _ = services.AddSingleton<IUIStringsSource>(new ShippedStrings());

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        UIApplication application = new UIApplicationBuilder()
            .AddLocalizationSource(RussianApplication())
            .AddFrameworkWords("zh-Hans")
            .Build(provider);

        Assert.Equal("包的词", application.Translator.Translate("zh-Hans", ShippedStrings.Key));
        Assert.Equal(UIStrings.Translations["zh-Hans"][UIStrings.PickerToday], application.Translator.Translate("zh-Hans", UIStrings.PickerToday));
        Assert.DoesNotContain("zh-Hans", application.Translator.Languages);
    }

    /// <summary>Every shipped table covers every English key and keeps its slots, so a page in it never falls back to English.</summary>
    [Theory]
    [InlineData("ru")]
    [InlineData("zh-Hans")]
    public void TheCoresShippedLanguageShouldCoverEveryWord(string language)
    {
        IReadOnlyDictionary<string, string> shipped = UIStrings.Translations[language];

        Assert.Equal(UIStrings.English.Keys.Order(StringComparer.Ordinal), shipped.Keys.Order(StringComparer.Ordinal));

        foreach (KeyValuePair<string, string> word in UIStrings.English)
            Assert.Equal(Slots(word.Value), Slots(shipped[word.Key]));
    }

    private static string[] Slots(string words)
        => [.. Slot().Matches(words).Select(static match => match.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex("{[A-Za-z0-9_]+}")]
    private static partial Regex Slot();

    private static DictionaryTranslationSource RussianApplication()
        => new(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["app.home"] = "Главная",
                ["app.russian-only"] = "Только по-русски",
                [UIStrings.LanguageSwitch] = LanguageSwitchRu
            },
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["app.home"] = "Home"
            }
        });

    /// <summary>A package's words with the languages it ships.</summary>
    private sealed class ShippedStrings : IUIStringsSource
    {
        public const string Key = "ui.shipped.word";

        public IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string>(StringComparer.Ordinal) { [Key] = "Package word" };

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Translations { get; } = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal) { [Key] = "Слово пакета" },
            ["zh-Hans"] = new Dictionary<string, string>(StringComparer.Ordinal) { [Key] = "包的词" }
        };
    }
}
