using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>The grip a draggable row is dragged by (<c>DragHandle</c>): drawn at each row's end on the first paint, and asked of the client for its own rows.</summary>
public sealed class RowGripRenderTests
{
    private const string Grip = "class=\"ui-row__grip\"";

    [Fact]
    public async Task AnItemsViewAndATableDraggedByGripsDrawOneAtTheEndOfEveryRow()
    {
        var html = await RenderedView.RenderAsync<GripView>();
        var list = RenderedView.From(html, "ui-items-view");
        var table = RenderedView.From(html, "ui-table");

        Assert.Contains(WebAttributes.RowsDragHandle, RenderedView.FirstTag(list), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowsDragHandle, RenderedView.FirstTag(table), StringComparison.Ordinal);
        Assert.Equal(4, CountOf(html, Grip));

        // The last thing in the row, after the template's own content, and hidden from a reader, who moves the row by the keyboard.
        var row = list[list.IndexOf("ui-items-view__item", StringComparison.Ordinal)..];
        var grip = row[row.LastIndexOf('<', row.IndexOf(Grip, StringComparison.Ordinal), StringComparison.Ordinal)..];

        Assert.StartsWith("<span", grip, StringComparison.Ordinal);
        Assert.Contains("aria-hidden=\"true\"", RenderedView.FirstTag(grip), StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", RenderedView.FirstTag(grip), StringComparison.Ordinal);
        Assert.StartsWith("</span></div>", grip[(grip.IndexOf('>', StringComparison.Ordinal) + 1)..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheGripStandsWhereThePlacementSaysAndAPinnedCellStandsPastAStartGrip()
    {
        var html = await RenderedView.RenderAsync<GripView>();

        Assert.Contains("ui-drag-handle--end", RenderedView.FirstTag(RenderedView.From(html, "ui-items-view")), StringComparison.Ordinal);
        Assert.Contains("ui-drag-handle--start", RenderedView.FirstTag(RenderedView.From(html, "ui-table")), StringComparison.Ordinal);

        // The second pinned column's offset, past the grips' track the stylesheet names while it leads.
        Assert.Contains("left:calc(var(--ui-table-pin-1) + var(--ui-table-grip-lead, 0px))", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowTheClientBuildsIsGivenItsGripByTheDecoratorAndAHostWithoutAHandleDrawsNone()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<PlainView>();

        Assert.DoesNotContain(Grip, html, StringComparison.Ordinal);
        Assert.All(metadata.ItemsTemplates, template => Assert.Null(template.RowDecorator));

        (_, WebRenderMetadata gripped) = await RenderedView.RenderResultAsync<GripView>();

        Assert.Equal(2, gripped.ItemsTemplates.Count(template => template.RowDecorator == "grip"));
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;

        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    internal sealed class GripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-grips";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .SetDraggable(true)
                    .SetDragHandle(true)
                    .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                )
                .AddChild(new TableComponent()
                    .SetDraggable(true)
                    .SetDragHandle(UIDragHandlePlacement.Start)
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name", pinned: true)
                    .AddTextColumn("Code", nameof(TextItem.Id), key: "code", pinned: true)
                    .SetItems([new TextItem { Id = "a", Title = "A" }, new TextItem { Id = "b", Title = "B" }])
                );
    }

    internal sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-grips-plain";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetDraggable(true).SetItems([new TextItem { Id = "one", Title = "One" }]))
                .AddChild(new TableComponent()
                    .SetDragHandle(true)
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name")
                    .SetItems([new TextItem { Id = "a", Title = "A" }])
                );
    }
}
