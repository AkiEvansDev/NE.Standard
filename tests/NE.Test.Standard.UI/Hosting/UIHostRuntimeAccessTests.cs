using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeAccessTests
{
    [Fact]
    public async Task InvokeAsyncShouldApplyActionAndKeepChangesPendingUntilFlush()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        await resolution.Runtime!.InvokeAsync(() => controller.Title = "FromInvoke", TestContext.Current.CancellationToken);

        Assert.Equal("FromInvoke", controller.Title);
        Assert.Empty(testHost.Updates.Changes);
        Assert.Empty(testHost.Updates.CommandResults);

        ServerChangeSet flushChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestHostFactory.AssertContainsValueUpdate(flushChanges, "FromInvoke");
    }

    [Fact]
    public async Task RequestFullResyncShouldCollapsePendingChangesIntoFullResync()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Title = "Changed";

        resolution.Runtime!.RequestFullResync();

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerUIUpdate update = Assert.Single(changes.Updates);

        _ = Assert.IsType<ServerFullResyncUIUpdate>(update);
    }

    /// <summary>An action already holds the state lock, so a call back in from it is refused at once rather than waiting on itself.</summary>
    [Fact]
    public async Task AnInvokeAsyncFromInsideAnInvokeAsyncActionIsRefused()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        IUIRuntime runtime = resolution.Runtime!;

        Task outer = runtime.InvokeAsync(async cancellationToken => await runtime.InvokeAsync(() => controller.Title = "Nested", cancellationToken).ConfigureAwait(false), TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => outer.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.NotEqual("Nested", controller.Title);

        // The lock went with the failed action: the runtime takes the next call.
        await runtime.InvokeAsync(() => controller.Title = "After", TestContext.Current.CancellationToken);
        Assert.Equal("After", controller.Title);
    }

    /// <summary>
    /// An action calling into another runtime is refused at once, the other runtime's action left untouched: that work is posted. A call
    /// back in through the other — A to B to A — is refused at the same step, before it could wait on itself.
    /// </summary>
    [Fact]
    public async Task AnInvokeAsyncIntoAnotherRuntimeFromInsideAnActionIsRefused()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        UIHostRuntimeScenarioController other = UITestHostFactory.GetScenarioController(second);
        IUIRuntime a = first.Runtime!;
        IUIRuntime b = second.Runtime!;

        Task outer = a.InvokeAsync(cancellationToken => b.InvokeAsync(() => other.Title = "Nested", cancellationToken), TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => outer.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.NotEqual("Nested", other.Title);

        await b.InvokeAsync(() => other.Title = "After", TestContext.Current.CancellationToken);
        Assert.Equal("After", other.Title);
    }

    /// <summary>
    /// Two actions, each on its own flow and runtime, calling into the other's: each is refused rather than both waiting for good.
    /// </summary>
    [Fact]
    public async Task ActionsCallingIntoEachOthersRuntimesAreRefusedRatherThanDeadlocked()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        TaskCompletionSource bothHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int[] held = [0];

        // Each on a flow of its own: the second call starts from the test's, which the first one's action never marked.
        Task onA = CrossAsync(first, second, bothHeld, held);
        Task onB = CrossAsync(second, first, bothHeld, held);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => onA.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => onB.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    /// <summary>An action on <paramref name="own"/>'s runtime that, once both are held, calls into <paramref name="target"/>'s.</summary>
    private static Task CrossAsync(RuntimeResolution own, RuntimeResolution target, TaskCompletionSource bothHeld, int[] held)
        => own.Runtime!.InvokeAsync(async cancellationToken =>
        {
            if (Interlocked.Increment(ref held[0]) == 2)
                bothHeld.SetResult();

            await bothHeld.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            await target.Runtime!.InvokeAsync(static () => { }, cancellationToken).ConfigureAwait(false);
        }, TestContext.Current.CancellationToken);

    /// <summary>
    /// What waits for a runtime's state lock — an explicit flush, a value write, a window read, an effect pushed — is refused from inside
    /// an action, which holds that lock until it returns, whether called through the host or on the runtime itself.
    /// </summary>
    [Fact]
    public async Task CallsThatWaitForTheStateLockAreRefusedFromInsideAnAction()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        UIHandle handle = resolution.Handle;
        UIItemWindowClientRequest window = new() { ComponentId = new UIComponentId(1), Anchor = UIItemAnchor.Start, Count = 1 };

        Func<CancellationToken, Task>[] calls =
        [
            cancellationToken => testHost.Host.FlushAsync(handle, cancellationToken),
            cancellationToken => testHost.Host.ProcessChangeSetAsync(handle, new ClientChangeSet { Updates = [] }, cancellationToken),
            cancellationToken => testHost.Host.RequestItemWindowAsync(handle, window, cancellationToken),
            cancellationToken => resolution.Runtime!.ProcessChangeSetFromUIAsync(handle, new ClientChangeSet { Updates = [] }, cancellationToken),
            cancellationToken => resolution.Runtime!.RequestItemWindowAsync(window, cancellationToken),
            cancellationToken => controller.Context.SendEffectsAsync([new FocusEffect("runtime-search-input")], cancellationToken)
        ];

        foreach (Func<CancellationToken, Task> call in calls)
        {
            Task outer = resolution.Runtime!.InvokeAsync(call, TestContext.Current.CancellationToken);

            InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() => outer.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

            Assert.Contains("inside an InvokeAsync action", refused.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task InvokeAsyncShouldRejectAfterStop()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        await resolution.Runtime!.StopAsync(TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolution.Runtime.InvokeAsync(
                () => controller.Title = "AfterStop",
                TestContext.Current.CancellationToken
            ));
    }

    [Fact]
    public async Task AsyncInvokeAsyncShouldApplyActionAndFlushChangesLater()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        await resolution.Runtime!.InvokeAsync(
            async cancellationToken =>
            {
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();

                controller.Title = "FromAsyncInvoke";
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("FromAsyncInvoke", controller.Title);

        ServerChangeSet flushChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestHostFactory.AssertContainsValueUpdate(flushChanges, "FromAsyncInvoke");
    }
}
