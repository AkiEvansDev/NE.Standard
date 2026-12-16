using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// Every event shorthand of the core's components offers the extras it adds beside what the command is for (#254): a move's index, a
/// tab menu's entry and tab, a drop. The key or item a shorthand passes under the name the author gives is the command's own, so a
/// command whose parameter is named otherwise is still warned of — it would get null.
/// </summary>
public sealed class UIOfferedArgumentTests
{
    [Fact]
    public void EveryArgumentACoreShorthandAddsIsOffered()
    {
        (List<string> unoffered, HashSet<string> called) = OfferedArgumentsSweep.Run(typeof(TreeComponent).Assembly);

        Assert.Contains("TreeComponent.OnItemMoveWithItemKey", called);
        Assert.Contains("TableComponent.OnItemMoveWithItemKey", called);
        Assert.Contains("ItemsViewComponent.OnItemMoveWithItemKey", called);
        Assert.Empty(unoffered);
    }

    [Fact]
    public void ARowsKeyACommandHasNoParameterForStillWarns()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestOfferedView(new TreeComponent().BindItems(nameof(UITestOfferedController.Nodes)).OnItemClickWithItemKey(nameof(UITestOfferedController.Open))), typeof(UITestOfferedController));

        Assert.Contains(view.Warnings, static warning => warning.Kind == UICompileWarningKind.Advisory && warning.Message.Contains("'id'", StringComparison.Ordinal));
    }

    [Fact]
    public void AMovesIndexACommandLeavesUntakenDoesNotWarn()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestOfferedView(new TreeComponent().BindItems(nameof(UITestOfferedController.Nodes)).OnItemMoveWithItemKey(nameof(UITestOfferedController.Move))), typeof(UITestOfferedController));

        Assert.Empty(view.Warnings);
    }
}

internal sealed partial class UITestOfferedController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } = [];

    [UICommand]
    public void Open(string? key = null)
        => _ = key;

    [UICommand]
    public void Move(string? id = null)
        => _ = id;
}

internal sealed class UITestOfferedView(IVisualComponent content) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.offered-arguments";

    protected override IVisualComponent CreateContent()
        => content;
}
