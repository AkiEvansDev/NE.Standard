using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A row's nested list is sent whole as the round left it when the row is drawn (inserted, or drawn again in another variant), so
/// what the same round did to that list afterwards is in it already and is not sent again (#93).
/// </summary>
public sealed class UIRoundNestedCollectionTests
{
    [Fact]
    public async Task ARowInsertedAndThenFilledInOneRoundSendsItsNestedItemsOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem row = new("new", "a");

        controller.VariantItems.Insert(0, row);
        row.AItems.Add(new UITestItem("0", "1 AP"));
        row.AItems.Add(new UITestItem("1", "cd 2"));

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(["0", "1"], Replay(NestedUpdates(sent, "new")));
    }

    [Fact]
    public async Task ARowInsertedFilledAndTrimmedInOneRoundSendsWhatItEndsWith()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem row = new("new", "a");

        controller.VariantItems.Add(row);
        row.AItems.Add(new UITestItem("0", "Zero"));
        row.AItems.Add(new UITestItem("1", "One"));
        row.AItems.Add(new UITestItem("2", "Two"));
        row.AItems.RemoveAt(0);
        row.AItems.Move(1, 0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(["2", "1"], Replay(NestedUpdates(sent, "new")));
    }

    [Fact]
    public async Task ARowFilledBeforeItIsInsertedSendsItsNestedItemsOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem row = new("new", "a");

        row.AItems.Add(new UITestItem("0", "1 AP"));
        controller.VariantItems.Add(row);
        row.AItems.Add(new UITestItem("1", "cd 2"));

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(["0", "1"], Replay(NestedUpdates(sent, "new")));
    }

    [Fact]
    public async Task ARowDrawnInAnotherVariantAndThenFilledInOneRoundSendsItsNestedItemsOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem row = new("row-1", "a");

        row.BItems.Add(new UITestItem("b0", "B0"));
        controller.VariantItems.Add(row);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Title = "b";
        row.BItems.Add(new UITestItem("b1", "B1"));

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(["b0", "b1"], Replay(NestedUpdates(sent, "row-1")));
    }

    [Fact]
    public async Task ALaterRoundStillSendsItsOwnChangesToTheNestedList()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        UITestVariantItem row = new("new", "a");

        controller.VariantItems.Add(row);
        row.AItems.Add(new UITestItem("0", "Zero"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.AItems.Add(new UITestItem("1", "One"));

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate insert = Assert.Single(NestedUpdates(sent, "new"));

        Assert.Equal(CollectionUpdateAction.Insert, insert.Action);
        Assert.Equal("1", Assert.Single(insert.Items).Key);
    }

    private static ServerCollectionChangeUIUpdate[] NestedUpdates(ServerChangeSet sent, string row)
        => [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(update => update.Component.DynamicParameters is [string key] && key == row)];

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

            foreach (ServerCollectionMoveChange move in update.Moves)
            {
                _ = keys.Remove(move.Key!);
                keys.Insert(Math.Min(move.NewIndex ?? keys.Count, keys.Count), move.Key!);
            }
        }

        return [.. keys];
    }
}
