using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A row wears exactly one template variant's key: a nested collection inside a variant it does not wear has no
/// host on the page, so <c>IsStampedFor</c> drops the update rather than addressing a component that was never rendered.
/// </summary>
public sealed class UIIsStampedForTests
{
    [Fact]
    public async Task NestedCollectionUpdateIsSuppressedForAnUnwornTemplateVariant()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem item = new("row-1", "a");

        item.AItems.Add(new UITestItem("child-a", "Child A"));
        item.BItems.Add(new UITestItem("child-b", "Child B"));

        controller.VariantItems.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // The row wears variant "a": a change to "b"'s own nested collection has no host on the page.
        item.BItems.Add(new UITestItem("child-b-2", "Child B 2"));

        ServerChangeSet suppressed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Empty(suppressed.Updates);

        // The worn variant's own collection still updates normally.
        item.AItems.Add(new UITestItem("child-a-2", "Child A 2"));

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate update = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());
        Assert.Equal(CollectionUpdateAction.Insert, update.Action);
    }

    /// <summary>
    /// A row whose key property names another variant in place is drawn again in that variant's template, and the list nested in it
    /// gets the row's items as a freshly inserted row's does — it drew empty before.
    /// </summary>
    [Fact]
    public async Task ARowThatChangesItsVariantInPlaceGetsTheNewVariantsNestedCollection()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem item = new("row-1", "a");

        item.AItems.Add(new UITestItem("child-a", "Child A"));
        item.BItems.Add(new UITestItem("child-b", "Child B"));
        item.BItems.Add(new UITestItem("child-b-2", "Child B 2"));
        controller.VariantItems.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        item.Title = "b";

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] updates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        ServerCollectionChangeUIUpdate replace = Assert.Single(updates, static u => u.Action == CollectionUpdateAction.Replace);
        ServerCollectionChangeUIUpdate insert = Assert.Single(updates, static u => u.Action == CollectionUpdateAction.Insert);

        Assert.Empty(replace.Component.DynamicParameters);
        Assert.Equal(["row-1"], insert.Component.DynamicParameters);
        Assert.Equal(["child-b", "child-b-2"], insert.Items.Select(static change => change.Key));

        // The row is drawn first, then its list is filled: the host the insert addresses is the one the replace draws.
        Assert.True(Array.IndexOf(sent.Updates, replace) < Array.IndexOf(sent.Updates, insert));
    }

    /// <summary>
    /// A row's context menu is a collection the new variant binds as much as a nested list is: a row that changes its variant in
    /// place gets the menu's entries, and the unworn variant's menu gets nothing.
    /// </summary>
    [Fact]
    public async Task ARowThatChangesItsVariantInPlaceGetsTheNewVariantsContextMenu()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-menu-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem item = new("row-1", "a");

        item.Menu.Add(new MenuItem { Id = "pin", Title = "Pin" });
        controller.VariantItems.Add(item);

        ServerChangeSet first = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate firstMenu = Assert.Single(first.Updates.OfType<ServerCollectionChangeUIUpdate>(), static u => u.Action == CollectionUpdateAction.Insert && u.Component.DynamicParameters.Length == 1);

        Assert.Equal(["pin"], firstMenu.Items.Select(static change => change.Key));

        item.Title = "b";

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] updates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];
        ServerCollectionChangeUIUpdate replace = Assert.Single(updates, static u => u.Action == CollectionUpdateAction.Replace);
        ServerCollectionChangeUIUpdate[] menu = [.. updates.Where(static u => u.Component.DynamicParameters.Length == 1)];

        // Every menu update goes to the variant the row now wears, after the row is drawn, and leaves it holding the row's entries.
        Assert.NotEmpty(menu);
        Assert.All(menu, u => Assert.Equal(menu[0].Component.Id, u.Component.Id));
        Assert.NotEqual(firstMenu.Component.Id, menu[0].Component.Id);
        Assert.All(menu, u => Assert.True(Array.IndexOf(sent.Updates, replace) < Array.IndexOf(sent.Updates, u)));
        Assert.Equal(["pin"], Replay(menu));
        AssertSentOnceToTheWornVariant(resolution, updates, "menu-a");
    }

    /// <summary>
    /// The same in a windowed host, whose rows are its source's window rather than a collection of the controller's own, with the
    /// menu changed in the same command as the variant (#54): the page ends up holding the new entries.
    /// </summary>
    [Fact]
    public async Task AWindowsRowThatChangesItsVariantInPlaceGetsTheNewVariantsContextMenu()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-feed", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);
        UITestFeedItem item = new("m1", "day-1");

        item.Menu.Add(new MenuItem { Id = "pin", Title = "Pin" });
        controller.Feed.All.Add(item);

        _ = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new NE.Standard.UI.Shell.Data.UIItemWindowClientRequest
            {
                ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("runtime-feed"),
                Anchor = NE.Standard.UI.Abstractions.Data.UIItemAnchor.Start,
                Count = 10
            },
            TestContext.Current.CancellationToken
        );

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        testHost.Updates.Clear();

        // In a command, as an application turns a message: what it sends the page is what the page draws.
        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.FlipFeedItem)).Id, DynamicParameters = [] },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());

        ServerUIUpdate[] sent = testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates;
        ServerCollectionChangeUIUpdate[] updates = [.. sent.OfType<ServerCollectionChangeUIUpdate>()];
        ServerCollectionChangeUIUpdate replace = Assert.Single(updates, static u => u.Action == CollectionUpdateAction.Replace);
        ServerCollectionChangeUIUpdate[] menu = [.. updates.Where(u => u.Component.Id == resolution.CompiledView.Graph.GetRequiredComponentId("feed-menu-b"))];

        Assert.DoesNotContain(updates, u => u.Component.Id == resolution.CompiledView.Graph.GetRequiredComponentId("feed-menu-a"));
        Assert.All(menu, u => Assert.True(Array.IndexOf(sent, replace) < Array.IndexOf(sent, u)));
        Assert.Equal(["unpin"], Replay(menu));
        AssertSentOnceToTheWornVariant(resolution, updates, "feed-menu-a");
    }

    /// <summary>
    /// Each collection reaches the page once, and nothing is addressed to a component inside the variant the row no longer wears — the
    /// submenus of the old menu's entries included.
    /// </summary>
    private static void AssertSentOnceToTheWornVariant(RuntimeResolution resolution, ServerCollectionChangeUIUpdate[] updates, string unwornMenu)
    {
        UIComponentId unworn = resolution.CompiledView.Graph.GetRequiredComponentId(unwornMenu);

        foreach (ServerCollectionChangeUIUpdate update in updates)
        {
            for (UIComponentId? id = update.Component.Id; id is UIComponentId current; id = resolution.CompiledView.Graph.GetRequired(current).ParentId)
                Assert.NotEqual(unworn, current);
        }

        Assert.All(
            updates.GroupBy(static u => $"{u.Action} {u.Component.Id} {string.Join(",", u.Component.DynamicParameters)}"),
            static sent => Assert.Single(sent)
        );
    }

    // The keys a client's host holds after the updates, applied in order.
    private static string[] Replay(ServerCollectionChangeUIUpdate[] updates)
    {
        List<string> keys = [];

        foreach (ServerCollectionChangeUIUpdate update in updates)
        {
            if (update.Action == CollectionUpdateAction.Reset)
                keys.Clear();

            foreach (ServerCollectionItemChange change in update.Items)
            {
                if (update.Action == CollectionUpdateAction.Insert)
                    keys.Insert(Math.Min(change.Index ?? keys.Count, keys.Count), change.Key!);
                else if (update.Action == CollectionUpdateAction.Remove)
                    _ = keys.Remove(change.Key!);
            }
        }

        return [.. keys];
    }

    /// <summary>
    /// A composite's typed slot is worn by the item's own kind, not by the host's template key: a plain node holds the default
    /// node's menu and its entries, a folder the folder variant's, and neither holds the other's.
    /// </summary>
    [Fact]
    public async Task NestedCollectionInsideACompositeSlotIsStampedByTheItemsKind()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-composite-slot-collection", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestActionNode plain = new() { Id = "plain", Title = "Plain" };
        UITestActionNode folder = new() { Id = "folder", Title = "Folder", Kind = "folder" };

        plain.Actions.Add(new MenuItem { Id = "deploy", Title = "Deploy" });
        plain.Actions.Add(new MenuItem { Id = "pause", Title = "Pause" });
        folder.Actions.Add(new MenuItem { Id = "delete", Title = "Delete" });
        controller.Nodes.Add(plain);
        controller.Nodes.Add(folder);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate[] inserts = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(static u => u.Action == CollectionUpdateAction.Insert && u.Component.DynamicParameters.Length == 1)];

        // One menu per node — the one its kind wears — with the node's own entries in it.
        ServerCollectionChangeUIUpdate plainMenu = Assert.Single(inserts, static u => Equals(u.Component.DynamicParameters[0], "plain"));
        ServerCollectionChangeUIUpdate folderMenu = Assert.Single(inserts, static u => Equals(u.Component.DynamicParameters[0], "folder"));

        Assert.Equal(2, plainMenu.Items.Length);
        _ = Assert.Single(folderMenu.Items);
        Assert.NotEqual(plainMenu.Component.Id, folderMenu.Component.Id);
    }

    /// <summary>
    /// A table's column is a slot every row wears: a list in a cell, bound to the row's own collection, gets that row's items as
    /// a list in an items view's row does — it drew its empty state before.
    /// </summary>
    [Fact]
    public async Task NestedCollectionInsideATableCellIsStampedForEveryRow()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-table-cell-collection", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem first = new("row-1", "First");
        UITestVariantItem second = new("row-2", "Second");

        first.AItems.Add(new UITestItem("a", "A"));
        first.AItems.Add(new UITestItem("b", "B"));
        second.AItems.Add(new UITestItem("c", "C"));
        controller.VariantItems.Add(first);
        controller.VariantItems.Add(second);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate[] inserts = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(static u => u.Action == CollectionUpdateAction.Insert && u.Component.DynamicParameters.Length == 1)];

        Assert.Equal(2, Assert.Single(inserts, static u => Equals(u.Component.DynamicParameters[0], "row-1")).Items.Length);
        _ = Assert.Single(Assert.Single(inserts, static u => Equals(u.Component.DynamicParameters[0], "row-2")).Items);

        // A later change to one row's collection reaches its cell too.
        second.AItems.Add(new UITestItem("d", "D"));

        ServerChangeSet later = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate update = Assert.Single(later.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Insert, update.Action);
        Assert.Equal("row-2", update.Component.DynamicParameters[0]);
    }
}
