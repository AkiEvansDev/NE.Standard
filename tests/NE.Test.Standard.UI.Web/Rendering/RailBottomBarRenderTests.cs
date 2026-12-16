using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A left side that holds a rail and nothing else — the rail, or plain boxes each holding only the next down to it — is marked a bar
/// along the page's bottom and gets no drawer button; a side holding anything more, a list menu, a right side, and a view without
/// drawers stay as they were. A view that turns the bar off keeps that side a drawer with its button, marked so its rail is drawn
/// as a list there. A menu whose display differs by breakpoint is judged by its base tier alone.
/// </summary>
public sealed class RailBottomBarRenderTests
{
    private const string LeftToggle = $"{WebAttributes.DrawerToggle}=\"left-side\"";
    private const string RightToggle = $"{WebAttributes.DrawerToggle}=\"right-side\"";

    [Fact]
    public async Task ARailAloneIsABottomBarWithNoDrawerButton()
    {
        var html = await RenderedView.RenderAsync<BareRailView>();

        Assert.Contains(WebAttributes.BottomBar, RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.DoesNotContain(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailInPaddedBoxesIsABottomBar()
    {
        var html = await RenderedView.RenderAsync<WrappedRailView>();

        Assert.Contains(WebAttributes.BottomBar, RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.DoesNotContain(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailBesideSomethingElseStaysADrawer()
    {
        var html = await RenderedView.RenderAsync<RailAndMoreView>();

        Assert.DoesNotContain(WebAttributes.BottomBar, html, StringComparison.Ordinal);
        Assert.Contains(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListMenuStaysADrawer()
    {
        var html = await RenderedView.RenderAsync<ListSideView>();

        Assert.DoesNotContain(WebAttributes.BottomBar, html, StringComparison.Ordinal);
        Assert.Contains(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARightRailStaysADrawerBesideALeftBar()
    {
        var html = await RenderedView.RenderAsync<TwoRailsView>();

        Assert.Contains(WebAttributes.BottomBar, RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.BottomBar, RegionTag(html, "right-side"), StringComparison.Ordinal);
        Assert.DoesNotContain(LeftToggle, html, StringComparison.Ordinal);
        Assert.Contains(RightToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AViewWithoutDrawersKeepsItsRailInItsColumn()
        => Assert.DoesNotContain(WebAttributes.BottomBar, await RenderedView.RenderAsync<FixedRailView>(), StringComparison.Ordinal);

    [Fact]
    public void TheBarIsOnByDefault()
        => Assert.True(UIViewOptions.Default.RailBottomBar);

    [Fact]
    public async Task ARailAloneKeptADrawerHasItsButtonAndIsMarked()
    {
        var html = await RenderedView.RenderAsync<DrawerRailView>();

        Assert.DoesNotContain(WebAttributes.BottomBar, html, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RailDrawer, RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.Contains(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailBesideSomethingElseIsNotMarkedWhereTheBarIsOff()
    {
        var html = await RenderedView.RenderAsync<DrawerRailAndMoreView>();

        Assert.DoesNotContain(WebAttributes.RailDrawer, html, StringComparison.Ordinal);
        Assert.Contains(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AViewWithoutDrawersMarksNothingWhereTheBarIsOff()
    {
        var html = await RenderedView.RenderAsync<FixedDrawerRailView>();

        Assert.DoesNotContain(WebAttributes.RailDrawer, html, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.BottomBar, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailOnTheBaseTierIsABottomBarWhateverAWiderTierSays()
        => Assert.Contains(WebAttributes.BottomBar, RegionTag(await RenderedView.RenderAsync<TieredRailView>(), "left-side"), StringComparison.Ordinal);

    [Fact]
    public async Task AListOnTheBaseTierIsNoBottomBarWhereAWiderTierIsARail()
    {
        var html = await RenderedView.RenderAsync<TieredListView>();

        Assert.DoesNotContain(WebAttributes.BottomBar, html, StringComparison.Ordinal);
        Assert.Contains(LeftToggle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARailOnTheBaseTierKeptADrawerIsMarkedWhateverAWiderTierSays()
        => Assert.Contains(WebAttributes.RailDrawer, RegionTag(await RenderedView.RenderAsync<TieredDrawerRailView>(), "left-side"), StringComparison.Ordinal);

    /// <summary>The page's root is told where the left side is the bar, so a page's own button for that side goes (side-drawers.less).</summary>
    [Fact]
    public async Task TheShellIsToldWhereTheLeftSideIsTheBar()
    {
        Assert.True(WebViewRenderer.HasBottomBar(await RenderedView.CompileAsync<BareRailView>()));
        Assert.True(WebViewRenderer.HasBottomBar(await RenderedView.CompileAsync<WrappedRailView>()));
        Assert.False(WebViewRenderer.HasBottomBar(await RenderedView.CompileAsync<RailAndMoreView>()));
        Assert.False(WebViewRenderer.HasBottomBar(await RenderedView.CompileAsync<DrawerRailView>()));
        Assert.False(WebViewRenderer.HasBottomBar(await RenderedView.CompileAsync<FixedRailView>()));
    }

    /// <summary>The opening tag of the region named <paramref name="key"/>.</summary>
    private static string RegionTag(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Region}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No region {key}.");

        var start = html.LastIndexOf("<section", at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    private static MenuComponent Rail()
        => new MenuComponent()
            .SetDisplay(UIMenuDisplay.Rail)
            .AddItems(
            [
                new MenuItem { Id = "chats", Title = "Chats", Selected = true },
                new MenuItem { Id = "calls", Title = "Calls" }
            ]);

    internal sealed class BareRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-bare";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail();
    }

    internal sealed class WrappedRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-wrapped";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent()
                .SetPadding(UIThickness.All(8, 0, 4, 16))
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Tinted)
                    .SetContent(Rail())
                );
    }

    internal sealed class RailAndMoreView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-and-more";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new StackPanelComponent()
                .AddChild(Rail())
                .AddChild(new TextComponent().SetTitle("Signed in as Robin"));
    }

    internal sealed class ListSideView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-list";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new MenuComponent().AddItems([new MenuItem { Id = "chats", Title = "Chats" }]);
    }

    internal sealed class TwoRailsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-two";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail();

        protected override IVisualComponent CreateRightSide()
            => Rail().SetSide(UISide.Right);
    }

    internal sealed class FixedRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-fixed";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Never };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail();
    }

    internal sealed class DrawerRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-drawer";

        public override UIViewOptions Options { get; } = new() { RailBottomBar = false };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new SurfaceComponent().SetContent(Rail());
    }

    internal sealed class DrawerRailAndMoreView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-drawer-and-more";

        public override UIViewOptions Options { get; } = new() { RailBottomBar = false };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new StackPanelComponent()
                .AddChild(Rail())
                .AddChild(new TextComponent().SetTitle("Signed in as Robin"));
    }

    internal sealed class TieredRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-tiered";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail().SetDisplay(UIMenuDisplay.Rail, sm: UIMenuDisplay.List, md: UIMenuDisplay.Rail, xl: UIMenuDisplay.List);
    }

    internal sealed class TieredListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-bar-tiered-list";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail().SetDisplay(UIMenuDisplay.List, md: UIMenuDisplay.Rail);
    }

    internal sealed class TieredDrawerRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-drawer-tiered";

        public override UIViewOptions Options { get; } = new() { RailBottomBar = false };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent().SetPadding(UIThickness.Uniform(8)).AddChild(Rail().SetDisplay(UIMenuDisplay.Rail, xl: UIMenuDisplay.List));
    }

    internal sealed class FixedDrawerRailView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.rail-drawer-fixed";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Never, RailBottomBar = false };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => Rail();
    }
}
