using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A background picture's dim and blur reach the page as numbers the stylesheet draws with, beside attributes saying a picture is shown,
/// blurred, and dimmed at the edges alone; a bound value outside its range is held to it rather than refused.
/// </summary>
public sealed partial class SurfaceImageRenderTests
{
    private const string Picture = "/images/harbour-sky.jpg";

    [Fact]
    public void TheDimIsHeldToItsRangeAndTheBlurDrawsOnlyAboveZero()
    {
        Assert.Equal("0.4", WebCssValues.BackgroundImageDim(0.4));
        Assert.Equal("1", WebCssValues.BackgroundImageDim(1.5));
        Assert.Equal("0", WebCssValues.BackgroundImageDim(-0.2));
        Assert.Empty(WebCssValues.BackgroundImageDim(double.NaN));

        Assert.Equal("12.5px", WebCssValues.BackgroundImageBlur(12.5));
        Assert.Empty(WebCssValues.BackgroundImageBlur(0));
        Assert.Empty(WebCssValues.BackgroundImageBlur(-4));
        Assert.Empty(WebCssValues.BackgroundImageBlur(double.PositiveInfinity));
    }

    [Fact]
    public async Task AStaticDimBlurAndVignetteAreWrittenOnTheRoot()
    {
        var tag = await TagAsync<StaticView>("vignette");

        Assert.Contains($"{SurfaceStyleRenderer.ImageAttribute}", tag, StringComparison.Ordinal);
        Assert.Contains($"{SurfaceStyleRenderer.ImageDimAttribute}=\"vignette\"", tag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SurfaceImageBlur}", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-surface-image-dim: 0.4", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-surface-image-blur: 12px", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEvenDimAndNoBlurWriteNeitherAttribute()
    {
        var tag = await TagAsync<StaticView>("even");

        Assert.Contains($"{SurfaceStyleRenderer.ImageAttribute}", tag, StringComparison.Ordinal);
        Assert.Contains("--ui-surface-image-dim: 0.6", tag, StringComparison.Ordinal);
        Assert.DoesNotContain(SurfaceStyleRenderer.ImageDimAttribute, tag, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SurfaceImageBlur, tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-surface-image-blur", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASurfaceWithNoPictureIsNotMarkedAsShowingOne()
        => Assert.DoesNotContain(SurfaceStyleRenderer.ImageAttribute, await TagAsync<StaticView>("bare"), StringComparison.Ordinal);

    [Fact]
    public async Task ABoundDimAboveOneIsDrawnAtOneAndANegativeBlurNotAtAll()
    {
        Dictionary<string, object?> values = new()
        {
            [nameof(ISurfaceComponent.BackgroundImage)] = Picture,
            [nameof(ISurfaceComponent.BackgroundImageDim)] = 1.5,
            [nameof(ISurfaceComponent.BackgroundImageBlur)] = -3d
        };
        var html = await RenderedView.RenderAsync<BoundView, SurfaceImageController>(new NamedRenderValues(values)).ConfigureAwait(true);
        var tag = RenderedView.FirstTag(RenderedView.From(html, "ui-surface"));

        Assert.Contains("--ui-surface-image-dim: 1", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("--ui-surface-image-dim: 1.5", tag, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SurfaceImageBlur, tag, StringComparison.Ordinal);
    }

    /// <summary>The server half of a pushed picture's check: <c>Client/tests/background-image-source.test.ts</c> reads the same corpus.</summary>
    [Theory]
    [MemberData(nameof(IconValueCorpusTests.CaseNames), MemberType = typeof(IconValueCorpusTests))]
    public async Task ABoundPictureIsReadAsTheIconCorpusReadsIt(string name)
    {
        IconValueCorpusTests.IconCase iconCase = IconValueCorpusTests.Find(name);
        Dictionary<string, object?> values = new() { [nameof(ISurfaceComponent.BackgroundImage)] = iconCase.Value };
        var html = await RenderedView.RenderAsync<BoundView, SurfaceImageController>(new NamedRenderValues(values)).ConfigureAwait(true);
        var tag = WebUtility.HtmlDecode(RenderedView.FirstTag(RenderedView.From(html, "ui-surface")));

        Assert.Equal(iconCase.Url.Length > 0, ShowsPicture().IsMatch(tag));

        if (iconCase.Url.Length > 0)
            Assert.Contains($"--ui-surface-image: {iconCase.Url}", tag, StringComparison.Ordinal);
        else
            Assert.DoesNotContain("--ui-surface-image:", tag, StringComparison.Ordinal);
    }

    [GeneratedRegex($@"{SurfaceStyleRenderer.ImageAttribute}(?![-\w])")]
    private static partial Regex ShowsPicture();

    [Fact]
    public void ADimOutsideZeroToOneIsRefusedWhenTheViewIsBuilt()
    {
        UITestSurfaceView view = new(new SurfaceComponent("too-dim").SetBackgroundImage(Picture).SetBackgroundImageDim(1.2));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains("'too-dim'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(ISurfaceComponent.BackgroundImageDim), refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeBlurIsRefusedWhenTheViewIsBuilt()
    {
        UITestSurfaceView view = new(new ContainerComponent("unblurred").SetBackgroundImage(Picture).SetBackgroundImageBlur(-1));

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => view.Regions);

        Assert.Contains(nameof(ISurfaceComponent.BackgroundImageBlur), refusal.Message, StringComparison.Ordinal);
    }

    private static async Task<string> TagAsync<TView>(string name)
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        var html = await RenderedView.RenderAsync<TView>().ConfigureAwait(true);
        return RenderedView.NamedTag(html, name);
    }

    internal sealed class StaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-image";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("vignette")
                    .SetBackgroundImage(Picture)
                    .SetBackgroundImageDim(0.4)
                    .SetBackgroundImageDimMode(UIBackgroundDimMode.Vignette)
                    .SetBackgroundImageBlur(12)
                )
                .AddChild(new ContainerComponent("even").SetBackgroundImage(Picture).SetBackgroundImageDim(0.6).SetBackgroundImageBlur(0))
                .AddChild(new ContainerComponent("bare").SetBackgroundImageDim(0.6));
    }

    internal sealed class BoundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.surface-image-bound";

        protected override IVisualComponent CreateContent()
            => new SurfaceComponent()
                .BindBackgroundImage(nameof(SurfaceImageController.Picture))
                .BindBackgroundImageDim(nameof(SurfaceImageController.Dim))
                .BindBackgroundImageBlur(nameof(SurfaceImageController.Blur));
    }
}

/// <summary>The reader's wallpaper settings a bound surface reads; the render takes its values from the test, never from here.</summary>
internal sealed partial class SurfaceImageController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Picture { get; set; }

    [RecursiveMember]
    public partial double? Dim { get; set; }

    [RecursiveMember]
    public partial double? Blur { get; set; }
}

internal sealed class UITestSurfaceView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.surface-image-validation";

    protected override IVisualComponent CreateContent()
        => content;
}
