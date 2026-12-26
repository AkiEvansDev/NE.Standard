using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An image input's crop: the frame and the side the client crops a chosen picture to, written on the root of every single-picture
/// shape and on no other input, and refused on a shelf, which takes its pictures as they are.
/// </summary>
public sealed class ImageCropRenderTests
{
    [Fact]
    public async Task EverySinglePictureShapeCarriesItsFrameAndSize()
    {
        List<string> roots = InputRoots(await RenderedView.RenderAsync<CropView>());

        Assert.Equal(4, roots.Count);

        Assert.Contains("ui-image-input--picture", roots[0], StringComparison.Ordinal);
        Assert.Contains("data-ui-image-crop=\"square\"", roots[0], StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-image-crop-size", roots[0], StringComparison.Ordinal);

        Assert.Contains("ui-image-input--avatar", roots[1], StringComparison.Ordinal);
        Assert.Contains("data-ui-image-crop=\"circle\"", roots[1], StringComparison.Ordinal);
        Assert.Contains("data-ui-image-crop-size=\"512\"", roots[1], StringComparison.Ordinal);

        Assert.Contains("ui-image-input--inline", roots[2], StringComparison.Ordinal);
        Assert.Contains("data-ui-image-crop=\"circle\"", roots[2], StringComparison.Ordinal);

        Assert.DoesNotContain("data-ui-image-crop", roots[3], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AShelfWithACropFailsTheRender()
    {
        InvalidOperationException multiple = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderedView.RenderAsync<MultipleCropView>());

        Assert.Contains("single picture", multiple.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACropSizeOfNothingIsRefused()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new ImageInputComponent().SetCropSize(0));

    /// <summary>The opening tag of every image input in the render, in order.</summary>
    private static List<string> InputRoots(string html)
    {
        List<string> roots = [];

        for (var rest = html; rest.Contains("class=\"ui-image-input ", StringComparison.Ordinal); rest = rest[(rest.IndexOf("class=\"ui-image-input ", StringComparison.Ordinal) + 1)..])
            roots.Add(RenderedView.FirstTag(RenderedView.From(rest, "ui-image-input")));

        return roots;
    }

    internal sealed class CropView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.image-crop";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ImageInputComponent().SetCrop(UIImageCrop.Square))
                .AddChild(new ImageInputComponent().SetVariant(UIImageInputVariant.Avatar).SetCrop(UIImageCrop.Circle).SetCropSize(512))
                .AddChild(new ImageInputComponent().SetVariant(UIImageInputVariant.Inline).SetCrop(UIImageCrop.Circle))
                .AddChild(new ImageInputComponent().SetVariant(UIImageInputVariant.Inline));
    }

    internal sealed class MultipleCropView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.image-crop-multiple";

        protected override IVisualComponent CreateContent()
            => new ImageInputComponent().SetVariant(UIImageInputVariant.Tiles).SetCrop(UIImageCrop.Circle);
    }
}
