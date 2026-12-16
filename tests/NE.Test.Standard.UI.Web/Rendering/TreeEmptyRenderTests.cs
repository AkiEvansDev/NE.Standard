using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A tree with no nodes on its first paint draws its empty template in its host, as a list does, and one with nodes does not; the
/// chevron is behind an event boundary, so a press on it folds and never reaches the row's click.
/// </summary>
public sealed partial class TreeEmptyRenderTests
{
    private const string EmptyWords = "No notes yet.";

    [Fact]
    public async Task AnEmptyTreeDrawsItsEmptyTemplateInItsHost()
    {
        var host = RenderedView.From(await RenderedView.RenderAsync<StaticEmptyView>(), "ui-tree__host");

        Assert.Contains(WebAttributes.EmptyPlaceholder, host, StringComparison.Ordinal);
        Assert.Contains(EmptyWords, host, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundTreeHandedNoNodesDrawsItsEmptyTemplateAndOneHandedNodesDoesNot()
    {
        var empty = RenderedView.From(await RenderedView.RenderAsync<BoundView, NotesController>(new AnyItems([])), "ui-tree__host");
        var filled = RenderedView.From(await RenderedView.RenderAsync<BoundView, NotesController>(new AnyItems([new TreeNode { Id = "groceries", Title = "Groceries" }])), "ui-tree__host");

        Assert.Contains(WebAttributes.EmptyPlaceholder, empty, StringComparison.Ordinal);
        Assert.Contains(EmptyWords, empty, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.EmptyPlaceholder, filled, StringComparison.Ordinal);
        Assert.DoesNotContain(EmptyWords, filled, StringComparison.Ordinal);
        Assert.Contains("Groceries", filled, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheChevronKeepsItsPressFromTheRow()
    {
        var html = await RenderedView.RenderAsync<BoundView, NotesController>(new AnyItems([new TreeNode { Id = "groceries", Title = "Groceries" }]));
        var chevron = RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-tree__host"), "ui-tree-node__toggle"));

        Assert.Contains(WebAttributes.EventBoundary, chevron, StringComparison.Ordinal);
    }

    internal sealed partial class NotesController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<TreeNode> Nodes { get; } = [];

        public string? Opened { get; private set; }

        [UICommand]
        public void OpenNote(string id)
            => Opened = id;
    }

    private sealed class StaticEmptyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tree-empty";

        protected override IVisualComponent CreateContent()
            => new TreeComponent()
                .SetItems([])
                .ConfigureDefaultEmptyTemplate(empty => empty.SetTitle(EmptyWords));
    }

    private sealed class BoundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tree-empty-bound";

        protected override IVisualComponent CreateContent()
            => new TreeComponent()
                .BindItems(nameof(NotesController.Nodes))
                .ConfigureDefaultEmptyTemplate(empty => empty.SetTitle(EmptyWords))
                .OnItemClickWithItemKey(nameof(NotesController.OpenNote));
    }

    /// <summary>The session's nodes for the one items host on the page.</summary>
    private sealed class AnyItems(IReadOnlyList<object?> items) : IWebRenderValues
    {
        public bool TryGetValue(UIPropertyAddress address, out object? value)
        {
            value = null;
            return false;
        }

        public bool TryGetItems(UIComponentAddress component, out IReadOnlyList<object?> result)
        {
            result = items;
            return true;
        }
    }
}
