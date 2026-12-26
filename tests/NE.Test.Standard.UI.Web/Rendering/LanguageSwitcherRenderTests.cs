using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Actions;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A language switcher over a page in a language it does not offer names none of its own as current and shows the page's language as
/// a label that is never a choice; it shows a language's two-letter code and no chevron, two languages naming the one a press switches
/// to and more naming the page's language and opening a list; its field is a select-shaped field showing languages by name, a
/// listbox choosing the page's own or none; the colour input's pane is a focus holder.
/// </summary>
public sealed class LanguageSwitcherRenderTests
{
    [Fact]
    public async Task APageInALanguageTheSwitcherDoesNotOfferChecksNoneOfItsChoices()
    {
        var switcher = RenderedView.From(await RenderAsync<TwoLanguagesView, Russian>(), "ui-language-switcher");

        Assert.DoesNotContain("aria-checked=\"true\"", switcher, StringComparison.Ordinal);
        Assert.Equal(2, Count(switcher, "aria-checked=\"false\""));
    }

    [Fact]
    public async Task ABlankBoundAccessibleNameKeepsTheLanguageSwitchersFallbackAriaLabel()
    {
        var switcher = RenderedView.From(await RenderAsync<BoundBlankNameLanguageSwitcherView, Russian>(), "ui-language-switcher");
        var trigger = RenderedView.TagWith(switcher, "ui-language-switcher__trigger");

        Assert.Contains("aria-label=\"", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APageInALanguageTheSwitcherDoesNotOfferShowsItAsALabelOnly()
    {
        var switcher = RenderedView.From(await RenderAsync<TwoLanguagesView, Russian>(), "ui-language-switcher");
        var page = PageLabelOf(switcher, "ru");

        Assert.Contains(LanguageSwitcherComponentRenderer.PageLabelClassName, page, StringComparison.Ordinal);
        Assert.Contains(LanguageSwitcherComponentRenderer.CurrentLabelClassName, page, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden", page, StringComparison.Ordinal);
        Assert.Equal(1, Count(switcher, "data-ui-language=\"ru\""));
        Assert.Contains("data-ui-language=\"ru\">RU<", switcher, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Language: Русский (RU), switch to English (EN)\"", RenderedView.FirstTag(RenderedView.From(switcher, LanguageSwitcherComponentRenderer.TriggerClassName)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APageInAnOfferedLanguageChecksItAndHidesTheLanguagesOnlyThePageCanBeIn()
    {
        var switcher = RenderedView.From(await RenderAsync<TwoLanguagesView, English>(), "ui-language-switcher");
        var page = PageLabelOf(switcher, "ru");

        Assert.Equal(1, Count(switcher, "aria-checked=\"true\""));
        Assert.Contains("hidden", page, StringComparison.Ordinal);
        Assert.DoesNotContain(LanguageSwitcherComponentRenderer.CurrentLabelClassName, page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoLanguagesNameTheOneAPressSwitchesToEachInItself()
    {
        var trigger = RenderedView.FirstTag(RenderedView.From(await RenderAsync<TwoLanguagesView, English>(), LanguageSwitcherComponentRenderer.TriggerClassName));

        Assert.Contains("aria-label=\"Language: English (EN), switch to 中文（简体） (ZH)\"", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-haspopup", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThreeLanguagesOpenAListFromATwoLetterCodeWithNoChevron()
    {
        var switcher = RenderedView.From(await RenderAsync<ThreeLanguagesView, English>(), "ui-language-switcher");
        var trigger = RenderedView.FirstTag(RenderedView.From(switcher, LanguageSwitcherComponentRenderer.TriggerClassName));

        Assert.Contains("aria-label=\"Language: English (EN)\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"menu\"", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("chevron", switcher, StringComparison.Ordinal);
        Assert.Contains("data-ui-language=\"zh-Hans\">ZH<", switcher, StringComparison.Ordinal);
        Assert.Equal(3, Count(switcher, "role=\"menuitemradio\""));
    }

    [Fact]
    public async Task TheFieldIsACaptionOverABoxShowingTheLanguagesByNameAndAListboxChoosingThePagesOwn()
    {
        var field = RenderedView.From(await RenderAsync<TwoLanguagesFieldView, English>(), "ui-switcher-field");
        var root = RenderedView.FirstTag(field);
        var box = RenderedView.FirstTag(RenderedView.From(field, "ui-select__trigger"));

        Assert.Contains("data-ui-language-switcher=\"field\"", root, StringComparison.Ordinal);
        Assert.Contains("ui-input--filled", root, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-button", root, StringComparison.Ordinal);
        Assert.Contains(">Language<", field, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", box, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Language\"", box, StringComparison.Ordinal);
        Assert.Contains("data-ui-language=\"zh-Hans\">中文（简体）<", field, StringComparison.Ordinal);
        Assert.Equal(2, Count(field, "role=\"option\""));
        Assert.Equal(1, Count(field, "aria-selected=\"true\""));
        Assert.DoesNotContain("aria-checked", field, StringComparison.Ordinal);
        Assert.Contains("ui-select__chevron", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFieldOverALanguageItDoesNotOfferChoosesNoneAndShowsThePagesByName()
    {
        var field = RenderedView.From(await RenderAsync<TwoLanguagesFieldView, Russian>(), "ui-switcher-field");
        var page = PageLabelOf(field, "ru");

        Assert.DoesNotContain("aria-selected=\"true\"", field, StringComparison.Ordinal);
        Assert.Contains(LanguageSwitcherComponentRenderer.CurrentLabelClassName, page, StringComparison.Ordinal);
        Assert.Contains("data-ui-language=\"ru\">Русский<", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheColourPaneHoldsTheKeyboardAFieldInItLetsGo()
    {
        var popup = RenderedView.FirstTag(RenderedView.From(await RenderAsync<ColorView, English>(), "ui-color-input__popup"));

        Assert.Contains("tabindex=\"-1\"", popup, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.FocusHolder, popup, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the label text for <paramref name="language"/>, the first element naming it.</summary>
    private static string PageLabelOf(string switcher, string language)
    {
        var index = switcher.IndexOf($"data-ui-language=\"{language}\"", StringComparison.Ordinal);

        Assert.True(index >= 0, $"No {language} in the switcher.");

        return RenderedView.FirstTag(switcher[switcher.LastIndexOf('<', index, StringComparison.Ordinal)..]);
    }

    private static int Count(string text, string value)
    {
        var count = 0;

        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    private static Task<string> RenderAsync<TView, TLanguage>()
        where TView : UIViewBase, IUIViewDefinition, new()
        where TLanguage : IPageLanguage
        => RenderedView.RenderRouteAsync<SwitcherWebStartup<TView, TLanguage>, SwitcherUIStartup<TView, TLanguage>>();

    /// <summary>The page's language: the session starts in the default one.</summary>
    private interface IPageLanguage
    {
        static abstract string Language { get; }
    }

    private sealed class English : IPageLanguage
    {
        public static string Language => "en";
    }

    private sealed class Russian : IPageLanguage
    {
        public static string Language => "ru";
    }

    private sealed class SwitcherUIStartup<TView, TLanguage> : UIStartupBase
        where TView : UIViewBase, IUIViewDefinition, new()
        where TLanguage : IPageLanguage
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["page.cards"] = "Cards" },
                ["zh-Hans"] = new Dictionary<string, string> { ["page.cards"] = "卡牌" },
                ["ru"] = new Dictionary<string, string> { ["page.cards"] = "Карты" }
            });

            _ = application.ConfigureLocalization(static options => options.DefaultLanguage = TLanguage.Language);
            _ = application.Route<TView, RenderedViewController>(RenderedView.Route);
        }
    }

    private sealed class SwitcherWebStartup<TView, TLanguage> : WebStartupBase<SwitcherUIStartup<TView, TLanguage>>
        where TView : UIViewBase, IUIViewDefinition, new()
        where TLanguage : IPageLanguage;

    private sealed class TwoLanguagesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher.two-languages";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent().SetLanguages(["en", "zh-Hans"]);
    }

    private sealed class TwoLanguagesFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher.two-languages-field";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent().SetLanguages(["en", "zh-Hans"]).AsField();
    }

    private sealed class ThreeLanguagesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher.three-languages";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent();
    }

    private sealed class ColorView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher.color";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new ColorInputComponent());
    }

    private sealed class BoundBlankNameLanguageSwitcherView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.switcher.bound-blank-name";

        protected override IVisualComponent CreateContent()
            => new LanguageSwitcherComponent().SetLanguages(["en", "ru"]).BindAccessibleName(nameof(RenderedViewController.Text));
    }
}
