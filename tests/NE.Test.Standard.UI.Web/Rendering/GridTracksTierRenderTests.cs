using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A grid's tracks per breakpoint render as the base tier's template and each wider tier's that differs from the one below, read
/// through the stylesheet's chain; the room its fixed columns take is written per tier the same way.
/// </summary>
public sealed class GridTracksTierRenderTests
{
    [Fact]
    public async Task EachTierWhoseTracksDifferWritesItsTemplate()
    {
        var tag = await TagAsync("tracks").ConfigureAwait(true);

        Assert.Contains("--ui-columns: repeat(24, minmax(0, 1fr))", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-columns-md: 240px minmax(0, 1fr) minmax(0, 1fr)", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-columns-sm", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-columns-xl", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-rows-xl: auto", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheFixedColumnsRoomIsWrittenPerTier()
    {
        var tag = await TagAsync("tracks").ConfigureAwait(true);

        Assert.DoesNotContain("--ui-container-fixed-columns:", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-container-fixed-columns-md: 240px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CrossAxisSplitterRendersTierOrientationAndTieredTrackLimits()
    {
        var html = await RenderedView.RenderAsync<CrossAxisSplitterRenderView>().ConfigureAwait(true);
        var hostTag = RenderedView.NamedTag(html, "split-host");
        var barTag = RenderedView.NamedTag(html, "split-bar");

        Assert.Contains("data-ui-row-limits=\"3:80:280|xl=\"", hostTag, StringComparison.Ordinal);
        Assert.Contains("data-ui-column-limits=\"|xl=1:160:420\"", hostTag, StringComparison.Ordinal);
        Assert.Contains("aria-orientation=\"horizontal\"", barTag, StringComparison.Ordinal);
        Assert.Contains("data-ui-tier-orientation=\"ui-orientation--horizontal ui-orientation--horizontal ui-orientation--horizontal ui-orientation--vertical ui-orientation--vertical\"", barTag, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<TracksView>().ConfigureAwait(true), name);

    internal sealed class TracksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid-tracks-tiers";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent("tracks")
                .SetSpacing(8)
                .SetColumn(1, UIGridUnit.Star(), md: UIGridUnit.Absolute(240))
                .SetRow(1, UIGridUnit.Star(), xl: UIGridUnit.Auto());
    }

    internal sealed class CrossAxisSplitterRenderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid-splitter-cross-axis-render";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent("split-host")
                .SetColumn(1, UIGridUnit.Star(), xl: UIGridUnit.Absolute(240, min: 160, max: 420))
                .SetColumn(2, UIGridUnit.Star(), xl: UIGridUnit.Auto())
                .SetRow(1, UIGridUnit.Star())
                .AddRow(UIGridUnit.Auto())
                .AddRow(UIGridUnit.Absolute(140, min: 80, max: 280), xl: UIGridUnit.Auto())
                .AddChild(new ContainerComponent().SetPlacement(new UIGridPlacement(1, 1, 24, 1), xl: new UIGridPlacement(1, 1, 1, 1)))
                .AddChild(new GridSplitterComponent("split-bar")
                    .SetOrientation(UIOrientation.Horizontal, xl: UIOrientation.Vertical)
                    .SetPlacement(new UIGridPlacement(1, 2, 24, 1), xl: new UIGridPlacement(2, 1, 1, 1))
                )
                .AddChild(new ContainerComponent().SetPlacement(new UIGridPlacement(1, 3, 24, 1), xl: new UIGridPlacement(3, 1, 22, 1)));
    }
}
