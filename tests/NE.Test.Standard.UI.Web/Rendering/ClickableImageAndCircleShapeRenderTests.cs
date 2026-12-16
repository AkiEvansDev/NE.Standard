using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies clickable and linkable <see cref="ImageComponent"/> rendering alongside <see cref="UIShape.Circle"/> on
/// <see cref="ButtonComponent"/> and <see cref="SurfaceComponent"/>, <see cref="UICornerRadius.Pill"/>, and stacked panes markers.
/// </summary>
public sealed class ClickableImageAndCircleShapeRenderTests
{
    [Fact]
    public async Task ClickableAndLinkedImagesAndCircleShapesRenderExpectedMarkup()
    {
        var html = await RenderedView.RenderAsync<ShapesAndClickableImageView>().ConfigureAwait(true);

        var plainImage = RenderedView.NamedTag(html, "plain-image");
        Assert.StartsWith("<span ", plainImage, StringComparison.Ordinal);
        Assert.DoesNotContain(WebClassNames.SurfaceClickable, plainImage, StringComparison.Ordinal);
        Assert.Contains("data-ui-no-click", plainImage, StringComparison.Ordinal);

        var clickableImage = RenderedView.NamedTag(html, "clickable-image");
        Assert.StartsWith("<span ", clickableImage, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.SurfaceClickable, clickableImage, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.ImageShape(UIShape.Circle), clickableImage, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", clickableImage, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Open Robin\"", clickableImage, StringComparison.Ordinal);

        var linkedImage = RenderedView.NamedTag(html, "linked-image");
        Assert.StartsWith("<a ", linkedImage, StringComparison.Ordinal);
        Assert.Contains("href=\"/characters/robin\"", linkedImage, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.SurfaceClickable, linkedImage, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=\"0\"", linkedImage, StringComparison.Ordinal);

        var circleButton = RenderedView.NamedTag(html, "circle-button");
        Assert.Contains(WebClassNames.ButtonShape(UIShape.Circle), circleButton, StringComparison.Ordinal);

        var circleSurface = RenderedView.NamedTag(html, "circle-surface");
        Assert.Contains(WebClassNames.SurfaceShape(UIShape.Circle), circleSurface, StringComparison.Ordinal);

        var pillButton = RenderedView.NamedTag(html, "pill-button");
        Assert.Contains("--ui-border-radius: 999px", pillButton, StringComparison.Ordinal);

        var stackedPanes = RenderedView.NamedTag(html, "stacked-panes");
        Assert.Contains(ContainerComponentRenderer.PanesStackedAttribute, stackedPanes, StringComparison.Ordinal);
    }

    internal sealed class ShapesAndClickableImageView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.shapes-and-clickable-image";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ImageComponent("plain-image").SetSource("/img/a.png"))
                .AddChild(new ImageComponent("clickable-image")
                    .SetSource("/img/robin.png")
                    .SetShape(UIShape.Circle)
                    .SetAccessibleName("Open Robin")
                    .OnClick(nameof(RenderedViewController.Act))
                )
                .AddChild(new ImageComponent("linked-image")
                    .SetSource("/img/robin.png")
                    .SetShape(UIShape.Circle)
                    .SetUrl("/characters/robin")
                )
                .AddChild(new ButtonComponent("circle-button")
                    .SetIcon("ne-send")
                    .SetTooltip("Send")
                    .SetShape(UIShape.Circle)
                )
                .AddChild(new SurfaceComponent("circle-surface")
                    .SetShape(UIShape.Circle)
                )
                .AddChild(new ButtonComponent("pill-button")
                    .SetTitle("New chat")
                    .SetBorderRadius(UICornerRadius.Pill)
                )
                .AddChild(new ContainerComponent("stacked-panes")
                    .SetStackedPanes(true)
                );
    }
}
