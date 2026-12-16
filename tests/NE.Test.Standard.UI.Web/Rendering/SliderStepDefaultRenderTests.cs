using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A slider with no step set moves by 1, the step its page is drawn with and its value is checked against.</summary>
public sealed class SliderStepDefaultRenderTests
{
    [Fact]
    public async Task AnUnsetStepIsDrawnAsOne()
    {
        var handle = RenderedView.FirstTag(RenderedView.From(await RenderedView.RenderAsync<StepView>(), "ui-slider__input"));

        Assert.Contains("step=\"1\"", handle, StringComparison.Ordinal);
    }

    internal sealed class StepView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-step-default";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new SliderComponent("unset").SetTitle("Level").SetValue(40));
    }
}
