using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What a menu, a trail and a tab strip are styled by is written on the element styled at the first paint, never left for a rule to
/// read off its parts: a group holding the current entry, a caption's row, a word at an entry's end, the popup a menu fills, a trail's
/// collapsed and last shown steps, and a strip none of whose tabs closes.
/// </summary>
public sealed class NavigationMarksRenderTests
{
    [Fact]
    public async Task AGroupHoldingTheCurrentEntryIsMarkedAndOneWithoutIsNot()
    {
        var menu = RenderedView.From(await RenderedView.RenderAsync<MarksView>(), "ui-menu");

        Assert.Contains(WebAttributes.MenuHoldsCurrent, RowTag(menu, "current-inside"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuHoldsCurrent, RowTag(menu, "plain-group"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACaptionsAndARulesRowAreMarkedAndAnEntrysIsNot()
    {
        var menu = RenderedView.From(await RenderedView.RenderAsync<MarksView>(), "ui-menu");

        Assert.Contains(WebAttributes.MenuPassiveRow, RowTag(menu, "caption"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.MenuPassiveRow, RowTag(menu, "rule"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuPassiveRow, RowTag(menu, "plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntryShowingAValueOrAChordSaysSo()
    {
        var menu = RenderedView.From(await RenderedView.RenderAsync<MarksView>(), "ui-menu");

        Assert.Contains("data-ui-menu-item-value", EntryTag(menu, "status"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.MenuItemShortcut, EntryTag(menu, "save"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-menu-item-value", EntryTag(menu, "plain"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuItemShortcut, EntryTag(menu, "plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePopupAMenuFillsWearsTheMenusSurface()
    {
        var html = await RenderedView.RenderAsync<MarksView>();

        Assert.Contains($"{WebAttributes.MenuSurface}=\"background\"", RenderedView.FirstTag(RenderedView.From(html, "ui-context-menu")), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.MenuSurface}=\"tinted\"", RenderedView.FirstTag(RenderedView.From(html, "ui-split-button__menu")), StringComparison.Ordinal);
        // A menu standing on the page names no popup.
        Assert.Equal(2, html.Split(WebAttributes.MenuSurface).Length - 1);
    }

    [Fact]
    public async Task ATrailMarksItsCollapsedStepsAndTheTiersEachStepIsTheLastShownIn()
    {
        var trail = RenderedView.From(await RenderedView.RenderAsync<MarksView>(), "ui-breadcrumbs");

        Assert.DoesNotContain(WebAttributes.StepEnd, RowTag(trail, "home"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.StepEnd}=\"base sm\"", RowTag(trail, "files"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.StepCollapsed}=\"base sm\"", RowTag(trail, "report"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.StepEnd}=\"base sm md xl xxl\"", RowTag(trail, "report"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.StepCollapsed, RowTag(trail, "files"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStepsStripMarksTheStepsBeforeTheSelectedKeyAsCompletedAndTheSelectedOneAsCurrent()
    {
        var steps = RenderedView.From(await RenderedView.RenderAsync<MarksView>(), "ui-steps");

        Assert.Contains(WebAttributes.StepCompleted, RowTag(steps, "plan"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Selected, RowTag(steps, "plan"), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.Selected, RowTag(steps, "address"), StringComparison.Ordinal);
        Assert.Contains("aria-current=\"step\"", RowTag(steps, "address"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.StepCompleted, RowTag(steps, "address"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.StepCompleted, RowTag(steps, "confirm"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Selected, RowTag(steps, "confirm"), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.StepEnd}=\"base sm md xl xxl\"", RowTag(steps, "confirm"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStripNoneOfWhoseTabsClosesSaysSoAndOneWithAClosableTabDoesNot()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var fixedStrip = RenderedView.From(html, "ui-tabs-view");
        var openStrip = RenderedView.From(fixedStrip[RenderedView.FirstTag(fixedStrip).Length..], "ui-tabs-view");

        Assert.Contains(WebAttributes.TabsNoneRemovable, RenderedView.FirstTag(fixedStrip), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TabsNoneRemovable, RenderedView.FirstTag(openStrip), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the first element keyed by <paramref name="key"/>: the row, written before its parts.</summary>
    private static string RowTag(string html, string key)
        => RenderedView.FirstTag(html[RowStart(html, key)..]);

    /// <summary>The opening tag of the row's first element inside it: a menu's entry.</summary>
    private static string EntryTag(string html, string key)
    {
        var start = RowStart(html, key);

        return RenderedView.FirstTag(html[(start + RowTag(html, key).Length)..]);
    }

    private static int RowStart(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Key}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No row keyed {key}.");

        return html.LastIndexOf('<', at, StringComparison.Ordinal);
    }

    internal sealed class MarksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.navigation-marks";

        protected override IVisualComponent CreateContent()
        {
            SplitButtonComponent split = new SplitButtonComponent().SetTitle("More").SetItems([new MenuItem { Id = "copy", Title = "Copy" }]);

            _ = split.Menu.SetSurface(UISurfaceStyle.Tinted);

            return new StackPanelComponent()
                .AddChild(new MenuComponent().SetItems(
                [
                    new MenuItem { Id = "caption", Kind = UIMenuItemKind.Header, Title = "Files" },
                    new MenuItem { Id = "plain", Title = "Plain" },
                    new MenuItem { Id = "current-inside", Title = "Reports", Items = { new MenuItem { Id = "weekly", Title = "Weekly", Selected = true } } },
                    new MenuItem { Id = "plain-group", Title = "Archive", Items = { new MenuItem { Id = "old", Title = "Old" } } },
                    new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
                    new MenuItem { Id = "status", Kind = UIMenuItemKind.Select, Title = "Status", Value = "Running", Items = { new MenuItem { Id = "running", Kind = UIMenuItemKind.Check, Title = "Running" } } },
                    new MenuItem { Id = "save", Title = "Save", Shortcut = "Ctrl+S" }
                ]))
                .AddChild(new CardComponent().SetContextMenu(new MenuComponent().SetSurface(UISurfaceStyle.Background).SetItems([new MenuItem { Id = "rename", Title = "Rename" }])))
                .AddChild(split)
                .AddChild(new BreadcrumbsComponent().SetItems(
                [
                    new BreadcrumbItem { Id = "home", Title = "Home" },
                    new BreadcrumbItem { Id = "files", Title = "Files" },
                    new BreadcrumbItem { Id = "report", Title = "Report", Visibility = UIResponsive<UIVisibility>.Create(UIVisibility.Collapsed, md: UIVisibility.Visible) }
                ]))
                .AddChild(new StepsComponent().SetSelectedKey("address").SetItems(
                [
                    new TextItem { Id = "plan", Title = "Plan" },
                    new TextItem { Id = "address", Title = "Address" },
                    new TextItem { Id = "confirm", Title = "Confirm" }
                ]))
                .AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "a", Title = "A", CanRemove = false }, new TabItem { Id = "b", Title = "B", CanRemove = false }]))
                .AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "c", Title = "C", CanRemove = false }, new TabItem { Id = "d", Title = "D" }]));
        }
    }
}
