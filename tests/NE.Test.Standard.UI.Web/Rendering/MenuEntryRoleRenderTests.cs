using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A menu entry is drawn on an anchor, which without an address has no role: on the page an entry that acts and goes nowhere is a
/// button, one with an address the anchor's link, a caption and a rule nothing; in a popup menu every entry keeps its menu role.
/// </summary>
public sealed class MenuEntryRoleRenderTests
{
    [Fact]
    public async Task AnEntryOnThePageThatGoesNowhereIsAButton()
    {
        var menu = PageMenu(await RenderedView.RenderAsync<EntryRolesView>());

        Assert.Contains("role=\"button\"", EntryTag(menu, "act"), StringComparison.Ordinal);
        Assert.Contains("role=\"button\"", EntryTag(menu, "group"), StringComparison.Ordinal);
        Assert.Contains("role=\"button\"", EntryTag(menu, "status"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntryWithAnAddressIsTheAnchorsLink()
    {
        var entry = EntryTag(PageMenu(await RenderedView.RenderAsync<EntryRolesView>()), "go");

        Assert.Contains("href=\"/reports\"", entry, StringComparison.Ordinal);
        Assert.DoesNotContain("role=", entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACaptionAndARuleRenderAsPlainBlocksWithoutButtonChromeAndACheckIsACheckbox()
    {
        var menu = PageMenu(await RenderedView.RenderAsync<EntryRolesView>());
        var popup = RenderedView.From(await RenderedView.RenderAsync<EntryRolesView>(), "ui-context-menu");
        var caption = EntryTag(menu, "caption");
        var rule = EntryTag(menu, "rule");

        Assert.StartsWith($"<div class=\"{WebClassNames.MenuHeader}\" data-ui-", caption, StringComparison.Ordinal);
        Assert.DoesNotContain(WebClassNames.Button, caption, StringComparison.Ordinal);
        Assert.DoesNotContain("role=", caption, StringComparison.Ordinal);

        Assert.StartsWith($"<div class=\"{WebClassNames.MenuSeparator}\" data-ui-", rule, StringComparison.Ordinal);
        Assert.DoesNotContain(WebClassNames.Button, rule, StringComparison.Ordinal);
        Assert.DoesNotContain("role=", rule, StringComparison.Ordinal);

        var popupRule = EntryTag(popup, "popup-rule");
        Assert.StartsWith($"<div class=\"{WebClassNames.MenuSeparator}\" data-ui-", popupRule, StringComparison.Ordinal);
        Assert.Contains("role=\"separator\"", popupRule, StringComparison.Ordinal);

        Assert.Contains("role=\"checkbox\"", EntryTag(menu, "wrap"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APopupMenusEntryIsAMenuItemWithOrWithoutAnAddress()
    {
        var popup = RenderedView.From(await RenderedView.RenderAsync<EntryRolesView>(), "ui-context-menu");

        Assert.Contains("role=\"menuitem\"", EntryTag(popup, "rename"), StringComparison.Ordinal);
        Assert.Contains("role=\"menuitem\"", EntryTag(popup, "open"), StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"button\"", popup, StringComparison.Ordinal);
    }

    /// <summary>A template's address is bound, so each row's own: the clone says no role a row with an address would have to undo, and
    /// carries the acting mark the client gives the button's role through while its row holds no address.</summary>
    [Fact]
    public async Task AnEntrysTemplateCarriesTheActingMarkAndNoButtonRole()
    {
        var menu = PageMenu(await RenderedView.RenderAsync<BoundEntryRolesView>());
        var template = menu[menu.IndexOf("<template", StringComparison.Ordinal)..];
        var body = template[..template.IndexOf("</template>", StringComparison.Ordinal)];

        Assert.Contains(WebClassNames.MenuItem, body, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.MenuEntryActing, body, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"button\"", body, StringComparison.Ordinal);
    }

    /// <summary>Only an entry that acts takes the mark: a caption, a rule and a check stay as they are, and a popup's entry is a menu
    /// item's, whose role never follows an address.</summary>
    [Fact]
    public async Task OnlyAnActingEntryOnThePageCarriesTheActingMark()
    {
        var menu = PageMenu(await RenderedView.RenderAsync<EntryRolesView>());
        var popup = RenderedView.From(await RenderedView.RenderAsync<EntryRolesView>(), "ui-context-menu");

        Assert.Contains(WebAttributes.MenuEntryActing, EntryTag(menu, "act"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.MenuEntryActing, EntryTag(menu, "go"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.MenuEntryActing, EntryTag(menu, "status"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuEntryActing, EntryTag(menu, "caption"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuEntryActing, EntryTag(menu, "rule"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuEntryActing, EntryTag(menu, "wrap"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuEntryActing, popup, StringComparison.Ordinal);
    }

    private static string PageMenu(string html)
        => RenderedView.From(html, WebClassNames.Menu);

    /// <summary>The opening tag of the row's first element inside it: a menu's entry.</summary>
    private static string EntryTag(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Key}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No row keyed {key}.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return RenderedView.FirstTag(html[(start + RenderedView.FirstTag(html[start..]).Length)..]);
    }

    private sealed class EntryRolesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.menu-entry-roles";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MenuComponent().SetItems(
                [
                    new MenuItem { Id = "caption", Kind = UIMenuItemKind.Header, Title = "Files" },
                    new MenuItem { Id = "act", Title = "Refresh" },
                    new MenuItem { Id = "go", Title = "Reports", Url = "/reports" },
                    new MenuItem { Id = "group", Title = "Archive", Items = { new MenuItem { Id = "old", Title = "Old", Url = "/old" } } },
                    new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
                    new MenuItem { Id = "status", Kind = UIMenuItemKind.Select, Title = "Status", Value = "Running", Items = { new MenuItem { Id = "running", Kind = UIMenuItemKind.Check, Title = "Running" } } },
                    new MenuItem { Id = "wrap", Kind = UIMenuItemKind.Check, Title = "Wrap" }
                ]))
                .AddChild(new CardComponent().SetContextMenu(new MenuComponent().SetItems(
                [
                    new MenuItem { Id = "rename", Title = "Rename" },
                    new MenuItem { Id = "popup-rule", Kind = UIMenuItemKind.Separator },
                    new MenuItem { Id = "open", Title = "Open", Url = "/open" }
                ])));
    }

    private sealed class BoundEntryRolesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.menu-entry-roles-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().BindItems("Items"));
    }
}
