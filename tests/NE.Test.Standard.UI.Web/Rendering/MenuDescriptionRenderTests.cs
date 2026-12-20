using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A menu entry's description is its second line, bound from the item as its title is: the entry template carries the binding, and
/// an entry with none draws no line. Content entries keep it as written (<see cref="WordsRenderTests"/>).
/// </summary>
public sealed class MenuDescriptionRenderTests
{
    [Fact]
    public async Task TheEntryTemplateBindsTheDescription()
    {
        var template = RenderedView.From(await RenderedView.RenderAsync<BoundDescribedMenuView>(), "ui-menu-item");

        Assert.Contains("data-ui-bind-description=", template, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-description-type=", template, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-description-color=", template, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntrysDescriptionIsItsSecondLine()
    {
        var entry = EntryOf(await RenderedView.RenderAsync<DescribedMenuView>(), "Anna");

        Assert.Contains("data-ui-text-description", RenderedView.FirstTag(entry), StringComparison.Ordinal);
        Assert.Contains(">See you at eight<", RenderedView.From(entry, "ui-text__description"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntryWithNoDescriptionHasNoSecondLine()
        => Assert.DoesNotContain("data-ui-text-description", RenderedView.FirstTag(EntryOf(await RenderedView.RenderAsync<DescribedMenuView>(), "Bob")), StringComparison.Ordinal);

    [Fact]
    public async Task ACheckEntryBindsAndRendersItsBadge()
    {
        var html = await RenderedView.RenderAsync<DescribedMenuView>();
        var bound = await RenderedView.RenderAsync<BoundDescribedMenuView>();
        var checkEntry = EntryOf(html, "Word wrap");
        var checkTemplate = bound[bound.IndexOf("data-ui-menu-item-kind=\"check\"", StringComparison.Ordinal)..];

        Assert.Contains(">On<", checkEntry, StringComparison.Ordinal);
        Assert.Contains("ui-badge-variant--success", checkEntry, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-badge-title=", checkTemplate, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-badge-color=", checkTemplate, StringComparison.Ordinal);
    }

    /// <summary>The rendered entry titled <paramref name="title"/>, from its opening tag to its closing one; the templates hold no title.</summary>
    private static string EntryOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No entry titled {title}.");

        var start = html.LastIndexOf("<a ", at, StringComparison.Ordinal);

        return html[start..html.IndexOf("</a>", at, StringComparison.Ordinal)];
    }

    internal sealed class DescribedMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-description";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().AddItems(
            [
                new MenuItem { Id = "anna", Title = "Anna", Description = "See you at eight", BadgeTitle = "2" },
                new MenuItem { Id = "bob", Title = "Bob" },
                new MenuItem { Id = "wrap", Kind = UIMenuItemKind.Check, Title = "Word wrap", BadgeTitle = "On", BadgeVariant = UIBadgeVariant.Success, Checked = true }
            ]));
    }

    internal sealed class BoundDescribedMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-description-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().BindItems("Items"));
    }
}
