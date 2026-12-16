using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A notes tree whose rename reads the tree again: the stored names, cleared and added again under the same keys.</summary>
internal sealed partial class UIRenameRefillController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } =
    [
        new TreeNode { Id = "a", Title = "New note" },
        new TreeNode { Id = "b", Title = "Other" }
    ];

    [UICommand]
    internal void RenameNode(string id)
    {
        // The renamed node as stored, trimmed; the rest as they were.
        List<TreeNode> stored = [.. Nodes.Select(node => new TreeNode { Id = node.Id, Title = node.Id == id ? node.Title?.Key.Trim() : node.Title })];

        Nodes.Clear();

        foreach (TreeNode node in stored)
            Nodes.Add(node);
    }
}

internal sealed class UIRenameRefillView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.rename-refill";

    protected override IVisualComponent CreateContent()
        => new TreeComponent("notes")
            .BindItems(nameof(UIRenameRefillController.Nodes))
            .SetRenamable(true)
            .OnItemRenameWithItemKey(nameof(UIRenameRefillController.RenameNode));
}

/// <summary>
/// The change set a runtime sends for a rename whose command reads the tree again (#251): the reset and the rows whole, the
/// renamed one with its new title, and no value of its own — the title the write queued for the row is withdrawn with the reset, so
/// the page has only the refill's item to draw the new name from.
/// </summary>
public sealed class UIHostRenameRefillTests
{
    [Fact]
    public async Task ARenameThatReadsTheTreeAgainSendsTheRowsWholeAndNoTitleOfTheirOwn()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UIRenameRefillView, UIRenameRefillController>("/rename-refill"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/rename-refill", "tab-1");
        UIRenameRefillController controller = Assert.IsType<UIRenameRefillController>(resolution.Runtime!.Controller);
        UIComponentId tree = resolution.CompiledView.Graph.GetRequiredComponentId("notes");
        UIComponentId node = resolution.CompiledView.Graph.GetRequiredSlot(tree, UIComponentSlotKind.TemplateVariant, TemplateNames.Node).RootComponentId;

        _ = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(node, TreeNodeComponent.RenamedTitleProperty, ["a"]), Value = "Second " }] },
            TestContext.Current.CancellationToken
        );
        controller.RenameNode("a");

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        List<ServerCollectionChangeUIUpdate> rows = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(update => update.Component.Id.Equals(tree))];

        // An insert per Add, which the web's outgoing set merges into one; the page reads either as one refill.
        Assert.Equal(CollectionUpdateAction.Reset, rows[0].Action);
        Assert.All(rows.Skip(1), static update => Assert.Equal(CollectionUpdateAction.Insert, update.Action));
        Assert.Equal("Second", Assert.IsType<TreeNode>(Assert.Single(rows.SelectMany(static update => update.Items), static item => item.Key == "a").Item).Title?.Key);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => update.Address.Component.DynamicParameters is ["a"]);
    }
}
