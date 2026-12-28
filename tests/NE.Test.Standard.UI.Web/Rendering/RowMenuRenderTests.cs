using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A row's own context menu waits in an inert template, its owner marked, rather than standing in every row: in the row template, from
/// which the client takes it out once, and in each row the server draws, painted, for that row alone. A component's menu outside the
/// rows stands in its owner as it always did, but a link's: its entries are anchors, which the parser would not leave inside an anchor.
/// </summary>
public sealed class RowMenuRenderTests
{
    [Fact]
    public async Task AMenuOutsideTheRowsStandsInItsOwner()
    {
        var html = await RenderedView.RenderAsync<RowMenuView>();
        var at = html.IndexOf($"{WebAttributes.Name}=\"plain\"", StringComparison.Ordinal);
        var owner = html[html.LastIndexOf('<', at, StringComparison.Ordinal)..];

        Assert.DoesNotContain(WebAttributes.ContextMenuLater, RenderedView.FirstTag(owner), StringComparison.Ordinal);
        Assert.False(InMenuTemplate(html, html.IndexOf("class=\"ui-context-menu\"", at, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task EveryRowsMenuWaitsInATemplateNamingItsOwnerAndTheOwnerIsMarked()
    {
        var html = await RenderedView.RenderAsync<RowMenuView>();
        List<int> menus = MenuHosts(html);

        // The plain owner's, the row template's, and one in each of the two rows the server drew.
        Assert.Equal(4, menus.Count);
        Assert.Equal(3, menus.FindAll(at => InMenuTemplate(html, at)).Count);
        Assert.Equal(3, Count(html, $"{WebAttributes.ContextMenuLater}"));

        var template = html.IndexOf($"<template {WebAttributes.ContextMenuTemplate}=\"", StringComparison.Ordinal);
        var owner = RenderedView.FirstTag(html[html.LastIndexOf('<', html.LastIndexOf(WebAttributes.ContextMenuLater, template, StringComparison.Ordinal), StringComparison.Ordinal)..]);
        var ownerId = ReadAttribute(owner, WebAttributes.Id);

        Assert.Equal(ownerId, ReadAttribute(RenderedView.FirstTag(html[template..]), WebAttributes.ContextMenuTemplate));
    }

    [Fact]
    public async Task ALinksMenuWaitsInATemplateWhereverItStandsItsOwnerMarked()
    {
        var html = await RenderedView.RenderAsync<LinkMenuView>();
        var at = html.IndexOf($"{WebAttributes.Name}=\"card\"", StringComparison.Ordinal);
        var owner = RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);

        Assert.StartsWith("<a ", owner, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuLater, owner, StringComparison.Ordinal);
        Assert.True(InMenuTemplate(html, html.IndexOf("class=\"ui-context-menu\"", at, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AMenuStandingInsideALinkWaitsInATemplate()
    {
        var html = await RenderedView.RenderAsync<LinkMenuView>();
        var at = html.IndexOf($"{WebAttributes.Name}=\"note\"", StringComparison.Ordinal);

        Assert.Contains(WebAttributes.ContextMenuLater, RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]), StringComparison.Ordinal);
        Assert.True(InMenuTemplate(html, html.IndexOf("class=\"ui-context-menu\"", at, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ARowTheServerDrewHoldsItsOwnMenuPaintedWithItsEntries()
    {
        var html = await RenderedView.RenderAsync<RowMenuView>();
        var row = html.IndexOf("data-ui-key=\"two\"", StringComparison.Ordinal);
        var menu = html.IndexOf("class=\"ui-context-menu\"", row, StringComparison.Ordinal);

        Assert.True(InMenuTemplate(html, menu));
        // The last row: its own menu holds the entry the page draws when it is wanted, after the menu's own entry templates.
        Assert.True(html.IndexOf(">Archive<", menu, StringComparison.Ordinal) > menu);
    }

    [Fact]
    public async Task ARowsSplitButtonMenuWaitsInATemplateWhileAStandaloneOneStandsInItsOwner()
    {
        var html = await RenderedView.RenderAsync<RowSplitButtonView>();
        var standalone = html[html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"standalone\"", StringComparison.Ordinal), StringComparison.Ordinal)..];

        Assert.DoesNotContain(WebAttributes.SplitMenuLater, RenderedView.FirstTag(standalone), StringComparison.Ordinal);
        Assert.Equal(3, Count(html, WebAttributes.SplitMenuLater));
        Assert.Equal(3, Count(html, $"<template {WebAttributes.SplitMenuTemplate}=\""));
    }

    [Fact]
    public async Task MenuAndTreeRowsRenderInlineContextMenuTriggerButtonsOnlyOnInteractiveRows()
    {
        var html = await RenderedView.RenderAsync<InlineTriggerRowMenuView>();
        var menuSection = RenderedView.From(html, "ui-menu");
        var treeSection = RenderedView.From(html, "ui-tree");

        Assert.Contains("ui-menu__item--more", menuSection, StringComparison.Ordinal);
        Assert.Contains("ui-menu__item-more", menuSection, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuTrigger, menuSection, StringComparison.Ordinal);

        var groupRowStart = menuSection.IndexOf("data-ui-key=\"builds\"", StringComparison.Ordinal);
        var moreAt = menuSection.IndexOf("ui-menu__item-more", groupRowStart, StringComparison.Ordinal);
        var submenuAt = menuSection.IndexOf("ui-menu__submenu", groupRowStart, StringComparison.Ordinal);
        Assert.True(moreAt > groupRowStart && submenuAt > moreAt);

        // Header and separator rows do not get an inline context-menu trigger button: only "builds" and its child "b1" do.
        Assert.Equal(2, Count(menuSection, "ui-menu__item-more"));

        Assert.Contains(WebClassNames.TreeNodeMore, treeSection, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuTrigger, treeSection, StringComparison.Ordinal);
    }

    /// <summary>Where each context menu's host starts.</summary>
    private static List<int> MenuHosts(string html)
    {
        List<int> found = [];

        for (var at = html.IndexOf("class=\"ui-context-menu\"", StringComparison.Ordinal); at >= 0; at = html.IndexOf("class=\"ui-context-menu\"", at + 1, StringComparison.Ordinal))
            found.Add(at);

        return found;
    }

    /// <summary>Whether the text at <paramref name="at"/> stands in a template a row's menu waits in, the nearest template still open there.</summary>
    private static bool InMenuTemplate(string html, int at)
    {
        var open = html.LastIndexOf("<template", at, StringComparison.Ordinal);
        var close = html.LastIndexOf("</template>", at, StringComparison.Ordinal);

        return open > close && RenderedView.FirstTag(html[open..]).Contains(WebAttributes.ContextMenuTemplate, StringComparison.Ordinal);
    }

    private static int Count(string html, string text)
    {
        var count = 0;

        for (var at = html.IndexOf(text, StringComparison.Ordinal); at >= 0; at = html.IndexOf(text, at + text.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    private static string ReadAttribute(string tag, string name)
    {
        var start = tag.IndexOf($"{name}=\"", StringComparison.Ordinal) + name.Length + 2;

        return tag[start..tag.IndexOf('"', start, StringComparison.Ordinal)];
    }

    internal sealed class RowMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-row-menu";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent("plain").SetContextMenu(CreateMenu()))
                .AddChild(new ItemsViewComponent()
                    .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                    .SetTemplate(new TextComponent()
                        .BindTitle(nameof(TextItem.Title), UIBindingScope.Relative)
                        .SetContextMenu(CreateMenu())
                    )
                );

        private static MenuComponent CreateMenu()
            => new MenuComponent().AddItems([new MenuItem { Id = "archive", Title = "Archive" }]);
    }

    internal sealed class LinkMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-link-menu";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("card")
                    .SetUrl("/chats/2")
                    .SetContextMenu(new MenuComponent().AddItems([new MenuItem { Id = "delete", Title = "Delete" }]))
                )
                .AddChild(new SurfaceComponent()
                    .SetUrl("/notes/1")
                    .SetContent(new TextComponent("note").SetTitle("Note").SetContextMenu(new MenuComponent().AddItems([new MenuItem { Id = "pin", Title = "Pin", Url = "/notes/1/pin" }])))
                );
    }

    internal sealed class RowSplitButtonView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-row-split-menu";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SplitButtonComponent("standalone").SetTitle("Actions").SetItems([new MenuItem { Id = "run", Title = "Run" }]))
                .AddChild(new ItemsViewComponent()
                    .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                    .SetTemplate(new SplitButtonComponent().SetTitle("More").SetItems([new MenuItem { Id = "branch", Title = "Branch" }]))
                );
    }

    internal sealed class InlineTriggerRowMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-inline-trigger-row-menu";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MenuComponent("nav")
                    .ConfigureDefaultTemplate(item => item.SetShowContextMenuButton(true).SetContextMenu(CreateMenu("New")))
                    .ConfigureSubmenu(sub => sub.ConfigureDefaultTemplate(item => item.SetShowContextMenuButton(true).SetContextMenu(CreateMenu("Rename"))))
                    .SetItems(
                        new MenuItem { Id = "hdr", Title = "Section", Kind = UIMenuItemKind.Header },
                        new MenuItem
                        {
                            Id = "builds",
                            Title = "Builds",
                            Expanded = true,
                            Items = { new MenuItem { Id = "b1", Title = "Build A" } }
                        },
                        new MenuItem { Id = "sep", Kind = UIMenuItemKind.Separator }
                    )
                )
                .AddChild(new TreeComponent("tree")
                    .ConfigureDefaultNode(node => node.SetShowContextMenuButton(true).SetContextMenu(CreateMenu("Delete")))
                    .SetItems(new TreeNode { Id = "n1", Title = "Node 1" })
                );

        private static MenuComponent CreateMenu(string title)
            => new MenuComponent().AddItems([new MenuItem { Id = title.ToLowerInvariant(), Title = title }]);
    }
}
