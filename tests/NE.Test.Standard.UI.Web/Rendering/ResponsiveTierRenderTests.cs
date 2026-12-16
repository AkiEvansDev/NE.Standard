using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>Every responsive value is written under one naming: the name itself for the base tier, a suffix for the others.</summary>
public sealed class ResponsiveTierRenderTests
{
    [Fact]
    public void ATiersNameIsTheNameAndItsSuffix()
    {
        Assert.Equal("--ui-placement-column-span", WebResponsiveCss.TierName(WebResponsiveCss.PlacementColumnSpanVariable, UIResponsiveTier.Base));
        Assert.Equal("--ui-placement-column-span-md", WebResponsiveCss.TierName(WebResponsiveCss.PlacementColumnSpanVariable, UIResponsiveTier.Md));
        Assert.Equal("data-ui-visibility-xxl", WebResponsiveCss.TierName("data-ui-visibility", UIResponsiveTier.Xxl));
    }

    [Fact]
    public async Task APlacementWritesEachPartsTiers()
    {
        var tag = await TagAsync("placed");

        Assert.Contains("--ui-placement-column: 1", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-placement-column-span: 24", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-placement-column-md: 13", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-placement-column-span-md: 12", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-placement-sm", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-placement-column-sm", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AVisibilityWritesTheValueInForceAtEveryTier()
    {
        var tag = await TagAsync("wide-only");

        Assert.Contains("data-ui-visibility=\"collapsed\"", tag, StringComparison.Ordinal);
        Assert.Contains("data-ui-visibility-sm=\"collapsed\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-visibility-md", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-visibility-xxl", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APicturesCornersAreTheBordersRadiusTiers()
    {
        var tag = await TagAsync("picture");

        Assert.Contains("--ui-border-radius: 4px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-border-radius-md: 8px", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("border-radius:", tag.Replace("--ui-border-radius", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AspectRatioWritesTiersAndAutoReset()
    {
        var imageTag = await TagAsync("ratio-image");
        var surfaceTag = await TagAsync("ratio-surface");

        Assert.Contains("--ui-aspect-ratio: 16 / 9", imageTag, StringComparison.Ordinal);
        Assert.Contains("--ui-aspect-ratio-md: auto", imageTag, StringComparison.Ordinal);
        Assert.Contains("--ui-aspect-ratio-xl: 1 / 1", imageTag, StringComparison.Ordinal);
        Assert.Contains("--ui-aspect-ratio: 1 / 1", surfaceTag, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<TierView>().ConfigureAwait(true), name);

    internal sealed class TierView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.responsive-tiers";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent("placed").SetTitle("Placed").SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(13, 1, 12, 1)))
                .AddChild(new TextComponent("wide-only").SetTitle("Wide").SetVisibility(UIVisibility.Collapsed, md: UIVisibility.Visible))
                .AddChild(new ImageComponent("picture").SetSource("/picture.png").SetBorderRadius(UICornerRadius.Uniform(4), md: UICornerRadius.Uniform(8)))
                .AddChild(new ImageComponent("ratio-image").SetSource("/picture.png").SetAspectRatio(UIAspectRatio.Of(16, 9), md: UIAspectRatio.Auto(), xl: UIAspectRatio.Square))
                .AddChild(new SurfaceComponent("ratio-surface").SetAspectRatio(UIAspectRatio.Square));
    }
}
