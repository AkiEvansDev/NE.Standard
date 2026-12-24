using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An items view's Padding: written on its host, the scroll box, each side at least the overlay bar's room — never as the root's own
/// padding, whose room would be read on the root — and its column's cap on the root.
/// </summary>
public sealed class ItemsPaddingRenderTests
{
    [Fact]
    public async Task AnItemsViewWritesItsPaddingOnItsHostAndNoneWithoutOne()
    {
        var html = await RenderedView.RenderAsync<PaddedView>();
        var root = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view"));
        var host = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view__host"));

        Assert.Contains("--ui-items-view-padding: 0px max(0px, var(--ui-scroll-room-right), var(--ui-scroll-cap)) max(48px, var(--ui-scroll-room-x)) max(0px, var(--ui-scroll-cap))", host, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-items-view-padding", root, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-padding:", root, StringComparison.Ordinal);
        Assert.Contains("--ui-items-view-content-max-width: 760px", root, StringComparison.Ordinal);

        var rest = html[(html.IndexOf(host, StringComparison.Ordinal) + host.Length)..];
        var plain = RenderedView.FirstTag(RenderedView.From(rest, "ui-items-view__host"));

        Assert.DoesNotContain("--ui-items-view-padding", plain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEndAnchoredItemsViewWritesSmoothAnchorAndEndReserveOnItsHost()
    {
        var html = await RenderedView.RenderAsync<StreamAnchoredView>();
        var root = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view"));
        var host = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view__host"));

        Assert.Contains("data-ui-scroll-anchor=\"End\"", host, StringComparison.Ordinal);
        Assert.Contains("data-ui-scroll-anchor-smooth", host, StringComparison.Ordinal);
        Assert.Contains("--ui-items-view-end-reserve: 200px", host, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-items-view-end-reserve", root, StringComparison.Ordinal);

        var rest = html[(html.IndexOf(host, StringComparison.Ordinal) + host.Length)..];
        var plain = RenderedView.FirstTag(RenderedView.From(rest, "ui-items-view__host"));

        Assert.DoesNotContain("data-ui-scroll-anchor-smooth", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-items-view-end-reserve", plain, StringComparison.Ordinal);
    }

    internal sealed class PaddedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.items-padding";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .SetPadding(UIThickness.All(0, 0, 0, 48))
                    .SetContentMaxWidth(760)
                    .SetItems([new TextItem { Id = "one", Title = "One" }])
                )
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "two", Title = "Two" }]));
    }

    internal sealed class StreamAnchoredView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.items-stream-anchored";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .AnchorToEnd(smooth: true)
                    .SetEndReserve(200)
                    .SetItems([new TextItem { Id = "one", Title = "One" }])
                )
                .AddChild(new ItemsViewComponent().AnchorToEnd().SetItems([new TextItem { Id = "two", Title = "Two" }]));
    }
}
