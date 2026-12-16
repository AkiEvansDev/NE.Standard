using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A searchable menu carries the empty template a search that leaves nothing shows, as a select's does: the framework's own words
/// unless the author gave the menu one; a menu with no search carries none.
/// </summary>
public sealed class MenuSearchEmptyRenderTests
{
    [Fact]
    public async Task ASearchableMenuCarriesTheFrameworksEmptyLine()
    {
        var menu = RenderedView.From(await RenderedView.RenderAsync<SearchableMenuView>(), "ui-menu");

        Assert.Contains("data-ui-empty-template", menu, StringComparison.Ordinal);
        Assert.Contains("Nothing to show.", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAuthorsEmptyTemplateIsTheOneASearchShows()
    {
        var menu = RenderedView.From(await RenderedView.RenderAsync<AuthoredEmptyMenuView>(), "ui-menu");

        Assert.Contains("No such page.", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing to show.", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMenuWithNoSearchCarriesNoEmptyLine()
        => Assert.DoesNotContain("data-ui-empty-template", RenderedView.From(await RenderedView.RenderAsync<PlainMenuView>(), "ui-menu"), StringComparison.Ordinal);

    internal sealed class SearchableMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-search-empty";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetSearch());
    }

    internal sealed class AuthoredEmptyMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-search-authored-empty";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetEmptyTemplate(new TextComponent().SetTitle("No such page.")).SetSearch());
    }

    internal sealed class PlainMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-plain";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent());
    }
}
