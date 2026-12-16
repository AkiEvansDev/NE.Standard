using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Localization;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIApplicationLocalizationTests
{
    [Fact]
    public void BuildShouldCreateDefaultTranslator()
    {
        ServiceProvider services = BuildServices();
        UIApplicationBuilder builder = new();

        UIApplication application = builder.Build(services);

        Assert.Equal("en", application.Translator.DefaultLanguage);
        Assert.Contains("en", application.Translator.Languages);
        Assert.Equal("missing.key", application.Translator.Translate("en", "missing.key"));
        Assert.Null(application.Translator.Translate("en", null));
    }

    [Fact]
    public void TranslatorShouldResolveRegisteredDictionarySource()
    {
        ServiceProvider services = BuildServices();
        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["common.save"] = "Save"
                },
                ["nl"] = new Dictionary<string, string>
                {
                    ["common.save"] = "Opslaan"
                }
            }
            )
        );

        UIApplication application = builder.Build(services);

        Assert.Equal("Save", application.Translator.Translate("en", "common.save"));
        Assert.Equal("Opslaan", application.Translator.Translate("nl", "common.save"));
        Assert.Contains("nl", application.Translator.Languages);
    }

    [Fact]
    public void TranslatorShouldFallbackToDefaultLanguage()
    {
        ServiceProvider services = BuildServices();
        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["common.save"] = "Save"
                }
            }
            )
        );

        UIApplication application = builder.Build(services);

        Assert.Equal("Save", application.Translator.Translate("nl", "common.save"));
    }

    [Fact]
    public void LaterLocalizationSourceShouldOverrideEarlierSource()
    {
        ServiceProvider services = BuildServices();
        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["common.save"] = "Save"
                }
            }
            )
        );

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["common.save"] = "Save overridden"
                }
            }
            )
        );

        UIApplication application = builder.Build(services);

        Assert.Equal("Save overridden", application.Translator.Translate("en", "common.save"));
    }

    /// <summary>The framework's own words are the floor: English for any language, under whatever the application says.</summary>
    [Fact]
    public void FrameworkWordsShouldReadInEnglishUntilTheApplicationTranslatesThem()
    {
        ServiceProvider services = BuildServices();
        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["nl"] = new Dictionary<string, string>
                {
                    [UIStrings.PickerToday] = "Vandaag"
                },
                ["en"] = new Dictionary<string, string>
                {
                    [UIStrings.TabsMore] = "Other tabs"
                }
            }
            )
        );

        UIApplication application = builder.Build(services);

        Assert.Equal("Vandaag", application.Translator.Translate("nl", UIStrings.PickerToday));
        Assert.Equal("Clear", application.Translator.Translate("nl", UIStrings.PickerClear));
        Assert.Equal("Other tabs", application.Translator.Translate("en", UIStrings.TabsMore));
        Assert.Equal("Other tabs", UIStrings.Resolve(application.Translator, "nl")[UIStrings.TabsMore]);
    }

    [Fact]
    public void EveryFrameworkWordShouldHaveEnglishText()
    {
        foreach (FieldInfo field in typeof(UIStrings).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (!field.IsLiteral)
                continue;

            var key = (string)field.GetValue(null)!;

            Assert.True(UIStrings.English.ContainsKey(key), $"{field.Name} = \"{key}\" has no English text.");
        }
    }

    /// <summary>A package's own words are part of the floor and of the page, and translate the way the framework's do.</summary>
    [Fact]
    public void PackageWordsShouldReadInEnglishAndTranslateLikeTheFrameworksOwn()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IUIStringsSource>(new PackageStrings(new Dictionary<string, string> { ["ui.editor.find"] = "Find", ["ui.editor.replace"] = "Replace" }));
        UIApplicationBuilder builder = new();

        _ = builder.AddLocalizationSource(new DictionaryTranslationSource(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["nl"] = new Dictionary<string, string>
                {
                    ["ui.editor.find"] = "Zoeken"
                }
            }
            )
        );

        UIApplication application = builder.Build(services.BuildServiceProvider(validateScopes: true));
        Dictionary<string, string> page = UIStrings.Resolve(application.Translator, "nl", [new PackageStrings(new Dictionary<string, string> { ["ui.editor.find"] = "Find", ["ui.editor.replace"] = "Replace" })]);

        Assert.Equal("Zoeken", application.Translator.Translate("nl", "ui.editor.find"));
        Assert.Equal("Replace", application.Translator.Translate("nl", "ui.editor.replace"));
        Assert.Equal("Zoeken", page["ui.editor.find"]);
        Assert.Equal("Replace", page["ui.editor.replace"]);
        Assert.Equal("Today", page[UIStrings.PickerToday]);
    }

    /// <summary>A package may not rename a framework word, nor two packages one word.</summary>
    [Fact]
    public void PackageWordsShouldRefuseAKeyTheFrameworkOwns()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IUIStringsSource>(new PackageStrings(new Dictionary<string, string> { [UIStrings.PickerToday] = "Now" }));
        UIApplicationBuilder builder = new();

        _ = Assert.Throws<InvalidOperationException>(() => builder.Build(services.BuildServiceProvider(validateScopes: true)));
    }

    private sealed class PackageStrings(IReadOnlyDictionary<string, string> english) : IUIStringsSource
    {
        public IReadOnlyDictionary<string, string> English { get; } = english;
    }

    private static ServiceProvider BuildServices()
    {
        ServiceCollection services = new();

        return services.BuildServiceProvider(validateScopes: true);
    }
}
