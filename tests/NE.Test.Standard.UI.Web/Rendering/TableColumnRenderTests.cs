using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>What a table's column says on the first paint beside its caption: an icon of its own, a start hidden, and rows that move.</summary>
public sealed partial class TableColumnRenderTests
{
    [Fact]
    public async Task AColumnsIconStandsBeforeItsCaptionInItsOwnColourAndNamesNothing()
    {
        var html = await RenderedView.RenderAsync<ColumnView>();
        var header = RenderedView.From(html, "ui-table__header");
        var icon = header.IndexOf("ui-table__caption-icon", StringComparison.Ordinal);
        var caption = header.IndexOf("class=\"ui-table__caption\"", StringComparison.Ordinal);

        Assert.True(icon >= 0 && icon < caption, "The icon stands before the caption.");

        var tag = header[header.LastIndexOf('<', icon, StringComparison.Ordinal)..(header.IndexOf('>', icon, StringComparison.Ordinal) + 1)];

        Assert.Contains("aria-hidden=\"true\"", tag, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.Color(UIColorStyle.Primary), tag, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(header, "ui-table__caption-icon"));
    }

    [Fact]
    public async Task AColumnThatStartsHiddenIsHiddenOnTheFirstPaintAndSaysSoForTheColumnsEngine()
    {
        var html = await RenderedView.RenderAsync<ColumnView>();
        var root = RenderedView.FirstTag(RenderedView.From(html, "ui-table"));
        var header = RenderedView.From(html, "ui-table__header");

        Assert.Contains($"{WebAttributes.TableHidden}=\"2\"", root, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(header, WebAttributes.TableStartsHidden));
    }

    [Fact]
    public async Task DraggableRowsAreSaidOnTheRootOfATableAndOfAnItemsView()
    {
        var html = await RenderedView.RenderAsync<ColumnView>();

        Assert.Contains(WebAttributes.RowsDraggable, RenderedView.FirstTag(RenderedView.From(html, "ui-table")), StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowsDraggable, RenderedView.FirstTag(RenderedView.From(html, "ui-items-view")), StringComparison.Ordinal);
    }

    /// <summary>
    /// A caption marked content — by its column, or by the table for all its columns — is written as it stands and carries no words
    /// mark, so a language switch leaves it; an ordinary caption is marked with itself.
    /// </summary>
    [Fact]
    public async Task AContentCaptionIsWrittenAsItStandsAndLeftUnmarked()
    {
        var html = await RenderedView.RenderAsync<ContentCaptionView>();

        Assert.Contains(WebAttributes.Words, CaptionTag(html, "Name"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Words, CaptionTag(html, "AP"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.Words, CaptionTag(html, "SPD"), StringComparison.Ordinal);
    }

    /// <summary>A caption that is a key is looked up and marked with its arguments for a switch, even on a column marked content.</summary>
    [Fact]
    public async Task AKeyedCaptionIsMarkedWithItsArgumentsWhateverTheColumnSays()
    {
        var html = await RenderedView.RenderAsync<ContentCaptionView>();
        var tag = CaptionTag(html, "test.rows");

        Assert.Contains(WebAttributes.Words, tag, StringComparison.Ordinal);
        Assert.Contains("&quot;count&quot;:3", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ColumnTracksRenderExactAuthoredGridUnits()
    {
        var html = await RenderedView.RenderAsync<ColumnView>();
        var root = RenderedView.FirstTag(RenderedView.From(html, "ui-table"));

        Assert.Contains("--ui-table-columns: 34px auto auto 112px minmax(96px, auto) minmax(140px, 2fr)", root, StringComparison.Ordinal);
        Assert.Contains("--ui-table-sized-columns: 34px auto 0px 112px minmax(96px, auto) minmax(140px, 2fr)", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ColumnLimits}=\"5:96: 6:140:\"", root, StringComparison.Ordinal);

        var boundHtml = await RenderedView.RenderAsync<BoundSelectionView, BoundSelectionController>();
        var boundRoot = RenderedView.FirstTag(RenderedView.From(boundHtml, "ui-table"));
        var boundHeader = RenderedView.From(boundHtml, "ui-table__header");

        Assert.Contains("role=\"grid\"", boundRoot, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TableHidden}=\"0\"", boundRoot, StringComparison.Ordinal);
        Assert.Contains("--ui-table-columns: 34px auto", boundRoot, StringComparison.Ordinal);
        Assert.Contains("--ui-table-sized-columns: 0px auto", boundRoot, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.NoRowSelect, boundRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TableSelectAll, boundHeader, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TableStartsHidden, boundHeader, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the header caption holding <paramref name="text"/>.</summary>
    private static string CaptionTag(string html, string text)
    {
        var end = html.IndexOf($">{text}</span>", StringComparison.Ordinal);

        Assert.True(end >= 0, $"No caption '{text}' in the render.");

        var tag = html[html.LastIndexOf('<', end, StringComparison.Ordinal)..(end + 1)];

        Assert.Contains("ui-table__caption", tag, StringComparison.Ordinal);

        return tag;
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;

        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    internal sealed class ColumnView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.table-columns";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TableComponent()
                    .SetDraggable(true)
                    .SetSelectionMode(UISelectionMode.Many)
                    .AddTextColumn("Name", nameof(TextItem.Title), UIGridUnit.Auto(), key: "name", icon: UIGlyphs.Sort)
                    .AddTextColumn("Note", nameof(TextItem.Title), key: "note", hidden: true)
                    .AddTextColumn("Size", nameof(TextItem.Title), UIGridUnit.Absolute(112), key: "size")
                    .AddTextColumn("Region", nameof(TextItem.Title), UIGridUnit.Auto(min: 96), key: "region")
                    .AddTextColumn("Share", nameof(TextItem.Title), UIGridUnit.Star(2, min: 140), key: "share")
                    .SetColumnIcon("name", UIGlyphs.Sort, UIThemeColor.FromStyle(UIColorStyle.Primary))
                    .SetItems([new TextItem { Id = "r", Title = "Row" }])
                )
                .AddChild(new ItemsViewComponent().SetDraggable(true).SetItems([new TextItem { Id = "one", Title = "One" }]));
    }

    internal sealed partial class BoundSelectionController : UIControllerBase
    {
        [RecursiveMember]
        public partial UISelectionMode Mode { get; set; } = UISelectionMode.One;
    }

    internal sealed class BoundSelectionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.table-bound-selection";

        protected override IVisualComponent CreateContent()
            => new TableComponent()
                .BindSelectionMode(nameof(BoundSelectionController.Mode))
                .AddTextColumn("Name", nameof(TextItem.Title), key: "name")
                .SetItems([new TextItem { Id = "r", Title = "Row" }]);
    }

    internal sealed class ContentCaptionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.table-content-captions";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TableComponent()
                    .AddTextColumn("Name", nameof(TextItem.Title), key: "name")
                    .AddTextColumn("AP", nameof(TextItem.Title), key: "ap", content: true)
                    .AddTextColumn(UIPhrase.Of("test.rows", ("count", 3)), nameof(TextItem.Title), key: "rows", content: true)
                    .SetItems([new TextItem { Id = "r", Title = "Row" }])
                )
                .AddChild(new TableComponent()
                    .AddTextColumn("SPD", nameof(TextItem.Title))
                    .AsContent(TableComponent.ColumnsProperty)
                    .SetItems([new TextItem { Id = "s", Title = "Row" }])
                );
    }
}
