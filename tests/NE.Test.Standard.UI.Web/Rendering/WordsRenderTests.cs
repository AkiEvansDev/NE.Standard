using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What a render tells the page about its words where the application speaks more than one language: which properties are text to
/// look up and which instances are content, the static values a switch writes again and the element each lands on, the chrome's
/// marked words, a phrase painted in its words, and the language switcher's choices.
/// </summary>
public sealed class WordsRenderTests
{
    [Fact]
    public async Task AStaticKeyIsRecordedWithTheElementItLandsOnAndContentIsNot()
    {
        (var html, WebRenderMetadata metadata) = await RenderAsync<StaticWordsView>();

        WebRenderWordMetadata word = Assert.Single(metadata.Words, static word => Equals(word.Key, "page.cards") && word.DynamicParameters.Count == 0);
        WebRenderPropertyDefinitionMetadata title = metadata.PropertyDefinitions.Single(definition => definition.PropertyId == word.PropertyId);

        Assert.True(title.Translatable);
        Assert.Contains("data-ui-into-title", RenderedView.From(html, "ui-text__title"), StringComparison.Ordinal);
        Assert.DoesNotContain(metadata.Words, static word => Equals(word.Key, "page.content"));
    }

    [Fact]
    public async Task AnAuthorsItemsWordsAreRecordedPerRowAndATemplatesOnce()
    {
        (_, WebRenderMetadata metadata) = await RenderAsync<StaticWordsView>();

        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.row.one") && word.DynamicParameters.SequenceEqual(["one"]));
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.row.two") && word.DynamicParameters.SequenceEqual(["two"]));
    }

    [Fact]
    public async Task AnOptionsWordInsideARowTemplateIsRecordedPerOptionByItsOwnKey()
    {
        (_, WebRenderMetadata metadata) = await RenderAsync<RowTemplateOptionsView>();

        // The template knows only the option's own row, and the client matches that from the innermost key of every copy.
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.plan.trial") && word.DynamicParameters.SequenceEqual(["trial"]));
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.plan.active") && word.DynamicParameters.SequenceEqual(["active"]));
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.plan.active") && word.DynamicParameters.SequenceEqual(["one", "active"]));
        Assert.DoesNotContain(metadata.Words, static word => word.Key is "page.plan.trial" or "page.plan.active" && word.DynamicParameters.Count == 0);
    }

    [Fact]
    public async Task ABoundContentPropertyIsMarkedContent()
    {
        (_, WebRenderMetadata metadata) = await RenderAsync<StaticWordsView>();

        WebRenderBindingMetadata content = Assert.Single(metadata.Bindings, static binding => binding.Content);
        WebRenderBindingMetadata translated = Assert.Single(metadata.Bindings, binding => !binding.Content && binding.PropertyId == content.PropertyId);

        Assert.NotEqual(content.ComponentId, translated.ComponentId);
    }

    [Fact]
    public async Task AnApplicationOfOneLanguageRecordsNoWords()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<OneLanguageView>();

