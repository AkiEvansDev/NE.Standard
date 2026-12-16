using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A container's ScrollbarAir: its tiers written as the custom properties the stylesheet lends to the scroller along its end, and
/// nothing on a container given none.
/// </summary>
public sealed class ContainerScrollbarAirRenderTests
{
    [Fact]
    public async Task AContainerWritesItsScrollbarAirPerTierAndNoneWithoutIt()
    {
        var html = await RenderedView.RenderAsync<AiredView>();
        var aired = RenderedView.FirstTag(RenderedView.From(html, "ui-container"));

        Assert.Contains("--ui-scrollbar-air: 0px", aired, StringComparison.Ordinal);
        Assert.Contains("--ui-scrollbar-air-md: 16px", aired, StringComparison.Ordinal);

        var rest = html[(html.IndexOf(aired, StringComparison.Ordinal) + aired.Length)..];

        Assert.DoesNotContain("--ui-scrollbar-air", RenderedView.FirstTag(RenderedView.From(rest, "ui-container")), StringComparison.Ordinal);
    }

    internal sealed class AiredView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.container-scrollbar-air";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ContainerComponent().SetScrollbarAir(UIResponsive<double>.Create(0, md: 16)))
                .AddChild(new ContainerComponent());
    }
}
