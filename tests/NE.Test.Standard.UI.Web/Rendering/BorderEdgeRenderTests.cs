using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A border is written as its breakpoint tiers, which the stylesheet's chains read; a component with no edge of its own, or a stroke
/// on one side alone, at every one of them says so in a class, which the stylesheet reads where it cannot read the tiers.
/// </summary>
public sealed class BorderEdgeRenderTests
{
    private const string BorderNone = "ui-border--none";

    [Fact]
    public void OnlyNothingOnEverySideIsNoEdge()
    {
        Assert.Equal(BorderNone, WebClassNames.BorderEdge(UIThickness.Uniform(0)));
        Assert.Empty(WebClassNames.BorderEdge(UIThickness.Uniform(1)));
    }

    [Fact]
    public void AStrokeOnOneSideAloneNamesThatSide()
    {
        Assert.Equal("ui-border--left", WebClassNames.BorderEdge(UIThickness.All(3, 0, 0, 0)));
        Assert.Equal("ui-border--top", WebClassNames.BorderEdge(UIThickness.All(0, 1, 0, 0)));
        Assert.Equal("ui-border--right", WebClassNames.BorderEdge(UIThickness.All(0, 0, 2, 0)));
        Assert.Equal("ui-border--bottom", WebClassNames.BorderEdge(UIThickness.All(0, 0, 0, 1)));
        Assert.Empty(WebClassNames.BorderEdge(UIThickness.All(3, 0, 3, 0)));
    }

    [Fact]
    public void OnlyTheSameEdgeAtEveryBreakpointIsNamed()
    {
        Assert.Equal(BorderNone, WebClassNames.BorderEdge(UIResponsive<UIThickness>.Create(UIThickness.Uniform(0), md: UIThickness.Uniform(0))));
        Assert.Empty(WebClassNames.BorderEdge(UIResponsive<UIThickness>.Create(UIThickness.Uniform(0), md: UIThickness.Uniform(1))));
        Assert.Equal("ui-border--left", WebClassNames.BorderEdge(UIResponsive<UIThickness>.Create(UIThickness.All(3, 0, 0, 0), md: UIThickness.All(4, 0, 0, 0))));
        Assert.Empty(WebClassNames.BorderEdge(UIResponsive<UIThickness>.Create(UIThickness.All(3, 0, 0, 0), md: UIThickness.Uniform(0))));
    }

    [Fact]
    public async Task ABorderIsWrittenAsItsTiers()
    {
        var tag = await TagAsync("tiered");

        Assert.Contains("--ui-border-thickness: 0px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-border-thickness-md: 1px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-border-radius: 0px", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-border-radius-md: 12px", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("border-width", tag, StringComparison.Ordinal);
        Assert.DoesNotContain(BorderNone, tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABorderLeftUnsetWritesNothingForTheStylesheetsOwn()
        => Assert.DoesNotContain("--ui-border-", await TagAsync("plain"), StringComparison.Ordinal);

    [Fact]
    public async Task AListWithNoEdgeWearsTheMark()
        => Assert.Contains(BorderNone, await TagAsync("edgeless"), StringComparison.Ordinal);

    [Fact]
    public async Task AListWithItsOwnEdgeDoesNot()
        => Assert.DoesNotContain(BorderNone, await TagAsync("edged"), StringComparison.Ordinal);

    [Fact]
    public async Task ASurfaceStrokedOnOneSideWearsThatSide()
        => Assert.Contains("ui-border--left", await TagAsync("stroked"), StringComparison.Ordinal);

    private static async Task<string> TagAsync(string name)
        => RenderedView.NamedTag(await RenderedView.RenderAsync<EdgeView>().ConfigureAwait(true), name);

    internal sealed class EdgeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.border-edge";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new KeyValueActionComponent("edgeless").SetBorderThickness(UIThickness.Uniform(0)))
                .AddChild(new KeyValueActionComponent("edged").SetBorderThickness(UIThickness.Uniform(1)))
                .AddChild(new SurfaceComponent("tiered")
                    .SetBorderThickness(UIThickness.Uniform(0), md: UIThickness.Uniform(1))
                    .SetBorderRadius(UICornerRadius.Uniform(0), md: UICornerRadius.Uniform(12))
                )
                .AddChild(new SurfaceComponent("plain"))
                .AddChild(new SurfaceComponent("stroked").SetBorderThickness(UIThickness.All(3, 0, 0, 0)));
    }
}
