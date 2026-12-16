using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The theme switcher's field is a select-shaped field — the caption, a combobox box in the form's appearance, a listbox of Light,
/// Dark and System — that chooses none: the shell is cached outside the theme, so the page marks the current one. The button beside it
/// keeps its look.
/// </summary>
public sealed class ThemeSwitcherRenderTests
{
    [Fact]
    public async Task TheFieldIsACaptionOverAFilledBoxAndAListOfThreeThemes()
    {
        var field = RenderedView.From(await RenderedView.RenderAsync<FieldView>(), "ui-switcher-field");
        var root = RenderedView.FirstTag(field);
        var box = RenderedView.FirstTag(RenderedView.From(field, "ui-select__trigger"));

        Assert.StartsWith("<span", root, StringComparison.Ordinal);
        Assert.Contains("ui-input--filled", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-theme-switcher=\"field\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-text-title", root, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-button", root, StringComparison.Ordinal);
        Assert.Contains(">Theme<", field, StringComparison.Ordinal);

        Assert.Contains("role=\"combobox\"", box, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"listbox\"", box, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Theme\"", box, StringComparison.Ordinal);

        Assert.Contains("role=\"listbox\"", field, StringComparison.Ordinal);
        Assert.Equal(3, Count(field, "role=\"option\""));

        foreach ((var theme, var words) in new[] { ("light", "Light"), ("dark", "Dark"), ("auto", "System") })
        {
            Assert.Equal(2, Count(field, $"data-ui-theme-choice=\"{theme}\""));
            Assert.Contains($">{words}<", field, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TheFieldChoosesNoThemeOfItsOwn()
    {
        var field = RenderedView.From(await RenderedView.RenderAsync<FieldView>(), "ui-switcher-field");

        Assert.Equal(3, Count(field, "aria-selected=\"false\""));
        Assert.DoesNotContain("aria-selected=\"true\"", field, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-theme-switcher__label-text--current", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFieldTakesTheAuthorsTitleAndAppearance()
    {
        var field = RenderedView.From(await RenderedView.RenderAsync<TitledFieldView>(), "ui-switcher-field");

        Assert.Contains("ui-input--filled", RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.Contains(">Colours<", field, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Colours\"", RenderedView.FirstTag(RenderedView.From(field, "ui-select__trigger")), StringComparison.Ordinal);
        Assert.DoesNotContain(">Theme<", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheButtonBesideTheFieldKeepsItsLook()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var button = RenderedView.FirstTag(RenderedView.From(html, "ui-button"));

        Assert.StartsWith("<button", button, StringComparison.Ordinal);
        Assert.Contains("ui-theme-switcher", button, StringComparison.Ordinal);
        Assert.Contains("ui-button--ghost", button, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-switcher-field", button, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheButtonCarriesItsIconSizeOnItsRootForTheGlyphEdge()
    {
        var html = await RenderedView.RenderAsync<SizedView>();
        var button = RenderedView.FirstTag(RenderedView.From(html, "ui-button"));

        // A glyph edge hangs the switcher by its glyph, which the root has to say (ui-button.less), as a text's root says it.
        Assert.Contains("data-ui-icon-size=\"small\"", button, StringComparison.Ordinal);
        Assert.Contains("ui-button--small", button, StringComparison.Ordinal);
    }

    private static int Count(string text, string value)
    {
        var count = 0;

        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    private sealed class FieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.theme-switcher.field";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ThemeSwitcherComponent().AsField())
                .AddChild(new ThemeSwitcherComponent());
    }

    private sealed class SizedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.theme-switcher.sized";

        protected override IVisualComponent CreateContent()
            => new ThemeSwitcherComponent().SetSize(UISize.Small).SetIconSize(UISize.Small);
    }

    private sealed class TitledFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.theme-switcher.titled-field";

        protected override IVisualComponent CreateContent()
            => new ThemeSwitcherComponent().AsField().SetTitle("Colours").SetFieldVariant(UIInputAppearance.Filled);
    }
}
