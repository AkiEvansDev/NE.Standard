using System;
using System.IO;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A tree node's word on whether it is a folder a drag drops onto (<c>IsFolder</c>), on the node's root for the tree engine, and the
/// folder glyph's colour in the file dress.
/// </summary>
public sealed class TreeFolderRenderTests
{
    [Fact]
    public async Task ANodeSaysWhetherItIsAFolderOnlyWhereItsItemSays()
    {
        var html = await RenderedView.RenderAsync<FolderView>();

        Assert.Equal("true", FolderWordOf(html, "Empty folder"));
        Assert.Equal("false", FolderWordOf(html, "notes.md"));
        Assert.Null(FolderWordOf(html, "Unsaid"));
    }

    [Fact]
    public void TheFolderGlyphIsSolarGoldShadedOnTheLightPageAndTintedOnTheDark()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", "ui-tree.less"));
        var light = new ColorVariant(ColorName.SolarGold, ColorAdjustment.Shade, 3).ToHex()[..7];
        var dark = new ColorVariant(ColorName.SolarGold, ColorAdjustment.Tint, 2).ToHex()[..7];

        Assert.Contains($"color: light-dark({light}, {dark});", stylesheet, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The folder word on the node whose title is <paramref name="title"/>: the attribute on the node's root, the nearest before it.</summary>
    private static string? FolderWordOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No node titled {title}.");

        var node = html.LastIndexOf("class=\"ui-tree-node\"", at, StringComparison.Ordinal);
        var tag = html[html.LastIndexOf('<', node, StringComparison.Ordinal)..(html.IndexOf('>', node, StringComparison.Ordinal) + 1)];
        var name = $"{WebAttributes.TreeFolder}=\"";
        var word = tag.IndexOf(name, StringComparison.Ordinal);

        return word < 0 ? null : tag[(word + name.Length)..tag.IndexOf('"', word + name.Length, StringComparison.Ordinal)];
    }

    internal sealed class FolderView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tree-folders";

        protected override IVisualComponent CreateContent()
            => new TreeComponent()
                .SetDraggable(true)
                .SetItems(
                [
                    new TreeNode { Id = "empty", Title = "Empty folder", IsFolder = true },
                    new TreeNode { Id = "notes", Title = "notes.md", IsFolder = false },
                    new TreeNode { Id = "unsaid", Title = "Unsaid" }
                ]);
    }
}
