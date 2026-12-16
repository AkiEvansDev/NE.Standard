using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A search is a select's field over a list that carries the search's text field: closed, the trigger is a select's — a named
/// combobox showing the chosen option, else the author's placeholder — and the field stands in the popup, before the listbox.
/// </summary>
public sealed class SearchFieldRenderTests
{
    [Fact]
    public async Task ASearchsTriggerIsASelectsNamedCombobox()
    {
        var trigger = RenderedView.FirstTag(RenderedView.From(Component(await RenderedView.RenderAsync<SearchFieldView>(), "chosen"), "ui-select__trigger"));

        Assert.StartsWith("<div", trigger, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", trigger, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"listbox\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-expanded=\"false\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Region\"", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChosenOptionIsDrawnInTheTriggerOnTheFirstPaint()
    {
        var search = Component(await RenderedView.RenderAsync<SearchFieldView>(), "chosen");
        var trigger = search[..search.IndexOf("ui-select__popup", StringComparison.Ordinal)];

        Assert.Contains($"{WebAttributes.SelectContent}=\"ashburn\"", trigger, StringComparison.Ordinal);
        Assert.Contains("Ashburn", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFreeTextSearchDrawsItsFreeTextValueOnTheFirstPaint()
    {
        var search = Component(await RenderedView.RenderAsync<SearchFieldView>(), "free");
        var root = RenderedView.FirstTag(search);
        var trigger = search[..search.IndexOf("ui-select__popup", StringComparison.Ordinal)];

        Assert.Contains(WebAttributes.SelectFreeText, root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectContent}=\"Reykjavik\"", trigger, StringComparison.Ordinal);
        Assert.Contains(">Reykjavik</span>", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAuthorsPlaceholderStandsInTheTriggerAndTheFieldSaysSearch()
    {
        var search = Component(await RenderedView.RenderAsync<SearchFieldView>(), "hinted");
        var placeholder = RenderedView.From(search, "ui-select__placeholder");
        var input = RenderedView.FirstTag(RenderedView.From(search, "ui-search__input"));

        Assert.StartsWith("Search regions", placeholder[(placeholder.IndexOf('>', StringComparison.Ordinal) + 1)..], StringComparison.Ordinal);
        Assert.Contains("placeholder=\"Search\"", input, StringComparison.Ordinal);
        Assert.DoesNotContain("Search regions", input, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSearchFieldIsAGhostUnlessItsAppearanceIsSet()
    {
        var view = await RenderedView.RenderAsync<SearchFieldView>();
        var ghost = RenderedView.FirstTag(RenderedView.From(Component(view, "chosen"), "ui-search__head"));
        var filled = RenderedView.FirstTag(RenderedView.From(Component(view, "filled"), "ui-search__head"));

        Assert.Contains("ui-input--ghost", ghost, StringComparison.Ordinal);
        Assert.Contains("ui-input--filled", filled, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSearchFieldIsAFieldsBoxUnderItsAppearanceAsAFieldIsUnderItsRoot()
    {
        var search = Component(await RenderedView.RenderAsync<SearchFieldView>(), "filled");
        var head = RenderedView.From(search, "ui-search__head");
        var field = RenderedView.FirstTag(RenderedView.From(search, "ui-search__field"));

        Assert.Contains("ui-field-box", field, StringComparison.Ordinal);
        Assert.True(head.IndexOf("ui-search__field", StringComparison.Ordinal) > 0, "The field does not stand under its head.");
    }

    [Fact]
    public async Task TheFieldStandsInThePopupBeforeTheListbox()
    {
        var search = Component(await RenderedView.RenderAsync<SearchFieldView>(), "chosen");
        var popup = RenderedView.From(search, "ui-select__popup");
        var field = popup.IndexOf("ui-search__input", StringComparison.Ordinal);
        var list = popup.IndexOf("class=\"ui-select__list\"", StringComparison.Ordinal);
        var option = popup.IndexOf("ui-select__option", StringComparison.Ordinal);

        Assert.DoesNotContain("role=\"listbox\"", RenderedView.FirstTag(popup), StringComparison.Ordinal);
        Assert.True(field > 0 && list > field && option > list, "The field does not stand over the listbox in the popup.");
        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(popup[list..]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFieldIsAnEditableComboboxOverTheList()
    {
        var input = RenderedView.FirstTag(RenderedView.From(Component(await RenderedView.RenderAsync<SearchFieldView>(), "chosen"), "ui-search__input"));

        Assert.Contains("role=\"combobox\"", input, StringComparison.Ordinal);
        Assert.Contains("aria-autocomplete=\"list\"", input, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Region\"", input, StringComparison.Ordinal);
        Assert.Contains("type=\"search\"", input, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASelectsListIsThePopupItself()
    {
        var popup = RenderedView.FirstTag(RenderedView.From(Component(await RenderedView.RenderAsync<SearchFieldView>(), "plain"), "ui-select__popup"));

        Assert.Contains("class=\"ui-select__popup ui-select__list\"", popup, StringComparison.Ordinal);
        Assert.Contains("role=\"listbox\"", popup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchAndFileSelectionInputsCarryTheirFormIdForOnSubmitBuffering()
    {
        var html = await RenderedView.RenderAsync<SearchAndSelectionFormView>();
        var searchInput = RenderedView.FirstTag(RenderedView.From(Component(html, "form-search"), "ui-search__input"));
        var fileSelection = RenderedView.FirstTag(RenderedView.From(Component(html, "form-file"), "ui-file-input__selection"));
        var imageSelection = RenderedView.FirstTag(RenderedView.From(Component(html, "form-image"), "ui-image-input__selection"));

        Assert.Contains($"{WebAttributes.FormId}=\"profile\"", searchInput, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FormId}=\"profile\"", fileSelection, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FormId}=\"profile\"", imageSelection, StringComparison.Ordinal);
    }

    /// <summary>The render from the component named <paramref name="name"/> to the next named one.</summary>
    private static string Component(string html, string name)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf($"{WebAttributes.Name}=\"", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    private static OptionItem[] Regions()
        => [new() { Id = "amsterdam", Title = "Amsterdam" }, new() { Id = "ashburn", Title = "Ashburn" }];

    internal sealed class SearchFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-search-field";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SearchComponent("chosen").SetTitle("Region").SetOptions(Regions()).SetValue("ashburn"))
                .AddChild(new SearchComponent("free").SetTitle("Region").SetAllowFreeText().SetOptions(Regions()).SetValue("Reykjavik"))
                .AddChild(new SearchComponent("hinted").SetPlaceholder("Search regions").SetOptions(Regions()))
                .AddChild(new SearchComponent("filled").SetSearchFieldAppearance(UIInputAppearance.Filled).SetOptions(Regions()))
                .AddChild(new SelectComponent("plain").SetOptions(Regions()));
    }

    internal sealed class SearchAndSelectionFormView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-search-selection-form";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SearchComponent("form-search").SetFormId("profile").SetOptions(Regions()))
                .AddChild(new FileInputComponent("form-file").SetFormId("profile"))
                .AddChild(new ImageInputComponent("form-image").SetFormId("profile"))
                .AddChild(new ButtonComponent("submit").SetTitle("Save").OnSubmit("profile", nameof(RenderedViewController.Act)));
    }
}
