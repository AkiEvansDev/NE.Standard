using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>An attach replays a bound collection as a <c>Reset</c> followed by an <c>Insert</c> of its items.</summary>
public sealed class UIInitialCollectionChangesTests
{
    [Fact]
    public async Task InitialCollectionChangesShouldResetThenInsert()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Items.Add(new UITestItem("item-1", "Item 1"));
        controller.Items.Add(new UITestItem("item-2", "Item 2"));

        IReadOnlyList<ServerCollectionChangeUIUpdate> changes = await resolution.Runtime!.BuildInitialCollectionChangesAsync(TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate reset = Assert.Single(changes, change => change.Action == CollectionUpdateAction.Reset);
        Assert.Empty(reset.Items);

        ServerCollectionChangeUIUpdate insert = Assert.Single(changes, change => change.Action == CollectionUpdateAction.Insert);
        Assert.Equal(["item-1", "item-2"], insert.Items.Select(item => item.Key));

        Assert.True(changes.ToList().IndexOf(reset) < changes.ToList().IndexOf(insert));
    }

    [Fact]
    public async Task InitialCollectionChangesAreIdempotent()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Items.Add(new UITestItem("item-1", "Item 1"));
        controller.Items.Add(new UITestItem("item-2", "Item 2"));

        IReadOnlyList<ServerCollectionChangeUIUpdate> first = await resolution.Runtime!.BuildInitialCollectionChangesAsync(TestContext.Current.CancellationToken);

        IReadOnlyList<ServerCollectionChangeUIUpdate> second = await resolution.Runtime!.BuildInitialCollectionChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(Describe(first), Describe(second));
    }

    private static string Describe(IReadOnlyList<ServerCollectionChangeUIUpdate> changes)
        => string.Join(
            "|",
            changes.Select(change =>
                $"{change.Action}:{change.Component.Id}:[{string.Join(",", change.Items.Select(item => $"{item.Index}-{item.Key}-{(item.Item as UITestItem)?.Title}"))}]"
            )
        );
}
