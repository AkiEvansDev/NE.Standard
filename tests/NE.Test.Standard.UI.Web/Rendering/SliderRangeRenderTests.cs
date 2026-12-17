using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A range slider draws two native ranges on one track — the start's and the end's, each named by its end under a group the caption
/// names — the band's two fractions on the track, both readings beside it, and the least distance the client holds the handles to.
/// </summary>
public sealed partial class SliderRangeRenderTests
{
    [Fact]
    public async Task ABandDrawsTwoHandlesUnderOneGroup()
    {
        var html = RenderedView.From(await RenderedView.RenderAsync<BandView>(), "ui-slider");
        var root = RenderedView.FirstTag(html);

        Assert.Contains("ui-slider--range", root, StringComparison.Ordinal);
        Assert.Contains("role=\"group\"", root, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Price\"", root, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-min-distance=\"10\"", root, StringComparison.Ordinal);

        var track = RenderedView.FirstTag(RenderedView.From(html, "ui-slider__track"));

        Assert.Contains("--ui-slider-fraction: 0.2", track, StringComparison.Ordinal);
        Assert.Contains("--ui-slider-end-fraction: 0.8", track, StringComparison.Ordinal);

        var start = StartHandle(html);
        var end = RenderedView.FirstTag(RenderedView.From(html, "ui-slider__input ui-slider__input--end"));

        Assert.Contains("value=\"20\"", start, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"From\"", start, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-value-end", start, StringComparison.Ordinal);
        Assert.Contains("value=\"80\"", end, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"To\"", end, StringComparison.Ordinal);
        Assert.Contains("data-ui-value-end", end, StringComparison.Ordinal);
        Assert.Matches(@"name=""ui-\d+-end""", end);

        // Each handle carries the step itself: a native range lands on its own.
        foreach (var handle in new[] { start, end })
            Assert.Contains("step=\"5\"", handle, StringComparison.Ordinal);

        Assert.DoesNotContain("ui-slider__values", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-slider__dash", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("class=\"ui-slider__value\" data-ui-slider-value-sizer=\"000\">20</output>", StringComparison.Ordinal) < html.IndexOf("class=\"ui-slider__track\"", StringComparison.Ordinal));
        Assert.True(html.IndexOf("class=\"ui-slider__max\"", StringComparison.Ordinal) < html.IndexOf("class=\"ui-slider__value ui-slider__value--end\" data-ui-slider-value-sizer=\"000\">80</output>", StringComparison.Ordinal));
        Assert.Contains(">80</output>", RenderedView.From(html, "ui-slider__value ui-slider__value--end"), StringComparison.Ordinal);
        Assert.Contains("ui-slider__bubble ui-slider__bubble--end", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASingleSliderKeepsOneHandleNamedByItsCaption()
    {
        var html = RenderedView.From(await RenderedView.RenderAsync<SingleView>(), "ui-slider");

        Assert.DoesNotContain("role=\"group\"", RenderedView.FirstTag(html), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Level\"", RenderedView.FirstTag(RenderedView.From(html, "ui-slider__input")), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-slider__input--end", html, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-slider-end-fraction", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-slider__values", html, StringComparison.Ordinal);
    }

    /// <summary>The end binds two-way on its own handle; a bound bound reaches both handles, as a push of it must.</summary>
    [Fact]
    public async Task ABoundBandBindsEachEndOnItsHandleAndTheBoundsOnBoth()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Value"] = 30m, ["EndValue"] = 60m, ["Max"] = 120m });
        var html = RenderedView.From(await RenderedView.RenderAsync<BoundBandView, BandController>(values), "ui-slider");
        var start = StartHandle(html);
        var end = RenderedView.FirstTag(RenderedView.From(html, "ui-slider__input ui-slider__input--end"));

        Assert.Contains("data-ui-bind-value=", start, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-bind-end-value=", start, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-end-value=", end, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-bind-value=", end, StringComparison.Ordinal);
        Assert.Contains("value=\"60\"", end, StringComparison.Ordinal);

        foreach (var handle in new[] { start, end })
            Assert.Contains("max=\"120\"", handle, StringComparison.Ordinal);

        Assert.Equal(2, MaxBinding().Count(html));
    }

    [Fact]
    public async Task SliderReadoutCarriesWidestValueSizerAcrossFractionalSignedAndSteppedBounds()
    {
        var html = await RenderedView.RenderAsync<SamplerSliderView>();

        Assert.Contains("data-ui-slider-value-sizer=\"0.00\">0.85</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"000\">50</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"0.00\">9.95</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"00.00\">19.95</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"-0.00\">-0.85</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"0000\">100</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"00.0\">0.5</output>", html, StringComparison.Ordinal);
        Assert.Contains("data-ui-slider-value-sizer=\"00.00\">0.25</output>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HorizontalSliderBesideFieldTakesRowFieldBoxWhileStackedSliderOmitsIt()
    {
        var html = await RenderedView.RenderAsync<RowBoxSliderView>();
        var sideBySideRow = RenderedView.FirstTag(RenderedView.From(html[html.IndexOf("data-ui-name=\"row-slider\"", StringComparison.Ordinal)..], "ui-slider__row"));
        var endsRow = RenderedView.FirstTag(RenderedView.From(html[html.IndexOf("data-ui-name=\"ends-slider\"", StringComparison.Ordinal)..], "ui-slider__row"));
        var stackedRow = RenderedView.FirstTag(RenderedView.From(html[html.IndexOf("data-ui-name=\"stacked-slider\"", StringComparison.Ordinal)..], "ui-slider__row"));

        Assert.Contains("--ui-slider-row-box: var(--ui-slider-row-floor, 1.5rem)", sideBySideRow, StringComparison.Ordinal);
        Assert.Contains("--ui-slider-row-box-md: var(--ui-field-box-medium)", sideBySideRow, StringComparison.Ordinal);
        Assert.Contains("--ui-slider-row-box: var(--ui-field-box-medium)", endsRow, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-slider-row-box", stackedRow, StringComparison.Ordinal);
    }

    /// <summary>The start's handle: the track's first child, since the end's class begins with the start's.</summary>
    private static string StartHandle(string html)
    {
        var track = RenderedView.From(html, "ui-slider__track");

        return RenderedView.FirstTag(track[RenderedView.FirstTag(track).Length..]);
    }

    [GeneratedRegex(@"data-ui-bind-max=""\d+""")]
    private static partial Regex MaxBinding();

    internal sealed class BandView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-band";

        protected override IVisualComponent CreateContent()
            => new SliderComponent("band")
                .SetTitle("Price")
                .SetIsRange()
                .SetStep(5)
                .SetMinDistance(10)
                .SetValue(20)
                .SetEndValue(80)
                .SetShowValue();
    }

    internal sealed class SingleView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-single";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new SliderComponent("single").SetTitle("Level").SetValue(40));
    }

    internal sealed class BoundBandView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-band-bound";

        protected override IVisualComponent CreateContent()
            => new SliderComponent("bound-band")
                .SetIsRange()
                .BindMax(nameof(BandController.Ceiling))
                .BindValue(nameof(BandController.From))
                .BindEndValue(nameof(BandController.To));
    }

    internal sealed partial class BandController : UIControllerBase
    {
        [RecursiveMember]
        public partial decimal? From { get; set; }

        [RecursiveMember]
        public partial decimal? To { get; set; }

        [RecursiveMember]
        public partial decimal? Ceiling { get; set; }
    }

    internal sealed class SamplerSliderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-sampler";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SliderComponent("s1").SetTitle("Top P").SetRange(0m, 1m).SetStep(0.05m).SetValue(0.85m).SetShowValue())
                .AddChild(new SliderComponent("s2").SetTitle("Percent").SetRange(0m, 100m).SetStep(1m).SetValue(50m).SetShowValue())
                .AddChild(new SliderComponent("s3").SetTitle("Ten").SetRange(0m, 10m).SetStep(0.05m).SetValue(9.95m).SetShowValue())
                .AddChild(new SliderComponent("s4").SetTitle("Twenty").SetRange(0m, 20m).SetStep(0.05m).SetValue(19.95m).SetShowValue())
                .AddChild(new SliderComponent("s5").SetTitle("Signed").SetRange(-2m, 2m).SetStep(0.05m).SetValue(-0.85m).SetShowValue())
                .AddChild(new SliderComponent("s6").SetTitle("Wide").SetRange(-5m, 1000m).SetStep(1m).SetValue(100m).SetShowValue())
                .AddChild(new SliderComponent("s7").SetTitle("SteppedOne").SetRange(0.5m, 100m).SetStep(95m).SetValue(0.5m).SetShowValue())
                .AddChild(new SliderComponent("s8").SetTitle("SteppedTwo").SetRange(0.25m, 100m).SetStep(95m).SetValue(0.25m).SetShowValue());
    }

    internal sealed class RowBoxSliderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.slider-row-box";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIResponsive<UIOrientation>.Create(UIOrientation.Vertical, md: UIOrientation.Horizontal))
                    .AddChild(new SliderComponent("row-slider").SetTitle("Traffic").SetValue(40m))
                    .AddChild(new NumberInputComponent("row-number").SetTitle("Exact").SetValue(40m))
                )
                .AddChild(new ContainerComponent()
                    .SetWrapEnds(true)
                    .AddChild(new StackPanelComponent().AddChild(new SliderComponent("ends-slider").SetTitle("Gain").SetValue(75m)))
                    .AddChild(new StackPanelComponent().SetOrientation(UIOrientation.Horizontal).AddChild(new ButtonComponent().SetTitle("Reset")))
                )
                .AddChild(new StackPanelComponent()
                    .AddChild(new SliderComponent("stacked-slider").SetTitle("Volume").SetValue(50m))
                    .AddChild(new NumberInputComponent("stacked-number").SetTitle("Exact volume").SetValue(50m))
                );
    }
}
