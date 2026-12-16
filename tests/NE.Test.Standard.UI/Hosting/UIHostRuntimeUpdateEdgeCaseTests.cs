using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeUpdateEdgeCaseTests
{
    [Fact]
    public async Task RuntimeShouldReturnRemoveAfterItemValueChangeWithoutStaleValueUpdate()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("item-1", "Initial"));
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items[0].Title = "Changed";
        controller.Items.RemoveAt(0);

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate remove = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>()
        );

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);

        ServerCollectionItemChange item = Assert.Single(remove.Items);

        Assert.Equal(0, item.Index);
        Assert.Equal("item-1", item.Key);
        Assert.Null(item.OldKey);

        Assert.DoesNotContain(
            changes.Updates.OfType<ServerValueUIUpdate>(),
            update => update.Address.Component.DynamicParameters.Contains("item-1")
        );
    }

    [Fact]
    public async Task RuntimeShouldReturnMoveWithKeyAndIndexes()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange(
        [
            new UITestItem("item-1", "One"),
            new UITestItem("item-2", "Two"),
            new UITestItem("item-3", "Three")
        ]);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items.Move(0, 2);

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate move = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>()
        );

        Assert.Equal(CollectionUpdateAction.Move, move.Action);

        ServerCollectionMoveChange item = Assert.Single(move.Moves);

        Assert.Equal(0, item.OldIndex);
        Assert.Equal(2, item.NewIndex);
        Assert.Equal("item-1", item.Key);
    }

    [Fact]
    public async Task RuntimeShouldReturnMultiItemInsertWithKeysAndItems()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem first = new("item-1", "One");
        UITestItem second = new("item-2", "Two");

        controller.Items.AddRange([first, second]);

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate insert = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>()
        );

        Assert.Equal(CollectionUpdateAction.Insert, insert.Action);
        Assert.Equal(2, insert.Items.Length);

        Assert.Equal(0, insert.Items[0].Index);
        Assert.Equal("item-1", insert.Items[0].Key);
        Assert.Same(first, insert.Items[0].Item);

        Assert.Equal(1, insert.Items[1].Index);
        Assert.Equal("item-2", insert.Items[1].Key);
        Assert.Same(second, insert.Items[1].Item);
    }

    [Fact]
    public async Task RuntimeShouldReturnMultiItemRemoveWithKeys()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange(
        [
            new UITestItem("item-1", "One"),
            new UITestItem("item-2", "Two"),
            new UITestItem("item-3", "Three")
        ]);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items.RemoveRange(0, 2);

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate remove = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>()
        );

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal(2, remove.Items.Length);

        Assert.Equal(0, remove.Items[0].Index);
        Assert.Equal("item-1", remove.Items[0].Key);
        Assert.Null(remove.Items[0].OldKey);

        Assert.Equal(1, remove.Items[1].Index);
        Assert.Equal("item-2", remove.Items[1].Key);
        Assert.Null(remove.Items[1].OldKey);
    }

    [Fact]
    public async Task RuntimeShouldReturnReplaceWithSameKey()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("item-1", "Old"));
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestItem replacement = new("item-1", "New");

        controller.Items[0] = replacement;

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate replace = Assert.Single(
            changes.Updates.OfType<ServerCollectionChangeUIUpdate>()
        );

        Assert.Equal(CollectionUpdateAction.Replace, replace.Action);

        ServerCollectionItemChange item = Assert.Single(replace.Items);

        Assert.Equal("item-1", item.Key);
        Assert.Equal("item-1", item.OldKey);
        Assert.Same(replacement, item.Item);
    }
}
