using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A side whose root names its width — a length, or a bound one — is marked on its region, so its drawer keeps that width as its
/// column does pinned; a side of no width of its own, or one that fills, is not.
/// </summary>
public sealed class SideDrawerWidthRenderTests
{
    [Fact]
    public async Task ASideOfItsOwnWidthIsMarked()
        => Assert.Contains(WebViewRenderer.SideSizedAttribute, RegionTag(await RenderedView.RenderAsync<SizedSideView>(), "right-side"), StringComparison.Ordinal);

    [Fact]
    public async Task ASideOfABoundWidthIsMarked()
        => Assert.Contains(WebViewRenderer.SideSizedAttribute, RegionTag(await RenderedView.RenderAsync<BoundSideView>(), "right-side"), StringComparison.Ordinal);

    [Fact]
    public async Task ASideOfNoWidthOrOneThatFillsIsNot()
    {
        var html = await RenderedView.RenderAsync<UnsizedSidesView>();

        Assert.DoesNotContain(WebViewRenderer.SideSizedAttribute, RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebViewRenderer.SideSizedAttribute, RegionTag(html, "right-side"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the region named <paramref name="region"/>.</summary>
    private static string RegionTag(string html, string region)
    {
        var at = html.IndexOf($"{WebAttributes.Region}=\"{region}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {region} region in the render.");

        return html[html.LastIndexOf('<', at, StringComparison.Ordinal)..html.IndexOf('>', at, StringComparison.Ordinal)];
    }

    internal sealed class SizedSideView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.side-width-sized";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateRightSide()
            => new ContainerComponent().SetWidth(UILayoutLength.Absolute(380));
    }

    internal sealed class BoundSideView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.side-width-bound";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateRightSide()
            => new ContainerComponent().BindWidth("PanelWidth");
    }

    internal sealed class UnsizedSidesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.side-width-unsized";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent();

        protected override IVisualComponent CreateRightSide()
            => new ContainerComponent().SetWidth(UILayoutLength.Fill());
    }
}
