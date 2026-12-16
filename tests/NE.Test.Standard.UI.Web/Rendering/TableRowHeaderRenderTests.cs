using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A table's rows are named by a header cell (<c>role="rowheader"</c>) a screen reader says as it moves between rows: the first column's
/// while none is marked — past a column with no caption —, the marked column's in its place.
/// </summary>
public sealed class TableRowHeaderRenderTests
{
    [Fact]
    public async Task TheFirstColumnHeadsTheRowsWhileNoneIsMarked()
    {
        var table = await TableAsync("plain");
        var header = FirstRowHeader(table);

        Assert.Equal(2, Count(table, "role=\"rowheader\""));
        Assert.Contains(">one<", header, StringComparison.Ordinal);
        Assert.DoesNotContain(">One<", header, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMarkedColumnHeadsTheRowsInsteadOfTheFirst()
    {
        var table = await TableAsync("marked");
        var header = FirstRowHeader(table);

        Assert.Equal(2, Count(table, "role=\"rowheader\""));
        Assert.Contains(">One<", header, StringComparison.Ordinal);
        Assert.DoesNotContain(">one<", header, StringComparison.Ordinal);
    }

    /// <summary>A column with no caption is a glyph's or a control's: the first captioned column heads the rows past it.</summary>
    [Fact]
    public async Task AColumnWithNoCaptionIsPassedOver()
    {
        var table = await TableAsync("glyph");
        var header = FirstRowHeader(table);

        Assert.Equal(2, Count(table, "role=\"rowheader\""));
        Assert.Contains(">One<", header, StringComparison.Ordinal);
    }

    /// <summary>A row of one cell needs no header to be told apart from its own other cells: that cell stays a cell.</summary>
    [Fact]
    public async Task ASingleColumnTableHasNoRowHeader()
    {
        var table = await TableAsync("single");

        Assert.Equal(0, Count(table, "role=\"rowheader\""));
        Assert.Contains(">One<", table, StringComparison.Ordinal);
    }

    /// <summary>The first row header cell, from its role to the next cell's.</summary>
    private static string FirstRowHeader(string table)
    {
        var start = table.IndexOf("role=\"rowheader\"", StringComparison.Ordinal);

        Assert.True(start >= 0, "No row header in the table.");

        var end = table.IndexOf("role=\"", start + 1, StringComparison.Ordinal);

        return end < 0 ? table[start..] : table[start..end];
    }

    /// <summary>The render of the table named <paramref name="name"/>, up to the next table.</summary>
    private static async Task<string> TableAsync(string name)
    {
        var html = await RenderedView.RenderAsync<RowHeaderView>().ConfigureAwait(true);
        var start = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No table named {name} in the render.");

        var table = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = table.IndexOf("data-ui-name=\"", table.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next > 0 ? table[..next] : table;
    }

    private static int Count(string html, string mark)
        => html.Split(mark).Length - 1;

    internal sealed class RowHeaderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.table-row-header";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(Table("plain"))
                .AddChild(Table("marked").SetRowHeaderColumn("title"))
                .AddChild(new TableComponent("glyph")
                    .AddTextColumn("", nameof(TextItem.Id), key: "id")
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "title")
                    .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                )
                .AddChild(new TableComponent("single")
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "title")
                    .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }])
                );

        private static TableComponent Table(string id)
            => new TableComponent(id)
                .AddTextColumn("Number", nameof(TextItem.Id), key: "id")
                .AddTextColumn("Name", nameof(TextItem.Title), key: "title")
                .SetItems([new TextItem { Id = "one", Title = "One" }, new TextItem { Id = "two", Title = "Two" }]);
    }
}
