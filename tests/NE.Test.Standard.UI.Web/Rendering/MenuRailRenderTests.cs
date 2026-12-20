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
/// A rail is a menu with nothing to fold: it wears its class and its edge and no fold, whatever the author asked of it; the switch
/// the author asked for is kept for the list a phone's drawer draws the rail as, the rail's styles hiding it; an entry's badge says whether it was given a text at all, so an empty one can be drawn as a dot.
/// A menu whose display differs by breakpoint draws its base tier's shape, lists the tiers it is a rail in for the client, and keeps
/// the fold, the switch and the rail's size for whichever shape a width gives it.
/// </summary>
public sealed class MenuRailRenderTests
{
    [Fact]
    public async Task ARailWearsItsClassAndEdgeButNoFoldAndKeepsTheSwitchForItsDrawer()
    {
        var html = await RenderedView.RenderAsync<RailView>();
        var menu = RenderedView.FirstTag(RenderedView.From(html, "ui-menu"));

        Assert.Contains("ui-menu--rail", menu, StringComparison.Ordinal);
        Assert.Contains("ui-side--right", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-collapsed", menu, StringComparison.Ordinal);
        Assert.Contains("ui-collapsible__toggle", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListMenuKeepsItsFoldAndSwitch()
    {
        var html = await RenderedView.RenderAsync<FoldedListView>();
        var menu = RenderedView.FirstTag(RenderedView.From(html, "ui-menu"));

        Assert.DoesNotContain("ui-menu--rail", menu, StringComparison.Ordinal);
        Assert.Contains("data-ui-collapsed", menu, StringComparison.Ordinal);
        Assert.Contains("ui-collapsible__toggle", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailIsMediumUnlessItsSizeSaysOtherwise()
    {
        var medium = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<RailView>(), "ui-menu"));
        var large = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<LargeRailView>(), "ui-menu"));

        Assert.Contains("ui-menu--medium", medium, StringComparison.Ordinal);
        Assert.Contains("ui-menu--large", large, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-menu--medium", large, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListMenuWearsNoRailSize()
    {
        var menu = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<SizedListView>(), "ui-menu"));

        Assert.DoesNotContain("ui-menu--small", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-menu--medium", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailThatIsAListOnAWideScreenDrawsTheRailAndListsItsRailTiers()
    {
        var html = await RenderedView.RenderAsync<RailThenListView>();
        var menu = RenderedView.FirstTag(RenderedView.From(html, "ui-menu"));

        Assert.Contains("ui-menu--rail", menu, StringComparison.Ordinal);
        Assert.Contains("data-ui-menu-rail-tiers=\"base sm md\"", menu, StringComparison.Ordinal);
        Assert.Contains("ui-menu--medium", menu, StringComparison.Ordinal);
        Assert.Contains("data-ui-collapsed", menu, StringComparison.Ordinal);
        Assert.Contains("ui-collapsible__toggle", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListThatIsARailFromTheMediumWidthDrawsTheListAndListsItsRailTiers()
    {
        var menu = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<ListThenRailView>(), "ui-menu"));

        Assert.DoesNotContain("ui-menu--rail", menu, StringComparison.Ordinal);
        Assert.Contains("data-ui-menu-rail-tiers=\"md xl xxl\"", menu, StringComparison.Ordinal);
        Assert.Contains("ui-menu--large", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMenuOfOneShapeListsNoTiers()
    {
        Assert.DoesNotContain("data-ui-menu-rail-tiers", await RenderedView.RenderAsync<RailView>(), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-menu-rail-tiers", await RenderedView.RenderAsync<FoldedListView>(), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-menu-rail-tiers", await RenderedView.RenderAsync<SameTiersView>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnsetSpacingLeavesTheGapToTheStylesheet()
    {
        var rail = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<RailView>(), "ui-menu"));
        var spaced = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<SpacedListView>(), "ui-menu"));

        Assert.DoesNotContain("--ui-menu-spacing", rail, StringComparison.Ordinal);
        Assert.Contains("--ui-menu-spacing: 6px", spaced, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEmptyBadgeTitleIsMarkedGivenAndAMissingOneIsNot()
    {
        var html = await RenderedView.RenderAsync<RailView>();

        var dot = RenderedView.FirstTag(RenderedView.From(EntryOf(html, "Main"), "ui-text__badge"));
        var count = RenderedView.FirstTag(RenderedView.From(EntryOf(html, "All chats"), "ui-text__badge"));
        var work = EntryOf(html, "Work");

        Assert.Contains("data-ui-badge-set", dot, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-badge-title", dot, StringComparison.Ordinal);
        Assert.Contains("data-ui-badge-set", count, StringComparison.Ordinal);
        Assert.Contains("data-ui-badge-title=\"compact\"", count, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text__badge", work, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-badge-set", work, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStaticMenuOmitsClientItemTemplateAndUnusedParts()
    {
        var html = await RenderedView.RenderAsync<RailView>();
        var work = EntryOf(html, "Work");
        var searchable = await RenderedView.RenderAsync<SearchableStaticMenuView>();
        var bound = await RenderedView.RenderAsync<ReboundMenuView>();

        Assert.DoesNotContain("data-ui-template=\"default\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-template=\"Submenu\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text__icon", work, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text__description", work, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-menu-item__shortcut", work, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-menu-item__value", work, StringComparison.Ordinal);

        Assert.DoesNotContain("data-ui-template=\"default\"", searchable, StringComparison.Ordinal);
        Assert.Contains("data-ui-empty-template", searchable, StringComparison.Ordinal);

        Assert.Contains("data-ui-template=\"default\"", bound, StringComparison.Ordinal);
        Assert.Contains("data-ui-template=\"Submenu\"", bound, StringComparison.Ordinal);
    }

    /// <summary>The entry whose title is <paramref name="title"/>, from its opening tag to its closing one.</summary>
    private static string EntryOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No entry titled {title}.");

        var start = html.LastIndexOf("<a ", at, StringComparison.Ordinal);

        return html[start..html.IndexOf("</a>", at, StringComparison.Ordinal)];
    }

    internal sealed class RailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-rail";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent()
                .SetDisplay(UIMenuDisplay.Rail)
                .SetSide(UISide.Right)
                .SetExpanded(false)
                .SetShowCollapseToggle(true)
                .AddItems(
                [
                    new MenuItem { Id = "all", Title = "All chats", BadgeTitle = "19", BadgeVariant = UIBadgeVariant.Primary },
                    new MenuItem { Id = "main", Title = "Main", BadgeTitle = string.Empty, BadgeVariant = UIBadgeVariant.Primary },
                    new MenuItem { Id = "work", Title = "Work", Selected = true }
                ])
            );
    }

    internal sealed class LargeRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-rail-large";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetDisplay(UIMenuDisplay.Rail).SetSize(UISize.Large).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class SizedListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-sized-list";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetSize(UISize.Small).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class SpacedListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-spaced-list";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetSpacing(6).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class RailThenListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-rail-then-list";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetDisplay(UIMenuDisplay.Rail, xl: UIMenuDisplay.List).SetExpanded(false).SetShowCollapseToggle(true).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class ListThenRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-list-then-rail";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetDisplay(UIMenuDisplay.List, md: UIMenuDisplay.Rail).SetSize(UISize.Large).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class SameTiersView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-same-tiers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetDisplay(UIMenuDisplay.Rail, md: UIMenuDisplay.Rail).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class FoldedListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-folded-list";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetExpanded(false).SetShowCollapseToggle(true).AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class SearchableStaticMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-searchable-static";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().SetSearch().AddItems([new MenuItem { Id = "all", Title = "All chats" }]));
    }

    internal sealed class ReboundMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-menu-rebound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().AddItems([new MenuItem { Id = "all", Title = "All chats" }]).BindItems("Items"));
    }
}
