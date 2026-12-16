using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A virtualized list draws only its first rows, and says where each stands among them all (<c>aria-posinset</c>, <c>aria-setsize</c>),
/// as a table counts its rows; a plain list, which draws every row, says nothing.
/// </summary>
public sealed partial class ItemsRowCountRenderTests
{
    [Fact]
    public async Task AVirtualizedListsRowsSayTheirPlaceAmongAllItsItems()
    {
        var html = await RenderedView.RenderAsync<VirtualizedView>();
        var list = RenderedView.From(html, "ui-items-view");

        var places = Places(list);

        // The first paint's rows alone, each counted among all 45.
        Assert.Equal(40, places.Length);
        Assert.Equal("1/45", places[0]);
        Assert.Equal("40/45", places[^1]);
    }

    [Fact]
    public async Task APlainListsRowsSayNothing()
    {
        var html = await RenderedView.RenderAsync<PlainView>();

        Assert.DoesNotContain("aria-setsize", html, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-posinset", html, StringComparison.Ordinal);
    }

    private static string[] Places(string html)
    {
        MatchCollection matches = PlaceRegex().Matches(html);
        var places = new string[matches.Count];

        for (var i = 0; i < matches.Count; i++)
            places[i] = $"{matches[i].Groups["at"].Value}/{matches[i].Groups["of"].Value}";

        return places;
    }

    [GeneratedRegex("aria-setsize=\"(?<of>-?[0-9]+)\" aria-posinset=\"(?<at>[0-9]+)\"")]
    private static partial Regex PlaceRegex();

    internal sealed class VirtualizedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-count-virtualized";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent().Virtualized().SetItems([.. Enumerable.Range(1, 45).Select(static i => new TextItem { Id = $"row{i}", Title = $"Row {i}" })]);
    }

    internal sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.row-count-plain";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent().SetItems([new TextItem { Id = "a", Title = "A" }]);
    }
}
