using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The parts inside an item only a pointer uses — a tree's chevron, a row's grip, a column's resize handle — are hidden from a reader,
/// not named: the row or the caption they stand on is what the keyboard reaches and the reader hears.
/// </summary>
public sealed class PointerOnlyPartsRenderTests
{
    [Fact]
    public async Task ATreesChevronIsHiddenAndNamesNothing()
    {
        var html = await RenderedView.RenderAsync<ChevronView>();
        var chevron = RenderedView.FirstTag(RenderedView.From(html, "ui-tree-node__toggle"));

        AssertHidden(chevron);
    }

    [Fact]
    public async Task AListsAndATablesRowGripIsHiddenAndNamesNothing()
    {
        var html = await RenderedView.RenderAsync<RowGripRenderTests.GripView>();

        foreach (var root in new[] { "ui-items-view", "ui-table" })
        {
            var grip = RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, root), "ui-row__grip"));

            AssertHidden(grip);
            Assert.DoesNotContain("role=", grip, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AColumnsResizeHandleIsHiddenAndNamesNothing()
    {
        var html = await RenderedView.RenderAsync<RowRoleRenderTests.PressedRowView>();
        var handle = RenderedView.FirstTag(RenderedView.From(html, "ui-table__resizer"));

        AssertHidden(handle);
        Assert.DoesNotContain("role=", handle, StringComparison.Ordinal);
    }

    private static void AssertHidden(string tag)
    {
        Assert.Contains("aria-hidden=\"true\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", tag, StringComparison.Ordinal);
    }

    internal sealed class ChevronView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pointer-only-chevron";

        protected override IVisualComponent CreateContent()
            => new TreeComponent().SetItems([new TreeNode { Id = "root", Title = "Root", HasChildren = true }]);
    }
}
