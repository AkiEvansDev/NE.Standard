using System;
using System.IO;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A filled box with a margin fits its parent rather than overflowing it by the margin: its size reads the room the stylesheet leaves
/// once its own margins on that axis are out, and its margin writes its sides summed for it.
/// </summary>
public sealed class FillSizeRenderTests
{
    [Fact]
    public async Task AFilledBoxWithAMarginWritesItsSizeAgainstTheRoomLeft()
    {
        var tag = await TagAsync("feed");

        Assert.Contains("--ui-height: var(--ui-fill-height, 100%)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-width: var(--ui-fill-width, 100%)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-margin: 8px 8px 8px 8px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-y: 16px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-x: 16px", tag, StringComparison.Ordinal);
    }

    /// <summary>
    /// The issue's own shape: a list that scrolls by itself, filling a surface that clips, its margin out of its height, so its last
    /// row scrolls to stand whole above the surface's edge rather than a margin below it.
    /// </summary>
    [Fact]
    public async Task AScrollingListFillingAClippedSurfaceTakesItsMarginOutOfItsHeight()
    {
        var tag = await TagAsync("clipped-list");

        Assert.Contains("--ui-height: var(--ui-fill-height, 100%)", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-y: 16px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMarginPerTierCarriesItsSumsPerTier()
    {
        var tag = await TagAsync("tiered");

        Assert.Contains("--ui-margin-y: 0px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-y-md: 24px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInFlowChildsWidthIsCappedAtTheRoomItsMarginsLeave()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-container.less"));

        Assert.Contains(".ui-responsive-property(max-width, --ui-max-width, ~\"var(--ui-fill-width, 100%)\");", stylesheet, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStylesheetTakesTheMarginsOutOfTheRoom()
    {
        var styles = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles");
        var stylesheet = File.ReadAllText(Path.Combine(styles, "core", "runtime.less"));

        Assert.Contains("--ui-fill-width: calc(100% - var(--ui-fill-margin-x));", stylesheet, StringComparison.Ordinal);
        Assert.Contains("--ui-fill-height: calc(100% - var(--ui-fill-margin-y));", stylesheet, StringComparison.Ordinal);
        Assert.Contains(".ui-responsive-layout-initial();", stylesheet, StringComparison.Ordinal);
        Assert.Contains(".ui-responsive-root-tier-initial();", stylesheet, StringComparison.Ordinal);
        Assert.Contains(".ui-responsive-root-fences();", stylesheet, StringComparison.Ordinal);
        Assert.Contains("--ui-margin-y@{suffix}: initial;", File.ReadAllText(Path.Combine(styles, "mixins", "responsive.less")), StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<FillView>().ConfigureAwait(true), name);

    internal sealed class FillView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.fill-size";

        protected override IVisualComponent CreateContent()
            => new SurfaceComponent()
                .SetOverflow(UIOverflow.Hidden)
                .SetHeight(UILayoutLength.Fill())
                .SetContent(new StackPanelComponent()
                    .AddChild(new ContainerComponent("feed")
                        .SetMargin(UIThickness.Uniform(8))
                        .SetWidth(UILayoutLength.Fill())
                        .SetHeight(UILayoutLength.Fill())
                    )
                    .AddChild(new ContainerComponent("tiered").SetMargin(UIThickness.Uniform(0), md: new UIThickness(0, 12, 0, 12)))
                    .AddChild(new SurfaceComponent()
                        .SetOverflow(UIOverflow.Hidden)
                        .SetHeight(UILayoutLength.Absolute(240))
                        .SetContent(new ItemsViewComponent("clipped-list")
                            .SetMargin(UIThickness.Uniform(8))
                            .SetHeight(UILayoutLength.Fill())
                            .VerticalScrollOnly()
                            .SetItems([new TextItem { Id = "first", Title = "First" }, new TextItem { Id = "last", Title = "Last" }])
                        )
                    )
                );
    }
}
