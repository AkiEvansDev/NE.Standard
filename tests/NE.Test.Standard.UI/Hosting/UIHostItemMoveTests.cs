using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A row dropped at another place raises its host's move with the row's key and the index it takes, read after the keys that address
/// the row however deep it stands, and the controller's Move reaches the page as one change.
/// </summary>
public sealed class UIHostItemMoveTests
{
    [Fact]
    public async Task AnEventValueIsCompiledAsTheKeyRightAfterTheRowsOwn()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");

        Assert.Equal(1, IndexArgument(resolution, nameof(UIHostRuntimeScenarioController.MoveVariantItem)).Value);
        Assert.Equal(2, IndexArgument(resolution, nameof(UIHostRuntimeScenarioController.MoveChild)).Value);
        Assert.Equal(1, IndexArgument(resolution, nameof(UIHostRuntimeScenarioController.MoveItem)).Value);
        Assert.Equal(1, IndexArgument(resolution, nameof(UIHostRuntimeScenarioController.MoveItemNamedFirst)).Value);
    }

    private static CompiledUIActionArgument IndexArgument(RuntimeResolution resolution, string command)
    {
        CompiledUIActionArgument index = Assert.Single(UITestHostFactory.GetEvent(resolution.CompiledView, command).Arguments, static argument => argument.Name == "index");

        Assert.Equal(CompiledUIActionArgumentKind.EventKey, index.Kind);

        return index;
    }

    [Fact]
    public async Task ARowsMoveTakesItsKeyAndTheIndexTheDropGave()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.VariantItems.Add(new UITestVariantItem("row-1", "First"));
        controller.VariantItems.Add(new UITestVariantItem("row-2", "Second"));
        controller.VariantItems.Add(new UITestVariantItem("row-3", "Third"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // As the hub hands a number over: a long.
        UICommandExecutionResult result = await Move(testHost, resolution, nameof(UIHostRuntimeScenarioController.MoveVariantItem), "row-3", 0L);

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(["row-3", "row-1", "row-2"], controller.VariantItems.Select(static item => item.Id));
        Assert.Contains(testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Move);
    }

    [Fact]
    public async Task ARowOfANestedListMovesInItsOwnRowsCollection()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        UITestVariantItem row = new("row-1", "First");

        row.AItems.Add(new UITestItem("a", "A"));
        row.AItems.Add(new UITestItem("b", "B"));
        row.AItems.Add(new UITestItem("c", "C"));
        controller.VariantItems.Add(row);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UICommandExecutionResult result = await Move(testHost, resolution, nameof(UIHostRuntimeScenarioController.MoveChild), "row-1", "a", 2L);

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(["b", "c", "a"], row.AItems.Select(static item => item.Id));
    }

    [Fact]
    public async Task ATablesRowMovesByTheSameEvent()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("one", "One"));
        controller.Items.Add(new UITestItem("two", "Two"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UICommandExecutionResult result = await Move(testHost, resolution, nameof(UIHostRuntimeScenarioController.MoveItem), "one", 1L);

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(["two", "one"], controller.Items.Select(static item => item.Id));
    }

    [Fact]
    public async Task AMoveRegisteredBeforeTheTemplateStillReachesTheController()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-move", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("one", "One"));
        controller.Items.Add(new UITestItem("two", "Two"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UICommandExecutionResult result = await Move(testHost, resolution, nameof(UIHostRuntimeScenarioController.MoveItemNamedFirst), "one", 1L);

        Assert.True(result.Command.Success, controller.LastRuntimeException?.ToString());
        Assert.Equal(["two", "one"], controller.Items.Select(static item => item.Id));
    }

    private static Task<UICommandExecutionResult> Move(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id,
                DynamicParameters = dynamicParameters
            },
            TestContext.Current.CancellationToken
        );
}
