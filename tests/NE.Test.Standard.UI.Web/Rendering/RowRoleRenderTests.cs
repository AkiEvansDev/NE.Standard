using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>What a host with rows is to a screen reader, and what a chosen row says, written on the first paint.</summary>
public sealed class RowRoleRenderTests
{
    [Fact]
    public async Task AChoosableListOfWordsIsAListboxOfOptions()
    {
        var html = await RenderedView.RenderAsync<RowView>();
        var view = RenderedView.From(html, "ui-items-view");

        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(view), StringComparison.Ordinal);
        Assert.Contains("data-ui-key=\"one\" role=\"option\" data-ui-selected aria-selected=\"true\"", view, StringComparison.Ordinal);
        Assert.Contains("data-ui-key=\"two\" role=\"option\" aria-selected=\"false\"", view, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AClientBuiltRowIsTheRoleTheServersRowsAre()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<RowView>();

        WebRenderItemsTemplateMetadata listbox = metadata.ItemsTemplates.First(static entry => entry.ItemWrapperRole == "option");

        Assert.True(listbox.AnnouncesSelection);
        Assert.Contains(metadata.ItemsTemplates, static entry => entry.ItemWrapperRole == "listitem" && !entry.AnnouncesSelection);
        Assert.Contains(metadata.ItemsTemplates, static entry => entry.Composite?.ItemRole == "row" && entry.AnnouncesSelection);
        Assert.Contains(metadata.ItemsTemplates, static entry => entry.Composite?.ItemRole == "treeitem" && entry.AnnouncesSelection);
    }

