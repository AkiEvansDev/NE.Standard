using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Items;

/// <summary>
/// What <c>TreeComponent</c> is built from: a bound node template, a variant per kind, the node events on the row template,
/// and the flat walking-order list <c>TreeNode.Flatten</c> writes.
/// </summary>
public sealed class TreeComponentTests
{
    [Fact]
    public void TheDefaultNodeIsBoundToTheModelAndAKindIsAVariant()
    {
        TreeComponent tree = new TreeComponent().AddNodeKind("folder", node => node.SetIcon("folder"));
        IReadOnlyDictionary<string, IVisualComponent> templates = ((ITemplatedComponent)tree).Templates;

        TreeNodeComponent node = Assert.IsType<TreeNodeComponent>(templates[TemplateNames.Node]);
        UIBinding renamed = Assert.Single(node.Bindings, binding => binding.Target == TreeNodeComponent.RenamedTitleProperty);

        Assert.Equal(UIBindingMode.TwoWay, renamed.Mode);
        Assert.Equal(nameof(ITreeNodeModel.Title), renamed.Source.ToString());
        Assert.Contains(node.Bindings, binding => binding.Target == TreeNodeComponent.ParentIdProperty && binding.Scope == UIBindingScope.Relative);
        Assert.Equal("folder", Assert.IsType<TreeNodeComponent>(templates["node:folder"]).Icon);
    }

    [Fact]
    public void TheNodeEventsGoOnTheRowTemplate()
    {
        TreeComponent tree = new TreeComponent()
            .OnItemClickWithItemKey("Press")
            .OnItemOpenWithItemKey("Open")
            .OnItemUnfoldWithItemKey("Load")
            .OnItemRenameWithItemKey("Rename");

        Assert.Equal([EventNames.Click, EventNames.Open, EventNames.Unfold, EventNames.Rename], tree.RowTemplate!.Events.Select(uiEvent => uiEvent.Name));
    }

    [Fact]
    public void APressOnANodeIsTheRowsClickWithTheArgumentAnItemsViewPasses()
    {
        UIEvent byKey = Assert.Single(new TreeComponent().OnItemClickWithItemKey("Press").RowTemplate!.Events);
        UIEvent byItem = Assert.Single(new TreeComponent().OnItemClickWithItem("Press", "node").RowTemplate!.Events);
        UIEvent byKind = Assert.Single(new TreeComponent().OnItemClickWith("Press", "key", UIActionArgumentKind.CurrentItemKey).RowTemplate!.Events);
        DefaultTextTemplate listTemplate = new();

        _ = new ItemsViewComponent().OnItemClickWithItemKey("Press").SetTemplate(listTemplate);

        UIEvent listed = Assert.Single(listTemplate.Events);

        Assert.All([byKey, byItem, byKind], press => Assert.Equal(EventNames.Click, press.Name));
        Assert.Equal(listed.Action.Arguments["id"], byKey.Action.Arguments["id"]);
        Assert.Equal(UIAction.ArgCurrentItem("node").Value, byItem.Action.Arguments["node"]);
        Assert.Equal(UIAction.ArgCurrentItemKey("key").Value, byKind.Action.Arguments["key"]);
    }

    [Fact]
    public void TheDefaultEmptyTemplateIsConfiguredInPlaceAndRefusedOnceReplaced()
    {
        DefaultEmptyTemplate? configured = null;
        TreeComponent tree = new TreeComponent().ConfigureDefaultEmptyTemplate(empty => configured = empty.SetTitle("No notes yet."));

        Assert.NotNull(configured);
        Assert.Same(configured, tree.EmptyTemplate);
        _ = Assert.Throws<InvalidOperationException>(() => new TreeComponent().SetEmptyTemplate(new TextComponent()).ConfigureDefaultEmptyTemplate(_ => { }));
    }

    private sealed record Entry(string Id, params Entry[] Children);

    [Fact]
    public void FlattenWritesTheWalkingOrderAndTheParentKeys()
    {
        Entry[] roots =
        [
            new("src", new Entry("controllers", new Entry("home")), new Entry("program")),
            new("readme")
        ];

        IReadOnlyList<TreeNode> nodes = TreeNode.Flatten(roots, entry => entry.Children, entry => new TreeNode { Id = entry.Id, Title = entry.Id });

        Assert.Equal(["src", "controllers", "home", "program", "readme"], nodes.Select(node => node.Id));
        Assert.Equal([null, "src", "controllers", "src", null], nodes.Select(node => node.ParentId));
    }
}
