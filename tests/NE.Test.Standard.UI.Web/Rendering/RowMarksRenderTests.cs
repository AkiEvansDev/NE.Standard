using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// What a list's row is styled by is written on the row, never left for a rule to read off its template: a row whose template root
/// is disabled or loading says so, and a table with a pinned column says so on its root.
/// </summary>
public sealed class RowMarksRenderTests
{
    [Fact]
    public async Task AnItemsViewsRowIsIdleWhileItsTemplateRootIsDisabled()
    {
        var html = await RenderedView.RenderAsync<RowsView>();
        var list = RenderedView.From(html, "ui-items-view");

        Assert.Contains(WebAttributes.RowIdle, RowTag(list, "off"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowIdle, RowTag(list, "on"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATreesRowIsIdleWhileItsNodeFaceIsDisabledThroughItsWrapper()
    {
        var html = await RenderedView.RenderAsync<RowsView>();
        var tree = RenderedView.From(html, "ui-tree");

        Assert.Contains(WebAttributes.RowIdle, RowTag(tree, "off"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowIdle, RowTag(tree, "on"), StringComparison.Ordinal);
        // The node face's wrapper is no row of its own.
        Assert.DoesNotContain(WebAttributes.RowIdle, RenderedView.FirstTag(RenderedView.From(tree, "ui-tree__node")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATableWithAPinnedColumnSaysSoOnItsRootAndOneWithoutDoesNot()
    {
        var html = await RenderedView.RenderAsync<RowsView>();
        var pinned = RenderedView.From(html, "ui-table");
        var plain = RenderedView.From(pinned[RenderedView.FirstTag(pinned).Length..], "ui-table");

        Assert.Contains("ui-table--pinned", RenderedView.FirstTag(pinned), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-table--pinned", RenderedView.FirstTag(plain), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the first element keyed by <paramref name="key"/>: the row, written before its parts.</summary>
    private static string RowTag(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Key}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No row keyed {key}.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);
    }

    internal sealed class RowsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-marks";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "on", Title = "On" }, new TextItem { Id = "off", Title = "Off", Enabled = false }]))
                .AddChild(new TreeComponent().SetItems([new TreeNode { Id = "on", Title = "On" }, new TreeNode { Id = "off", Title = "Off", Enabled = false }]))
                .AddChild(new TableComponent()
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name", pinned: true)
                    .SetItems([new TextItem { Id = "a", Title = "A" }])
                )
                .AddChild(new TableComponent()
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name")
                    .SetItems([new TextItem { Id = "b", Title = "B" }])
                );
    }
}