    [Fact]
    public async Task RowsHoldingButtonsAreAListsItems()
    {
        var html = await RenderedView.RenderAsync<RowView>();
        var view = html[html.IndexOf("data-ui-name=\"buttons\"", StringComparison.Ordinal)..];

        Assert.Contains("role=\"list\"", view[..view.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("role=\"listitem\"", view, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChoosableTableIsAMultiSelectableGrid()
    {
        var html = await RenderedView.RenderAsync<RowView>();
        var table = RenderedView.From(html, "ui-table");
        var root = RenderedView.FirstTag(table);

        Assert.Contains("role=\"grid\"", root, StringComparison.Ordinal);
        Assert.Contains("aria-multiselectable=\"true\"", root, StringComparison.Ordinal);
        Assert.Contains("role=\"gridcell\"", table, StringComparison.Ordinal);
        Assert.Contains("aria-selected=\"false\"", table, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATableWhoseRowsArePressedIsAGridThatChoosesNothing()
    {
        var html = await RenderedView.RenderAsync<PressedRowView>();
        var table = RenderedView.From(html, "ui-table");
        var root = RenderedView.FirstTag(table);

        Assert.Contains("role=\"grid\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-multiselectable", root, StringComparison.Ordinal);
        Assert.Contains("role=\"gridcell\"", table, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-selected", table, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATableThatIsOnlyReadIsATable()
    {
        var html = await RenderedView.RenderAsync<PressedRowView>();
        var table = html[html.IndexOf("data-ui-name=\"read\"", StringComparison.Ordinal)..];

        Assert.Contains("role=\"table\"", table[..table.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("role=\"cell\"", table, StringComparison.Ordinal);
    }

    /// <summary>The header's keyboard sizes a column from its caption: the handle is focusable but no stop of the Tab order.</summary>
    [Fact]
    public async Task AColumnsResizeHandleIsNoTabStop()
    {
        var html = await RenderedView.RenderAsync<PressedRowView>();
        var handle = RenderedView.FirstTag(RenderedView.From(html, "ui-table__resizer"));

        Assert.Contains("tabindex=\"-1\"", handle, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListOfWordsPressedIsAListboxOfOptionsThatChooseNothing()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<PressedRowView>();
        var view = RenderedView.From(html, "ui-items-view");

        Assert.Contains("role=\"listbox\"", RenderedView.FirstTag(view), StringComparison.Ordinal);
        Assert.Contains("role=\"option\"", view, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-selected", view[..view.IndexOf("ui-table", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains(metadata.ItemsTemplates, static entry => entry.ItemWrapperRole == "option" && !entry.AnnouncesSelection);
    }

    [Fact]
    public async Task AChoosableTreesRowsSayWhetherTheyAreChosen()
    {
        var html = await RenderedView.RenderAsync<RowView>();

        Assert.Contains("role=\"treeitem\"", RenderedView.From(html, "ui-tree"), StringComparison.Ordinal);
        Assert.Contains("aria-selected=\"false\"", RenderedView.From(html, "ui-tree__row"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APopupMenusEntriesAreMenuItems()
    {
        var html = await RenderedView.RenderAsync<RowView>();
        var menu = RenderedView.From(html, "ui-split-button__menu");

        Assert.Contains("role=\"menu\"", menu, StringComparison.Ordinal);
        Assert.Contains("role=\"menuitem\"", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASidebarsEntriesAreNoMenuItems()
    {
        var html = await RenderedView.RenderAsync<RowView>();
        var sidebar = html[html.IndexOf("data-ui-name=\"sidebar\"", StringComparison.Ordinal)..];

        sidebar = sidebar[..sidebar.IndexOf("ui-split-button", StringComparison.Ordinal)];

        Assert.DoesNotContain("role=\"menuitem\"", sidebar, StringComparison.Ordinal);
        Assert.Contains("role=\"checkbox\"", sidebar, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARightClickMenusEntriesAreMenuItemsNamedOrNot()
    {
        var html = await RenderedView.RenderAsync<RightClickMenuView>();
        var unnamed = RenderedView.From(html, "ui-context-menu");
        var named = RenderedView.From(RenderedView.From(html, "ui-tabs-view"), "ui-context-menu");

        unnamed = unnamed[..unnamed.IndexOf("ui-tabs-view", StringComparison.Ordinal)];

        foreach (var menu in new[] { unnamed, named })
        {
            Assert.Contains("role=\"menuitem\"", menu, StringComparison.Ordinal);

            // The host is the menu; the list it holds is not a second one.
            Assert.StartsWith("<div class=\"ui-context-menu\"", menu, StringComparison.Ordinal);
            Assert.Contains("role=\"menu\"", RenderedView.FirstTag(menu), StringComparison.Ordinal);
            Assert.DoesNotContain("role=", RenderedView.FirstTag(RenderedView.From(menu, "ui-menu")), StringComparison.Ordinal);
        }

        // The tab menu is a region of its strip, not the strip's context menu slot, and still a popup's.
        Assert.Contains("role=\"separator\"", named, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyAHostWhoseRowRaisesARemovalTakesDelete()
    {
        var removing = await RenderedView.RenderAsync<RemovingRowView>();
        var plain = await RenderedView.RenderAsync<PressedRowView>();

        Assert.Contains("data-ui-rows-remove", RenderedView.FirstTag(RenderedView.From(removing, "ui-items-view")), StringComparison.Ordinal);
        Assert.Contains("data-ui-rows-remove", RenderedView.FirstTag(RenderedView.From(removing, "ui-table")), StringComparison.Ordinal);
        Assert.Contains("data-ui-rows-remove", RenderedView.FirstTag(RenderedView.From(removing, "ui-tree")), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-rows-remove", plain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACommandBarIsAToolbar()
    {
        var html = await RenderedView.RenderAsync<RemovingRowView>();

        Assert.Contains("role=\"toolbar\"", RenderedView.FirstTag(RenderedView.From(html, "ui-command-bar")), StringComparison.Ordinal);
    }

    internal sealed class RowView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-roles";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetSelectionMode(UISelectionMode.One).SetSelectedKey("one").SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }]))
                .AddChild(new ItemsViewComponent("buttons").SetTemplate(new ButtonComponent().SetTitle("Open")).SetItems([new TextItem { Id = "x", Title = "X" }]))
                .AddChild(new TableComponent().SetSelectionMode(UISelectionMode.Many).AddTextColumn("Name", nameof(TextItem.Title)).SetItems([new TextItem { Id = "r", Title = "Row" }]))
                .AddChild(new TreeComponent().SetSelectionMode(UISelectionMode.One).SetItems([new TreeNode { Id = "n", Title = "Node" }]))
                .AddChild(new MenuComponent("sidebar").SetItems([new MenuItem { Id = "home", Title = "Home", Url = "/" }, new MenuItem { Id = "check", Title = "Check", Kind = UIMenuItemKind.Check }]))
                .AddChild(new SplitButtonComponent().SetTitle("Run").SetItems([new MenuItem { Id = "other", Title = "Other" }]));
    }

    /// <summary>Hosts whose rows are pressed but never chosen, and a table that is only read.</summary>
    internal sealed class PressedRowView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-roles.pressed";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "one", Title = "One" }]).OnItemClickWithItemKey(nameof(RenderedViewController.Act)))
                .AddChild(new TableComponent().AddTextColumn("Name", nameof(TextItem.Title)).SetResizableColumns(true).SetItems([new TextItem { Id = "r", Title = "Row" }]).OnItemClickWithItemKey(nameof(RenderedViewController.Act)))
                .AddChild(new TableComponent("read").AddTextColumn("Name", nameof(TextItem.Title)).SetItems([new TextItem { Id = "q", Title = "Quiet" }]));
    }

    /// <summary>A list, a table and a tree whose rows raise a removal, and a command bar.</summary>
    internal sealed class RemovingRowView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-roles.removing";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "one", Title = "One" }]).OnItemRemoveWithItemKey(nameof(RenderedViewController.Act)))
                .AddChild(new TableComponent().AddTextColumn("Name", nameof(TextItem.Title)).SetItems([new TextItem { Id = "r", Title = "Row" }]).OnItemRemoveWithItemKey(nameof(RenderedViewController.Act)))
                .AddChild(new TreeComponent().SetItems([new TreeNode { Id = "n", Title = "Node" }]).OnItemRemoveWithItemKey(nameof(RenderedViewController.Act)))
                .AddChild(new CommandBarComponent().SetItems([new ButtonItem { Id = "copy", Title = "Copy" }]));
    }

    internal sealed class RightClickMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-roles.right-click";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ButtonComponent().SetTitle("Owner").SetContextMenu(new MenuComponent().SetItems([new MenuItem { Id = "copy", Title = "Copy" }])))
                .AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "tab", Title = "Tab" }]).SetTabMenuEntries(UITabMenuEntries.Rename));
    }
}
