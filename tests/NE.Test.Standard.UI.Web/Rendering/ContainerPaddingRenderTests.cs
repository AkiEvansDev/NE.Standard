using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Every container's Padding is written in one form, each side at least the overlay bar's room where its box keeps it: a scroller, a
/// region's root. Elsewhere the room is 0 and the thickness stands as written.
/// </summary>
public sealed class ContainerPaddingRenderTests
{
    private const string Padding = "--ui-padding: 8px max(16px, var(--ui-scroll-room-right), var(--ui-scroll-cap)) max(8px, var(--ui-scroll-room-x)) max(16px, var(--ui-scroll-cap))";

    [Fact]
    public async Task AScrollContainersPaddingAndAPlainContainersAreOneForm()
    {
        var html = await RenderedView.RenderAsync<PaddedView>();
        var scroll = RenderedView.FirstTag(RenderedView.From(html, "ui-scroll"));
        var stack = RenderedView.FirstTag(RenderedView.From(html, "ui-stack-panel"));

        Assert.Contains(Padding, scroll, StringComparison.Ordinal);
        Assert.Contains(Padding, stack, StringComparison.Ordinal);
    }

    internal sealed class PaddedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.scroll-padding";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .SetPadding(UIThickness.All(16, 8, 16, 8))
                .AddChild(new ScrollContainerComponent()
                    .SetPadding(UIThickness.All(16, 8, 16, 8))
                    .AddChild(new TextComponent().SetTitle("Words"))
                );
    }
}
