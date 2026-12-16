using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A row withdrawn from a host holding more queued updates than its list whole would cost sends the list whole instead — a reset and
/// its rows, read once — and the round's later changes to it are not read again; a host holding few, or fewer than its rows, goes a row
/// at a time, as ever.
/// </summary>
public sealed class UICrowdedHostTests
{
    [Fact]
    public async Task RowsRemovedFromAHostCrowdedWithUpdatesSendItsListWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.Items)
            item.Title += " changed";

        for (var i = 0; i < 100; i++)
            controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] lists = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], lists.Select(static update => update.Action));
        Assert.Equal(500, lists[1].Items.Length);
        Assert.Equal("item-100", lists[1].Items[0].Key);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => update.Address.Component.DynamicParameters.Length > 0);
    }

    /// <summary>
    /// A long list hundreds of whose rows changed still goes a row at a time: its list whole would cost more than what is queued for it,
    /// and draw every row anew under the reader.
    /// </summary>
    [Fact]
    public async Task ARowRemovedFromALongListHoldingFewerUpdatesThanRowsGoesAsARemove()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 2000).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.Items.Take(600))
            item.Title += " changed";

        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        UITestHostFactory.AssertContainsValueUpdate(sent, "Item 599 changed");
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "Item 0 changed"));
    }

    [Fact]
    public async Task ARowRemovedFromAHostHoldingFewUpdatesGoesAsARemove()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 10).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items[0].Title = "Gone soon";
        controller.Items[1].Title = "Stays";
        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "Gone soon"));
        UITestHostFactory.AssertContainsValueUpdate(sent, "Stays");
    }

    [Fact]
    public async Task AnItemAddedAndRemovedInOneRoundKeepsItsCapturedItemOnInsert()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem transient = new("transient-1", "Transient");
        controller.Items.Add(transient);
        _ = controller.Items.Remove("transient-1");

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] lists = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.All(lists.Where(static u => u.Action == CollectionUpdateAction.Insert).SelectMany(static u => u.Items), static change => Assert.NotNull(change.Item));
    }
}
