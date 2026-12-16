using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// One way to build a search field: a text input's <c>SetSearch</c> — the search type, the search glyph, a clear and the framework's
/// word — and a menu's search is that same field, Filled and small.
/// </summary>
public sealed class SearchFieldTests
{
    [Fact]
    public void ASearchFieldIsTheSearchTypeWithTheGlyphAClearAndTheFrameworksWord()
    {
        TextInputComponent field = new TextInputComponent().SetSearch();

        Assert.Equal(UITextInputType.Search, field.Type);
        Assert.Equal(UIGlyphs.Search, field.PrefixIcon);
        Assert.True(field.ShowClearButton);
        Assert.Equal(UIStrings.SearchField, field.Placeholder);
        Assert.Null(field.DebounceMilliseconds);
    }

    [Fact]
    public void ASearchFieldTakesTheAuthorsPlaceholder()
        => Assert.Equal("Filter services", new TextInputComponent().SetSearch("Filter services").Placeholder);

    [Fact]
    public void AMenusSearchIsTheSameFieldFilledAndSmall()
    {
        TextInputComponent field = Assert.IsType<TextInputComponent>(new MenuComponent().SetSearch().ToggleContent);
        TextInputComponent plain = new TextInputComponent().SetSearch();

        Assert.Equal(plain.Type, field.Type);
        Assert.Equal(plain.PrefixIcon, field.PrefixIcon);
        Assert.Equal(plain.ShowClearButton, field.ShowClearButton);
        Assert.Equal(plain.Placeholder, field.Placeholder);
        Assert.Equal(UIInputAppearance.Filled, field.Appearance);
        Assert.Equal(UISize.Small, field.Size);
    }

    [Fact]
    public async Task ASearchFieldAndAMenusSearchWriteOneWord()
    {
        var html = await RenderedView.RenderAsync<SearchFieldsView>();

        Assert.Contains("placeholder=\"Search\"", RenderedView.From(html, "ui-menu"), StringComparison.Ordinal);
        Assert.Contains("placeholder=\"Search\"", RenderedView.From(html, "ui-text-input"), StringComparison.Ordinal);
    }

    internal sealed class SearchFieldsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-search-fields";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new TextInputComponent().SetSearch()).AddChild(new MenuComponent().SetSearch());
    }
}
