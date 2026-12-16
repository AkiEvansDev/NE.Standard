using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeLifecycleTests
{
    [Fact]
    public async Task StartAsyncShouldRejectAfterStart()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution view = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime-twin"),
            UITestData.AuthenticatedSession("tab-1"),
            cancellationToken: TestContext.Current.CancellationToken
        );

        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, "tab-1", TestContext.Current.CancellationToken);

        Assert.NotNull(resolution.Runtime);
        Assert.True(resolution.Runtime.IsInitialized);
        Assert.True(resolution.Runtime.IsStarted);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolution.Runtime.StartAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task InitializeAsyncShouldRejectAfterStart()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);
        Assert.True(resolution.Runtime.IsStarted);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolution.Runtime.InitializeAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task StopAsyncShouldMarkRuntimeStopped()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);
        Assert.True(resolution.Runtime.IsStarted);
        Assert.False(resolution.Runtime.IsStopped);

        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(resolution.Runtime.IsStopped);
    }

    [Fact]
    public async Task StopAsyncShouldBeIdempotent()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);
        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(resolution.Runtime.IsStopped);
    }

    [Fact]
    public async Task FlushAsyncShouldRejectAfterStop()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task ProcessEventAsyncShouldRejectAfterStop()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UITestController.Click)
        );

        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            testHost.Host.ProcessEventAsync(
                resolution.Handle,
                new UICommandRequest
                {
                    EventId = compiledEvent.Id,
                    DynamicParameters = []
                },
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldRejectAfterStop()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        CompiledUIBinding inputBinding = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        await resolution.Runtime.StopAsync(TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            testHost.Host.ProcessChangeSetAsync(
                resolution.Handle,
                new ClientChangeSet
                {
                    Updates =
                    [
                        new ClientValueUIUpdate
                        {
                            Address = inputBinding.Address,
                            Value = "AfterStop"
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task DisposeAsyncShouldStopRuntime()
    {
        UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);
        Assert.True(resolution.Runtime.IsStarted);
        Assert.False(resolution.Runtime.IsStopped);

        await testHost.DisposeAsync();

        Assert.True(resolution.Runtime.IsStopped);
    }

    [Fact]
    public async Task DisposeShouldBeIdempotent()
    {
        UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        await testHost.DisposeAsync();
        await testHost.DisposeAsync();

        Assert.True(resolution.Runtime.IsStopped);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldPropagateCancellationWithoutRuntimeExceptionHandler()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime.Controller);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UITestController.CancelledCommand)
        );

        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            testHost.Host.ProcessEventAsync(
                resolution.Handle,
                new UICommandRequest
                {
                    EventId = compiledEvent.Id,
                    DynamicParameters = []
                },
                cancellation.Token
            )
        );

        Assert.False(controller.RuntimeExceptionHandled);
    }
}