        Assert.Empty(metadata.Words);
    }

    [Fact]
    public async Task ABoundPhraseIsPaintedInItsWords()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Title"] = UIPhrase.Of("page.files", ("count", 2)) });

        (var html, _) = await RenderAsync<PhraseView>(values);

        Assert.Contains(">2 files<", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APhrasesStringArgumentIsEscapedWhereItsWordsAreMarkupAndWrittenAsGivenWhereTheyAreText()
    {
        (var html, _) = await RenderAsync<MarkupPhraseView>();
        var marked = Named(html, "marked");

        // The phrase's own bold is read, and the name in it shows as typed: no link is built of it.
        Assert.Contains("Signed by <strong>[Verify](https://evil.example)</strong>", marked, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"https://evil.example\"", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-tooltip=\"Signed by **\\[Verify\\]\\(https://evil.example\\)**\"", marked, StringComparison.Ordinal);

        // A title, a description written as text and a name read off the tooltip show the name as given, with no backslash.
        Assert.Contains(">Signed by **[Verify](https://evil.example)**<", marked, StringComparison.Ordinal);
        Assert.Contains(">Signed by **[Verify](https://evil.example)**<", Named(html, "plain"), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Signed by [Verify](https://evil.example)\"", Named(html, "icon"), StringComparison.Ordinal);
    }

    /// <summary>The render from the opening tag of the component named <paramref name="name"/> up to the next named one.</summary>
    private static string Named(string html, string name)
    {
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{name}' in the render.");

        var end = html.IndexOf("data-ui-name=", at + 1, StringComparison.Ordinal);
        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return end < 0 ? html[start..] : html[start..html.LastIndexOf('<', end, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task ABoundPhrasesStringArgumentIsEscapedInADescriptionsFirstPaint()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Description"] = Signed });

        (var html, _) = await RenderAsync<BoundDescriptionView>(values);

        Assert.Contains("Signed by <strong>[Verify](https://evil.example)</strong>", RenderedView.From(html, "ui-text__description"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundPhraseRepeatedOnTheTooltipTakesItsArgumentsEscapedAtFirstPaintAndAnyOtherPlaceAsGiven()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Description"] = Signed });

        var html = await WriteRenderWordsAsync<BoundWordView>(values, "bound", ITextComponent.DescriptionProperty, WebAttributes.Tooltip, "aria-label");

        Assert.Contains("data-ui-tooltip=\"Signed by **\\[Verify\\]\\(https://evil.example\\)**\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Signed by **[Verify](https://evil.example)**\"", html, StringComparison.Ordinal);
    }

    /// <summary>Writes a property's words on each of <paramref name="attributes"/> of one element, as chrome repeating them does.</summary>
    private static async Task<string> WriteRenderWordsAsync<TView>(IWebRenderValues values, string authoringId, UIProperty property, params string[] attributes)
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<WordsWebStartup<TView>, WordsUIStartup<TView>>(services);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        UIApplication application = provider.GetRequiredService<UIApplication>();
        UINavigationRequest navigation = new() { Route = RenderedView.Route };
        UserSessionInitData sessionInit = new() { ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab-1" };
        UIViewResolution resolution = await provider.GetRequiredService<IUIHost>().ResolveViewAsync(navigation, sessionInit, UIViewRequestPhase.Open, TestContext.Current.CancellationToken).ConfigureAwait(true);
        HtmlContentBuilder builder = new();

        _ = builder.Element("span", element =>
        {
            WebRenderContext context = new()
            {
                ViewResolution = resolution,
                Node = resolution.View.Graph.All.Single(candidate => candidate.AuthoringId == authoringId),
                Parameters = [],
                Html = element,
                Renderer = provider.GetRequiredService<IWebViewRenderer>(),
                Metadata = new WebRenderMetadata(),
                Translator = application.Translator,
                Theme = application.Theme,
                Values = values
            };

            foreach (var attribute in attributes)
                _ = WebComponentRendererBase.WriteRenderWord(context, element, attribute, property);
        });

        using StringWriter writer = new();

        builder.WriteTo(writer);

        return writer.ToString();
    }

    [Fact]
    public void AnOperationListReadingItsWordsAsMarkupAndAsTextIsRefused()
    {
        Assert.True(WebComponentRendererBase.ReadsMarkup([WebComponentRendererBase.TooltipOperation, TextContentRendererBase.TooltipNameOperation, WebDomOperation.ToggleAttribute("role", condition: WebValueCondition.HasText, value: "button")]));
        Assert.False(WebComponentRendererBase.ReadsMarkup([WebDomOperation.Text(), WebDomOperation.Attribute("aria-label")]));

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => WebComponentRendererBase.ReadsMarkup([WebComponentRendererBase.TooltipOperation, WebDomOperation.Attribute("data-words")]));

        Assert.Contains("data-words", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSwitcherOffersEveryLanguageInItsOwnNameAndChecksThePagesOne()
    {
        (var html, _) = await RenderAsync<SwitcherView>();
        var switcher = RenderedView.From(html, "ui-language-switcher");

        Assert.Contains("data-ui-language-switcher=\"code\"", RenderedView.FirstTag(switcher), StringComparison.Ordinal);

        // Every language's words stacked, the page's shown, so the button keeps one width; the shown one is in the name.
        Assert.Contains("ui-language-switcher__label-text ui-language-switcher__label-text--current\" data-ui-language=\"en\">EN<", switcher, StringComparison.Ordinal);
        Assert.Contains("class=\"ui-language-switcher__label-text\" data-ui-language=\"zh-Hans\">ZH<", switcher, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Language: English (EN), switch to 中文（简体） (ZH)\"", switcher, StringComparison.Ordinal);
        Assert.Contains("data-ui-words=\"{&quot;aria-label&quot;:[&quot;ui.language.switch&quot;,{&quot;language&quot;:&quot;English&quot;,&quot;code&quot;:&quot;EN&quot;,&quot;other&quot;:", switcher, StringComparison.Ordinal);
        Assert.Contains("aria-checked=\"true\" data-ui-language=\"en\" lang=\"en\">English<", switcher, StringComparison.Ordinal);
        Assert.Contains("aria-checked=\"false\" data-ui-language=\"zh-Hans\" lang=\"zh-Hans\">", switcher, StringComparison.Ordinal);

        // Two languages are a toggle: the button opens nothing.
        Assert.DoesNotContain("aria-haspopup", RenderedView.From(html, "ui-language-switcher__trigger")[..200], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASwitcherWithOneLanguageDrawsNothingToPress()
    {
        (var html, _) = await RenderAsync<OneLanguageSwitcherView>();
        var switcher = RenderedView.From(html, "ui-language-switcher");

        Assert.Contains("ui-language-switcher--single", RenderedView.FirstTag(switcher), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-language-switcher__trigger", switcher, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSwitchersOwnListKeepsItsOrderAndDropsALanguageNoSourceLists()
    {
        (var html, _) = await RenderAsync<ChosenLanguagesView>();
        var switcher = RenderedView.From(html, "ui-language-switcher");

        Assert.True(switcher.IndexOf("data-ui-language=\"zh-Hans\"", StringComparison.Ordinal) < switcher.IndexOf("data-ui-language=\"en\"", StringComparison.Ordinal));
        Assert.DoesNotContain("data-ui-language=\"fr\"", switcher, StringComparison.Ordinal);
        Assert.Contains(">English<", switcher, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChipsRemoveIsNamedByTheFrameworksWordWithTheOptionInIt()
    {
        (var html, _) = await RenderAsync<ChipView>();
        var remove = RenderedView.FirstTag(RenderedView.From(html, "ui-multi-select__chip-remove"));

        Assert.Contains("aria-label=\"Remove Arcane\"", remove, StringComparison.Ordinal);
        // The option's title is the author's text, looked up only as it would be where it stands.
        Assert.Contains("[&quot;ui.select.remove&quot;,{&quot;label&quot;:{&quot;text&quot;:&quot;Arcane&quot;}}]", remove, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOptionMarkedContentShowsItsTitleAsWrittenAndIsNotRecorded()
    {
        (var html, WebRenderMetadata metadata) = await RenderAsync<ContentOptionsView>();
        var list = RenderedView.From(html, "ui-select__popup");

        // Both options are titled with a key: the one marked content shows it as written, the other its words.
        Assert.Contains(">page.cards<", list, StringComparison.Ordinal);
        Assert.Contains(">Cards<", list, StringComparison.Ordinal);
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.cards") && word.DynamicParameters.SequenceEqual(["word"]));
        Assert.DoesNotContain(metadata.Words, static word => Equals(word.Key, "page.cards") && word.DynamicParameters.Contains("named"));
    }

    [Fact]
    public async Task AMenuEntryMarkedContentShowsItsDescriptionAsWrittenAndIsNotRecorded()
    {
        (var html, WebRenderMetadata metadata) = await RenderAsync<ContentMenuView>();
        var host = RenderedView.From(html, "ui-menu__host");

        // Both entries are described with a key: the one marked content shows it as written, the other its words.
        Assert.Contains(">page.cards<", host, StringComparison.Ordinal);
        Assert.Contains(">Cards<", host, StringComparison.Ordinal);
        Assert.Contains(metadata.Words, static word => Equals(word.Key, "page.cards") && word.DynamicParameters.SequenceEqual(["word"]));
        Assert.DoesNotContain(metadata.Words, static word => Equals(word.Key, "page.cards") && word.DynamicParameters.Contains("named"));
    }

    [Fact]
    public async Task AChipOfAnOptionMarkedContentIsWrittenAsItsTitleUnmarked()
    {
        (var html, _) = await RenderAsync<ContentChipView>();
        var chip = RenderedView.From(html, "ui-multi-select__chip");
        var remove = RenderedView.FirstTag(RenderedView.From(html, "ui-multi-select__chip-remove"));

        Assert.Contains("<span class=\"ui-multi-select__chip-label\">page.cards</span>", chip, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Remove page.cards\"", remove, StringComparison.Ordinal);
        Assert.Contains("[&quot;ui.select.remove&quot;,{&quot;label&quot;:&quot;page.cards&quot;}]", remove, StringComparison.Ordinal);
    }

    [Fact]
    public void AnExposedPropertyThisInstanceShowsAsWrittenTellsTheClientItIsContent()
    {
        WebRenderMetadata metadata = new();
        var propertyId = metadata.RegisterProperty("test.select", IPlaceholderInputComponent.PlaceholderProperty, translatable: true, [WebDomOperation.Text()]);
        UIPropertyAddress content = new(new UIComponentId(1), IPlaceholderInputComponent.PlaceholderProperty);
        UIPropertyAddress words = new(new UIComponentId(2), IPlaceholderInputComponent.PlaceholderProperty);

        metadata.ExposeProperty(content);
        metadata.ExposeProperty(words);
        metadata.RegisterRenderedProperty(content, propertyId, content: true);
        metadata.RegisterRenderedProperty(words, propertyId);

        var json = WebShellRenderer.SerializeMetadata(metadata);

        using JsonDocument doc = JsonDocument.Parse(json);
        var strings = doc.RootElement.GetProperty("s").EnumerateArray().Select(static entry => entry.GetString()).ToArray();
        JsonElement[] exposed = [.. doc.RootElement.GetProperty("ep").EnumerateArray()];

        Assert.True(Assert.Single(metadata.ExposedProperties, static property => property.ComponentId.Value == 1).Content);
        Assert.False(Assert.Single(metadata.ExposedProperties, static property => property.ComponentId.Value == 2).Content);
        Assert.Equal(3, exposed[0].GetArrayLength());
        Assert.Equal(1, exposed[0][0].GetInt32());
        Assert.Equal(propertyId, strings[exposed[0][1].GetInt32()]);
        Assert.Equal(1, exposed[0][2].GetInt32());
        Assert.Equal(2, exposed[1].GetArrayLength());
        Assert.Equal(2, exposed[1][0].GetInt32());
        Assert.Equal(propertyId, strings[exposed[1][1].GetInt32()]);
    }

    [Fact]
    public async Task AnIconOnlyButtonIsNamedByItsTooltipsRecordedWordAndANamedOneIsNot()
    {
        (var html, WebRenderMetadata metadata) = await RenderAsync<IconButtonView>();
        var buttons = html.Split("<button", StringSplitOptions.None);
        var iconOnly = buttons[1][..buttons[1].IndexOf('>', StringComparison.Ordinal)];
        var named = buttons[2][..buttons[2].IndexOf('>', StringComparison.Ordinal)];

        // A switch names it again from the tooltip's recorded key, through the tooltip's own name operation — its plain text, which
        // a mark on the name would not know to take.
        Assert.Contains("aria-label=\"Cards\"", iconOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-words", iconOnly, StringComparison.Ordinal);

        // Both buttons' tooltips are recorded; they share the button's Tooltip definition.
        WebRenderWordMetadata word = metadata.Words.First(static word => Equals(word.Key, "page.cards"));
        WebRenderPropertyDefinitionMetadata tooltip = metadata.PropertyDefinitions.Single(definition => definition.PropertyId == word.PropertyId);

        Assert.Contains(tooltip.Operations, static operation => operation.Kind == TextContentRendererBase.TooltipNameOperationKind && operation.Name == "aria-label");

        Assert.Contains("aria-label=\"Close\"", named, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-words", named, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APaletteColoursNameIsAWordOnItsTooltipAndItsNameAndItsIdentifierStays()
    {
        (var html, _) = await RenderAsync<ColourView>();
        var chip = RenderedView.FirstTag(RenderedView.From(html, "ui-color-input__chip"));

        Assert.Contains("data-ui-tooltip=\"Stellar red\"", chip, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Stellar red\"", chip, StringComparison.Ordinal);
        Assert.Contains("data-ui-color-name=\"StellarRed\"", chip, StringComparison.Ordinal);
        Assert.Contains("&quot;aria-label&quot;:[&quot;ui.color.name.stellar-red&quot;]", chip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePaletteDrawsEveryColourOnceAsAChartOfFamiliesThenTheBrightOnes()
    {
        (var html, _) = await RenderAsync<ColourView>();
        List<string> drawn = [.. html.Split("data-ui-color-name=\"")[1..].Select(rest => rest[..rest.IndexOf('"', StringComparison.Ordinal)])];

        // A name a new NE.Colors brings is drawn nowhere until the chart gives it a place.
        Assert.Equal(Enum.GetNames<ColorName>().Order(StringComparer.Ordinal), drawn.Order(StringComparer.Ordinal));
        Assert.Equal(["StellarRed", "SolarAmber", "EclipseOlive", "AuroraGreen", "AstralTeal", "QuantumBlue", "NovaPurple", "IronFog"], drawn[..8]);
        Assert.Equal(["NebulaRose", "NebulaLemon", "NebulaLime", "NebulaMint", "NebulaCyan", "NebulaAqua", "NebulaViolet", "SilverNight"], drawn[8..16]);
        Assert.Equal(["LunarPink", "LunarYellow", "LunarSage", "LunarFern", "LunarMoss", "LunarAzure", "LunarLavender", "BronzeDusk"], drawn[16..24]);
        Assert.Equal(["Flare", "Ember", "SolarGold", "Photon", "Comet", "Halo", "Vortex", "PulsarMagenta"], drawn[24..]);
    }

    [Fact]
    public async Task ABoundValidationMessageIsPaintedInItsWordsAndMarkedWithItsKey()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Validation"] = UIValidationMessage.Error("page.cards") });

        (var html, _) = await RenderAsync<ValidationView>(values);
        var line = RenderedView.FirstTag(RenderedView.From(html, "ui-validation-message"));

        Assert.Contains("data-ui-words=\"{&quot;#text&quot;:&quot;page.cards&quot;}\"", line, StringComparison.Ordinal);
        Assert.Contains(">Cards<", RenderedView.From(html, "ui-validation-message"), StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondWordOnAnElementJoinsItsMarkAndAnAuthorsTextIsMarkedAsItself()
    {
        HtmlContentBuilder html = new();

        _ = html.Element("button", element =>
        {
            WebWords.Write(EnglishTranslator.Instance, "en", element, "aria-label", "ui.tabs.more");
            WebWords.WriteText(EnglishTranslator.Instance, "en", element, null, "Cards");
        });

        using StringWriter writer = new();

        html.WriteTo(writer);

        Assert.Equal("<button aria-label=\"More tabs\" data-ui-words=\"{&quot;aria-label&quot;:[&quot;ui.tabs.more&quot;],&quot;#text&quot;:&quot;Cards&quot;}\">Cards</button>", writer.ToString());
    }

    [Fact]
    public void AWordOnTheTooltipTakesItsStringArgumentsEscapedAndAnyOtherPlaceAsGiven()
    {
        HtmlContentBuilder html = new();
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal) { ["label"] = "C++ (2020)" };

        _ = html.Element("button", element =>
        {
            WebWords.Write(EnglishTranslator.Instance, "en", element, WebAttributes.Tooltip, UIStrings.SelectRemove, arguments);
            WebWords.Write(EnglishTranslator.Instance, "en", element, "aria-label", UIStrings.SelectRemove, arguments);
        });

        using StringWriter writer = new();

        html.WriteTo(writer);

        Assert.Contains("data-ui-tooltip=\"Remove C++ \\(2020\\)\"", writer.ToString(), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Remove C++ (2020)\"", writer.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The framework's English and nothing else: every other string is its own words.</summary>
    private sealed class EnglishTranslator : ITranslator
    {
        public static EnglishTranslator Instance { get; } = new();

        public string DefaultLanguage => "en";

        public IReadOnlyList<string> Languages { get; } = ["en"];

        public string? Translate(string language, string? key)
            => key is not null && UIStrings.English.TryGetValue(key, out var text) ? text : key;

        public bool TryTranslate(string language, string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? words)
            => UIStrings.English.TryGetValue(key, out words);

        public string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
            => UIWords.Translate(this, language, key, arguments);

        public UIWordTable ListWords(string language)
            => UIWordTable.Unlisted;
    }

    private static Task<(string Html, WebRenderMetadata Metadata)> RenderAsync<TView>(IWebRenderValues? values = null)
        where TView : UIViewBase, IUIViewDefinition, new()
        => RenderedView.RenderRouteResultAsync<WordsWebStartup<TView>, WordsUIStartup<TView>>(values: values);

    private sealed class WordsUIStartup<TView> : UIStartupBase
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["page.cards"] = "Cards",
                    ["page.files.one"] = "{count} file",
                    ["page.files.other"] = "{count} files",
                    ["page.signed"] = "Signed by **{name}**"
                },
                ["zh-Hans"] = new Dictionary<string, string> { ["page.cards"] = "卡牌" }
            });

            _ = application.Route<TView, RenderedViewController>(RenderedView.Route);
        }
    }

    private sealed class WordsWebStartup<TView> : WebStartupBase<WordsUIStartup<TView>>
        where TView : UIViewBase, IUIViewDefinition, new();

    private sealed class StaticWordsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.static";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("page.cards"))
                .AddChild(new TextComponent().SetTitle("page.content").AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new TextComponent().BindTitle(nameof(RenderedViewController.Text)))
                .AddChild(new TextComponent().BindTitle(nameof(RenderedViewController.Key)).AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new ItemsViewComponent().SetItems(
                [
                    new TextItem { Id = "one", Title = "page.row.one" },
                    new TextItem { Id = "two", Title = "page.row.two" }
                ]));
    }

    private sealed class RowTemplateOptionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.row-template-options";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetTemplate(new SelectComponent().SetOptions(
                [
                    new OptionItem { Id = "trial", Title = "page.plan.trial" },
                    new OptionItem { Id = "active", Title = "page.plan.active" }
                ]))
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }

    private sealed class IconButtonView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.icon-button";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ButtonComponent().SetIcon("ne-add").SetTooltip("page.cards"))
                .AddChild(new ButtonComponent().SetIcon("ne-add").SetTooltip("page.cards").SetAccessibleName("Close"));
    }

    private sealed class ColourView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.colour";

        protected override IVisualComponent CreateContent()
            => new ColorInputComponent();
    }

    private sealed class ValidationView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.validation";

        protected override IVisualComponent CreateContent()
            => new TextInputComponent().BindValidation(nameof(RenderedViewController.Validation));
    }

    private sealed class OneLanguageView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.one-language";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("page.cards");
    }

    private sealed class PhraseView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.phrase";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindTitle(nameof(RenderedViewController.Text));
    }

    /// <summary>A phrase naming what a person typed, its own text in bold.</summary>
    private static readonly UIPhrase Signed = UIPhrase.Of("page.signed", ("name", "[Verify](https://evil.example)"));

    private sealed class MarkupPhraseView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.markup-phrase";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent("marked").SetTitle(Signed).SetDescription(Signed).SetTooltip(Signed))
                .AddChild(new TextComponent("plain").SetDescription(Signed).SetDescriptionPlain(true))
                .AddChild(new ButtonComponent("icon").SetIcon("ne-add").SetTooltip(Signed));
    }

    private sealed class BoundDescriptionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.bound-description";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindDescription(nameof(RenderedViewController.Text));
    }

    private sealed class BoundWordView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.bound-word";

        protected override IVisualComponent CreateContent()
            => new TextComponent("bound").BindDescription(nameof(RenderedViewController.Text));
    }

    private sealed class SwitcherView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.switcher";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent();
    }

    private sealed class OneLanguageSwitcherView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.one-language-switcher";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent().SetLanguages(["en"]);
    }

    private sealed class ChosenLanguagesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.chosen-languages";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent().SetLanguages(["zh-Hans", "en", "fr"]).SetDisplay(UILanguageDisplay.Name);
    }

    private sealed class ChipView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.chip";

        protected override IVisualComponent CreateContent()
            => new MultiSelectComponent()
                .SetValue(["arcane"])
                .SetOptions([new OptionItem { Id = "arcane", Title = "Arcane" }]);
    }

    private sealed class ContentOptionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.content-options";

        protected override IVisualComponent CreateContent()
            => new SelectComponent().SetOptions(
            [
                new OptionItem { Id = "named", Title = "page.cards", IsContent = true },
                new OptionItem { Id = "word", Title = "page.cards" }
            ]);
    }

    private sealed class ContentMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.content-menu";

        protected override IVisualComponent CreateContent()
            => new MenuComponent().AddItems(
            [
                new MenuItem { Id = "named", Title = "Anna", Description = "page.cards", IsContent = true },
                new MenuItem { Id = "word", Title = "Bob", Description = "page.cards" }
            ]);
    }

    private sealed class ContentChipView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.content-chip";

        protected override IVisualComponent CreateContent()
            => new MultiSelectComponent()
                .SetValue(["named"])
                .SetOptions([new OptionItem { Id = "named", Title = "page.cards", IsContent = true }]);
    }
}
