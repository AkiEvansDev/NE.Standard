using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeConnectionTests
{
    [Fact]
    public async Task ReattachPerWindowRuntimeShouldUpdateHandleClientTabAndConnection()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Equal(second.Handle, second.Runtime.Handle);
        Assert.Equal("tab-1", second.Runtime.Handle.Instance.WindowId);
        Assert.NotEqual(first.Handle.Instance.Id, second.Handle.Instance.Id);
    }

    [Fact]
    public async Task ReattachPerWindowRuntimeShouldFlushUsingLatestHandle()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);

        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.Same(first.Runtime, second.Runtime);

        testHost.Updates.Clear();

        UITestController controller = Assert.IsType<UITestController>(second.Runtime!.Controller);

        controller.Title = "AfterReconnect";

        Assert.True(await ((IUIRuntimeConnectionUpdater)second.Runtime).FlushToDispatcherAsync(TestContext.Current.CancellationToken));

        (UIHandle handle, ServerChangeSet changes) = await testHost.Updates.WaitForChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(second.Handle, handle);
        Assert.Contains(changes.Updates.OfType<ServerValueUIUpdate>(), update => Equals(update.Value, "AfterReconnect"));
    }

    [Fact]
    public async Task ReattachPerWindowRuntimeShouldRefreshContextServices()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);
        Assert.Same(first.Runtime, second.Runtime);

        CompiledUIEvent command = second.CompiledView.Events.All.Single(e => e.Command == nameof(UITestController.ShowDialog));

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            second.Handle,
            new UICommandRequest
            {
                EventId = command.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);

        (UIHandle handle, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(second.Handle, handle);
        Assert.Equal("test-dialog", Assert.IsType<OpenDialogEffect>(Assert.Single(pushed.Command.Effects)).DialogKey);
    }

    [Fact]
    public async Task ReattachPerWindowRuntimeShouldKeepSameContextServiceProvider()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);

        UITestController controller = Assert.IsType<UITestController>(first.Runtime.Controller);
        IServiceProvider services = controller.Context.Services;

        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Same(services, controller.Context.Services);
        // The runtime's own scope, not the root: a controller's scoped dependencies belong to its page.
        Assert.NotSame(testHost.Services, controller.Context.Services);
    }

    /// <summary>
    /// A connection that closed while its attach was under way can have its disconnect handled before the attach reaches the
    /// store; the attach must not then leave that dead connection holding the runtime for good.
    /// </summary>
    [Fact]
    public async Task AttachWhoseConnectionClosedFirstLeavesNoConnectionBehind()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.True(testHost.Host.DetachRuntime(first.Handle.Instance.Id));

        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        // The reconnecting connection's disconnect, handled while its attach had not reached the store yet.
        Assert.False(testHost.Host.DetachRuntime("connection-2"));

        UIViewResolution view = first.ViewResolution;
        UIInstance instance = new()
        {
            Id = "connection-2",
            WindowId = "tab-1",
            Navigation = view.Navigation
        };

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => testHost.Host.AttachRuntimeAsync(view, instance, aborted.Token));

        Assert.Equal(0, testHost.Host.RuntimeStore.AttachedCount);
        Assert.Empty(first.Runtime.AttachedInstanceIds);
    }

    [Fact]
    public async Task AttachSameInstanceIdToAnotherKeyDetachesPreviousRuntime()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        Assert.NotNull(first.Runtime);
        Assert.True(first.Runtime.HasViewers);

        UIInstance movedInstance = new()
        {
            Id = first.Handle.Instance.Id,
            WindowId = "tab-2",
            Navigation = first.ViewResolution.Navigation
        };

        RuntimeResolution second = await testHost.Host.AttachRuntimeAsync(first.ViewResolution, movedInstance, TestContext.Current.CancellationToken);

        Assert.NotNull(second.Runtime);
        Assert.NotSame(first.Runtime, second.Runtime);
        Assert.Empty(first.Runtime.AttachedInstanceIds);
        Assert.False(first.Runtime.HasViewers);
        Assert.Contains(movedInstance.Id, second.Runtime.AttachedInstanceIds);
        Assert.True(second.Runtime.HasViewers);
    }
}
