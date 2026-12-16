using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A file tile wears the face an image input's shelf draws a file in: the file kind's glyph or its author's, the name, a size the page
/// writes, the file's facts on the root for the page to draw again from; pressable as a surface is, and only where it is clickable. A
/// list of <see cref="FileItem"/>s draws a tile per file through <see cref="DefaultFileTemplate"/>.
/// </summary>
public sealed class FileTileRenderTests
{
    [Fact]
    public async Task ATileShowsItsKindsGlyphAndNameAndCarriesItsFacts()
    {
        var tile = TilesOf(await RenderedView.RenderAsync<FileTilesView>())[0];
        var root = RenderedView.FirstTag(tile);

        Assert.Contains($"{WebAttributes.FileTileName}=\"minutes.pdf\"", root, StringComparison.Ordinal);
        Assert.Contains("title=\"minutes.pdf\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FileTileType}=\"application/pdf\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FileTileSize}=\"1536\"", root, StringComparison.Ordinal);
        Assert.Contains("ui-surface--clickable", root, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebClassNames.FileTileGlyph} ui-icon-glyph--ne-picture-as-pdf", tile, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"{WebClassNames.FileTileName}\">minutes.pdf</span>", tile, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"{WebClassNames.FileTileSize}\"></span>", tile, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAuthorsGlyphWinsAndATileNotClickableTakesNoPress()
    {
        var starred = TilesOf(await RenderedView.RenderAsync<FileTilesView>())[1];
        var root = RenderedView.FirstTag(starred);

        Assert.Contains($"{WebAttributes.FileTileIcon}=\"{UIGlyphs.Star}\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebClassNames.FileTileGlyph} ui-icon-glyph--ne-star", starred, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-surface--clickable", root, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", root, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.EventSuppress(EventNames.Click), root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APushedFileLandsOnItsFactsAndItsName()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundFileTileView, FileTileController>();

        IReadOnlyList<WebDomOperation> name = OperationsOf(metadata, nameof(FileTileComponent.FileName));

        Assert.Contains(name, static operation => operation.Kind == nameof(WebDomOperationKind.Attribute) && operation.Name == WebAttributes.FileTileName);
        Assert.Contains(name, static operation => operation.Kind == nameof(WebDomOperationKind.Attribute) && operation.Name == "title");
        Assert.Contains(name, static operation => operation.Kind == nameof(WebDomOperationKind.Text) && operation.Target == $".{WebClassNames.FileTileName}");
        Assert.Contains(OperationsOf(metadata, nameof(FileTileComponent.FileSize)), static operation => operation.Name == WebAttributes.FileTileSize);
        Assert.Contains(OperationsOf(metadata, nameof(FileTileComponent.ContentType)), static operation => operation.Name == WebAttributes.FileTileType);
        Assert.Contains(OperationsOf(metadata, nameof(FileTileComponent.Icon)), static operation => operation.Name == WebAttributes.FileTileIcon);
        Assert.Contains(OperationsOf(metadata, nameof(FileTileComponent.Clickable)), static operation => operation.Kind == nameof(WebDomOperationKind.ToggleClass) && operation.Name == "ui-surface--clickable");
    }

    [Fact]
    public async Task AListOfFilesDrawsATilePerFileFromItsFacts()
    {
        // The items view also carries its template for the page to draw new rows from: the rows are the tiles a file names.
        List<string> tiles = [.. TilesOf(await RenderedView.RenderAsync<FileListView>()).Where(static tile => RenderedView.FirstTag(tile).Contains($"{WebAttributes.FileTileName}=\"", StringComparison.Ordinal))];

        Assert.Equal(2, tiles.Count);
        Assert.Contains($"{WebAttributes.FileTileName}=\"backup.zip\"", RenderedView.FirstTag(tiles[0]), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FileTileSize}=\"4096\"", RenderedView.FirstTag(tiles[0]), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FileTileType}=\"application/zip\"", RenderedView.FirstTag(tiles[0]), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-loading", RenderedView.FirstTag(tiles[0]), StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FileTileName}=\"export.csv\"", RenderedView.FirstTag(tiles[1]), StringComparison.Ordinal);
        Assert.Contains("ui-loading", RenderedView.FirstTag(tiles[1]), StringComparison.Ordinal);
    }

    /// <summary>Each tile's markup, from its opening tag to the next tile's.</summary>
    private static List<string> TilesOf(string html)
    {
        List<int> starts = [];

        for (var at = html.IndexOf($"class=\"{WebClassNames.FileTile}", StringComparison.Ordinal); at >= 0; at = html.IndexOf($"class=\"{WebClassNames.FileTile}", at + 1, StringComparison.Ordinal))
        {
            if (html[at + 7 + WebClassNames.FileTile.Length] is ' ' or '"')
                starts.Add(html.LastIndexOf('<', at, StringComparison.Ordinal));
        }

        return [.. starts.Select((start, index) => html[start..(index + 1 < starts.Count ? starts[index + 1] : html.Length)])];
    }

    private static IReadOnlyList<WebDomOperation> OperationsOf(WebRenderMetadata metadata, string property)
        => metadata.PropertyDefinitions.Single(definition => definition.ComponentTypeKey == FileTileComponent.ComponentTypeKey && definition.PropertyName == property).Operations;

    internal sealed class FileTilesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-tiles";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FileTileComponent()
                    .SetFileName("minutes.pdf")
                    .SetContentType("application/pdf")
                    .SetFileSize(1536)
                    .SetClickable(true)
                    .OnClick(nameof(RenderedViewController.Act))
                )
                .AddChild(new FileTileComponent().SetFileName("notes.txt").SetIcon(UIGlyphs.Star));
    }

    internal sealed class FileListView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-list";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetTemplate(new DefaultFileTemplate())
                .SetItems(
                [
                    new FileItem { Id = "backup", FileName = "backup.zip", FileSize = 4096, ContentType = "application/zip" },
                    new FileItem { Id = "export", FileName = "export.csv", Loading = true }
                ]);
    }

    internal sealed class BoundFileTileView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.file-tile-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FileTileComponent()
                    .BindFileName(nameof(FileTileController.Name))
                    .BindFileSize(nameof(FileTileController.Size))
                    .BindContentType(nameof(FileTileController.Type))
                    .BindIcon(nameof(FileTileController.Glyph))
                    .BindClickable(nameof(FileTileController.Pressable))
                );
    }
}

/// <summary>A controller whose file the bound tile shows; the render reads its values from the stub, never from here.</summary>
internal sealed partial class FileTileController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Name { get; set; }

    [RecursiveMember]
    public partial long? Size { get; set; }

    [RecursiveMember]
    public partial string? Type { get; set; }

    [RecursiveMember]
    public partial string? Glyph { get; set; }

    [RecursiveMember]
    public partial bool? Pressable { get; set; }
}
