using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>Regression tests for Phase 3 Web renderers: fixed-width slider readout sizer and eager/lazy image loading.</summary>
public sealed partial class PhaseThreeReviewRegressionTests
{
    [Fact]
    public async Task SliderShowValueRendersWidestSizerFromBoundsAndStepPrecision()
    {
        (var html, _) = await RenderedView.RenderResultAsync<SliderSizerView>();

        var samplerStart = html.IndexOf("data-ui-name=\"sampler\"", StringComparison.Ordinal);
        var signedStart = html.IndexOf("data-ui-name=\"signed\"", StringComparison.Ordinal);
        var hiddenStart = html.IndexOf("data-ui-name=\"rangeBand\"", StringComparison.Ordinal);

        var sampler = html[samplerStart..signedStart];
        var signed = html[signedStart..hiddenStart];
        var rangeBand = html[hiddenStart..];

        Assert.Contains($"{WebAttributes.SliderValueSizer}=\"0.00\"", sampler, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SliderValueSizer}=\"-00.0\"", signed, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SliderValueSizer}=\"0000\"", rangeBand, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImageComponentRendersLazyLoadingByDefaultAndOmitsItWhenSetLazyFalse()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<ImageLazyView>();

        var lazyPic = RenderedView.TagWith(html, "src=\"/avatars/a.webp\"");
        var eagerPic = RenderedView.TagWith(html, "src=\"/avatars/b.webp\"");

        Assert.Contains("loading=\"lazy\"", lazyPic, StringComparison.Ordinal);
        Assert.DoesNotContain("loading=\"lazy\"", eagerPic, StringComparison.Ordinal);
        Assert.Contains(metadata.PropertyDefinitions, static entry => entry.PropertyName == ImageComponent.LazyProperty.Name);
    }

    private sealed class SliderSizerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase3.slider-sizer";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new SliderComponent("sampler").SetMin(0).SetMax(1).SetStep(0.05m).SetValue(0.85m).SetShowValue(true))
                .AddChild(new SliderComponent("signed").SetMin(-100).SetMax(10).SetStep(0.5m).SetValue(0m).SetShowValue(true))
                .AddChild(new SliderComponent("rangeBand").SetIsRange(true).SetRange(0, 1000).SetStep(1m).SetValue(20m).SetEndValue(800m).SetShowValue(true));
    }

    private sealed partial class ImageLazyController : UIControllerBase
    {
        [RecursiveMember]
        public partial bool IsLazy { get; set; }
    }

    private sealed class ImageLazyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase3.image-lazy";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ImageComponent("lazyPic").SetSource("/avatars/a.webp"))
                .AddChild(new ImageComponent("eagerPic").SetSource("/avatars/b.webp").SetLazy(false))
                .AddChild(new ImageComponent("boundPic").SetSource("/avatars/c.webp").BindLazy<ImageLazyController>(static c => c.IsLazy));
    }
}
