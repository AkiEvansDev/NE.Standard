using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The messenger's attaching: a thumbnails-only shelf that draws no picking square and no words, and a file or image input that
/// names the component it takes drops and pastes on by the id the client finds that component by.
/// </summary>
public sealed partial class FileDropTargetRenderTests
{
    [Fact]
    public async Task AShelfIsAMultiPictureShelfWithNothingButItsThumbnails()
    {
        var shelf = RenderedView.From(await RenderedView.RenderAsync<ComposerView>(), "ui-image-input");
        var root = RenderedView.FirstTag(shelf);

        Assert.Contains("ui-image-input--shelf", root, StringComparison.Ordinal);
        Assert.Contains("ui-image-input--files", root, StringComparison.Ordinal);
        Assert.Contains("ui-image-input--multiple", root, StringComparison.Ordinal);
        Assert.Contains("ui-image-input__tiles", shelf, StringComparison.Ordinal);
        Assert.Contains("ui-image-input__selections", shelf, StringComparison.Ordinal);
        Assert.Matches(NativeMultipleRegex(), shelf);
        Assert.DoesNotContain("ui-image-input__add", shelf, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-image-input__text", shelf, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileTilesShelfMarksItselfAsFilesAndNamesItsAddButtonForFiles()
    {
        var html = await RenderedView.RenderAsync<TilesComparisonView>();
        var splitAt = html.IndexOf("data-ui-name=\"pictures\"", StringComparison.Ordinal);
        var filesRoot = RenderedView.NamedTag(html, "files");
        var picturesRoot = RenderedView.NamedTag(html, "pictures");

        Assert.Contains("ui-image-input--files", filesRoot, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Choose files\"", html[..splitAt], StringComparison.Ordinal);
        Assert.DoesNotContain("ui-image-input--files", picturesRoot, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Choose a picture\"", html[splitAt..], StringComparison.Ordinal);
    }

    /// <summary>A submit of the form waits for the squares still on their way, found by the form the list they go out on names.</summary>
    [Fact]
    public async Task AShelfNamesItsFormOnTheListItSends()
    {
        var shelf = RenderedView.From(await RenderedView.RenderAsync<ComposerView>(), "ui-image-input");

        Assert.Matches(SelectionsFormRegex(), shelf);
    }

    [Fact]
    public async Task AnInputNamesItsDropTargetByTheIdTheClientFindsItBy()
    {
        var html = await RenderedView.RenderAsync<ComposerView>();
        var composer = IdOf(RenderedView.FirstTag(html[html.LastIndexOf('<', html.IndexOf("data-ui-name=\"composer\"", StringComparison.Ordinal), StringComparison.Ordinal)..]));

        Assert.Contains($"data-ui-file-drop-target-id=\"{composer}\"", RenderedView.FirstTag(RenderedView.From(html, "ui-image-input")), StringComparison.Ordinal);
        Assert.Contains($"data-ui-file-drop-target-id=\"{composer}\"", RenderedView.FirstTag(RenderedView.From(html, "ui-file-input")), StringComparison.Ordinal);
    }

    /// <summary>Refused when the view compiles (<c>UIDropTargetCompileTests</c>), so no page of it is drawn.</summary>
    [Fact]
    public async Task ADropTargetTheViewDoesNotHaveDrawsNoPage()
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderedView.RenderAsync<MisspelledView>());

        Assert.Contains("'composr'", error.Message, StringComparison.Ordinal);
    }

    private static string IdOf(string tag)
        => IdRegex().Match(tag).Groups["id"].Value;

    [GeneratedRegex("data-ui-id=\"(?<id>[0-9]+)\"")]
    private static partial Regex IdRegex();

    [GeneratedRegex("<input class=\"ui-image-input__native\"[^>]* multiple")]
    private static partial Regex NativeMultipleRegex();

    [GeneratedRegex("<input class=\"ui-image-input__selections\"[^>]* data-ui-form-id=\"message\"")]
    private static partial Regex SelectionsFormRegex();

    internal sealed class ComposerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-drop-target";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FileInputComponent("attachments").SetVariant(UIFileInputVariant.Shelf).SetDropTargetId("composer").SetFormId("message"))
                .AddChild(new StackPanelComponent("composer")
                    .AddChild(new TextAreaComponent())
                    .AddChild(new FileInputComponent().SetDropTargetId("composer"))
                );
    }

    internal sealed class TilesComparisonView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-vs-image-tiles";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FileInputComponent("files").SetVariant(UIFileInputVariant.Tiles))
                .AddChild(new ImageInputComponent("pictures").SetVariant(UIImageInputVariant.Tiles));
    }

    internal sealed class MisspelledView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-drop-target-misspelled";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ImageInputComponent().SetDropTargetId("composr"))
                .AddChild(new StackPanelComponent("composer"));
    }
}
