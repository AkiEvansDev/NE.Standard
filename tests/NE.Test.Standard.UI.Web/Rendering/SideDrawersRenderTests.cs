using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A side folds into a drawer below the medium breakpoint unless the view says another width, or none.</summary>
public sealed class SideDrawersRenderTests
{
    private const string DrawerToggles = "data-ui-drawer-toggles";

    [Fact]
    public void SidesAreDrawersByDefault()
        => Assert.Equal(UISideDrawers.BelowMd, UIViewOptions.Default.SideDrawers);

    [Fact]
    public async Task AViewWithASideCarriesItsDrawerButtonByDefault()
        => Assert.Contains($"{WebAttributes.DrawerToggle}=\"left-side\"", await RenderedView.RenderAsync<SidedView>().ConfigureAwait(true), StringComparison.Ordinal);

    [Fact]
    public async Task AViewThatTurnsDrawersOffCarriesNoButton()
        => Assert.DoesNotContain(WebAttributes.DrawerToggle, await RenderedView.RenderAsync<FixedSidesView>().ConfigureAwait(true), StringComparison.Ordinal);

    [Fact]
    public async Task TheBandCarryingTheButtonsNamesTheirSides()
    {
        // With no header the buttons stand in the content's band.
        Assert.Contains($"{DrawerToggles}=\"left-side\"", ContentTag(await RenderedView.RenderAsync<SidedView>().ConfigureAwait(true)), StringComparison.Ordinal);
        Assert.Contains($"{DrawerToggles}=\"left-side right-side\"", ContentTag(await RenderedView.RenderAsync<TwoSidesView>().ConfigureAwait(true)), StringComparison.Ordinal);
        Assert.DoesNotContain(DrawerToggles, await RenderedView.RenderAsync<FixedSidesView>().ConfigureAwait(true), StringComparison.Ordinal);
    }

    private static string ContentTag(string html)
    {
        var at = html.IndexOf($"{WebAttributes.Region}=\"content\"", StringComparison.Ordinal);

        Assert.True(at >= 0, "No content region.");

        return html[html.LastIndexOf("<section", at, StringComparison.Ordinal)..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class SidedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.side-drawers";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Side");
    }

    internal sealed class TwoSidesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.two-side-drawers";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Left");

        protected override IVisualComponent CreateRightSide()
            => new TextComponent().SetTitle("Right");
    }

    internal sealed class FixedSidesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fixed-sides";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Never };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Side");
    }
}
