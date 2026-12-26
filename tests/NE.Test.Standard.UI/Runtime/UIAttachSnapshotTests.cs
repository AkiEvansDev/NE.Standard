using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A client that starts from an attach snapshot is sent each change once: what was queued before the snapshot is in it and is
/// never pushed to that client again, what comes after it is pushed; before the snapshot the client is sent nothing.
/// </summary>
public sealed class UIAttachSnapshotTests
{
    [Fact]
    public async Task AChangeQueuedBeforeTheSnapshotIsNotPushedAgain()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        UIViewResolution view = await testHost.Host.ResolveViewAsync(new UINavigationRequest { Route = "/runtime-deep-items" }, new UserSessionInitData { ConnectionId = "connection-1", ClientWindowId = "tab-1", Credential = "authenticated" }, cancellationToken: TestContext.Current.CancellationToken);
        UIInstance instance = new() { Id = "connection-1", WindowId = "tab-1", Navigation = view.Navigation, StartsFromSnapshot = true };
        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, instance, TestContext.Current.CancellationToken);
        IUIRuntime runtime = resolution.Runtime!;
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("before", "Before"));

        ServerChangeSet snapshot = await runtime.BuildAttachChangesAsync(instance.Id, [], since: null, TestContext.Current.CancellationToken);

        controller.Items.Add(new UITestItem("after", "After"));

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Contains("before", InsertedKeys(snapshot));
        Assert.Equal(["before", "after"], InsertedKeys(flushed));
        Assert.Equal(["after"], InsertedKeys(runtime.ChangesFor(instance.Id, flushed)));

        // An instance that never took a snapshot is sent the change set whole, as before.
        Assert.Same(flushed, runtime.ChangesFor("another-connection", flushed));
    }

    [Fact]
    public async Task AnInstanceWaitingForItsSnapshotIsSentNothing()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        UIViewResolution view = await testHost.Host.ResolveViewAsync(new UINavigationRequest { Route = "/runtime-deep-items" }, new UserSessionInitData { ConnectionId = "connection-1", ClientWindowId = "tab-1", Credential = "authenticated" }, cancellationToken: TestContext.Current.CancellationToken);
        UIInstance instance = new() { Id = "connection-1", WindowId = "tab-1", Navigation = view.Navigation, StartsFromSnapshot = true };
        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, instance, TestContext.Current.CancellationToken);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("early", "Early"));

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.NotEmpty(flushed.Updates);
        Assert.True(resolution.Runtime!.ChangesFor(instance.Id, flushed).IsEmpty);
    }

    private static string[] InsertedKeys(ServerChangeSet changes)
        => [.. changes.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(update => update.Action == CollectionUpdateAction.Insert).SelectMany(update => update.Items).Select(item => item.Key!)];
}
