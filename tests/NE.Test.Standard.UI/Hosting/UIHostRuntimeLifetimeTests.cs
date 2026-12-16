using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeLifetimeTests
{
    [Fact]
    public async Task PerWindowRuntimeShouldReuseSameRuntimeForSameSessionRouteAndTab()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Same(first.Runtime.Controller, second.Runtime.Controller);
        Assert.Equal(second.Handle, second.Runtime.Handle);
    }

    [Fact]
    public async Task PerWindowRuntimeShouldCreateDifferentRuntimeForDifferentTabs()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);

        Assert.NotSame(first.Runtime, second.Runtime);
        Assert.NotSame(first.Runtime.Controller, second.Runtime.Controller);
    }

    [Fact]
    public async Task PerPageRuntimeShouldSurviveAReloadOfTheSameAddress()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerPage)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);

        Assert.Same(first.Runtime, second.Runtime);
    }

    [Fact]
    public async Task PerPageRuntimeShouldEndWhenTheTabLeavesTheAddress()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerPage)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        RuntimeResolution returned = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(returned.Runtime);

        Assert.NotSame(first.Runtime, returned.Runtime);
    }

    /// <summary>A tab moving on while a command runs: the runtime it left is disposed when the command ends, not under it.</summary>
    [Fact]
    public async Task PerPageRuntimeLeftUnderARunningCommandIsDisposedWhenTheCommandEnds()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerPage)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        IUIRuntime runtime = Assert.IsAssignableFrom<IUIRuntime>(first.Runtime);
        UITestController controller = Assert.IsType<UITestController>(runtime.Controller);
        UICommandRequest work = new() { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UITestController.BackgroundWork)).Id };

        Task<UICommandExecutionResult> command = runtime.ProcessEventAsync(first.Handle, work, TestContext.Current.CancellationToken);
        await controller.BackgroundStarted.WaitAsync(TestContext.Current.CancellationToken);

        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        // Asked to go, it takes no new command, while the running one keeps it alive.
        _ = await Assert.ThrowsAsync<ObjectDisposedException>(() => runtime.ProcessEventAsync(first.Handle, work, TestContext.Current.CancellationToken));
        _ = await UITestHostFactory.FlushRuntimeAsync(runtime);

        controller.ReleaseBackground();
        UICommandExecutionResult result = await command.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);
        Assert.Equal("BackgroundDone", controller.Title);
        _ = await Assert.ThrowsAsync<ObjectDisposedException>(() => UITestHostFactory.FlushRuntimeAsync(runtime));
    }

    /// <summary>
    /// A call from outside while a command holds a runtime asked to go is refused as a new command is: it is not the command's own call
    /// back in, which the runtime stays for.
    /// </summary>
    [Fact]
    public async Task AnOutsideInvokeIsRefusedOnceTheRuntimeIsAskedToGoUnderARunningCommand()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerPage)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        IUIRuntime runtime = Assert.IsAssignableFrom<IUIRuntime>(first.Runtime);
        UITestController controller = Assert.IsType<UITestController>(runtime.Controller);
        UICommandRequest work = new() { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UITestController.BackgroundWork)).Id };

        Task<UICommandExecutionResult> command = runtime.ProcessEventAsync(first.Handle, work, TestContext.Current.CancellationToken);
        await controller.BackgroundStarted.WaitAsync(TestContext.Current.CancellationToken);

        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        _ = await Assert.ThrowsAsync<ObjectDisposedException>(() => runtime.InvokeAsync(() => controller.Title = "Outside", TestContext.Current.CancellationToken));

        controller.ReleaseBackground();
        _ = await command.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("BackgroundDone", controller.Title);
    }

    /// <summary>
    /// A background command already answered is the tab's stay on the page it left: going to another page cancels it, and the runtime
    /// is disposed once its run has ended, with nothing pushed.
    /// </summary>
    [Fact]
    public async Task PerPageRuntimeLeftUnderAnAnsweredBackgroundCommandIsDisposedWhenItsRunEnds()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerPage)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        IUIRuntime runtime = Assert.IsAssignableFrom<IUIRuntime>(first.Runtime);
        UITestController controller = Assert.IsType<UITestController>(runtime.Controller);
        UICommandRequest work = new() { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UITestController.BackgroundWork)).Id, RequestId = 1 };

        UICommandExecutionResult accepted = await runtime.ProcessEventAsync(first.Handle, work, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);

        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        // Disposed by the cancelled run on its way out: polled, since nothing is pushed the test could wait for.
        Exception? error = null;

        for (var attempt = 0; attempt < 100 && error is not ObjectDisposedException; attempt++)
        {
            error = await Record.ExceptionAsync(() => UITestHostFactory.FlushRuntimeAsync(runtime));

            if (error is not ObjectDisposedException)
                await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        _ = Assert.IsType<ObjectDisposedException>(error);
        Assert.NotEqual("BackgroundDone", controller.Title);
        Assert.DoesNotContain(testHost.Updates.CommandResults, static entry => entry.Result.RequestId == 1);
    }

    [Fact]
    public async Task PerWindowRuntimeShouldSurviveLeavingAndReturningToTheAddress()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        RuntimeResolution returned = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.Same(first.Runtime, returned.Runtime);
    }

    [Fact]
    public async Task DeclaredIdentityParameterShouldSeparateTwoAddressesOfOneRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "1")), "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "2")), "tab-1");
        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "1")), "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotSame(first.Runtime, second.Runtime);
        Assert.Same(first.Runtime, again.Runtime);
    }

    /// <summary>Each value is escaped before the values are joined: <c>?id=a,b</c> is one value, <c>?id=a&amp;id=b</c> two.</summary>
    [Fact]
    public async Task AnIdentityValueHoldingASeparatorIsNotTakenForTwoValues()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution joined = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "a,b")), "tab-1");
        RuntimeResolution repeated = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", (string[])["a", "b"])), "tab-1");
        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "a,b")), "tab-1");

        Assert.NotNull(joined.Runtime);
        Assert.NotSame(joined.Runtime, repeated.Runtime);
        Assert.Same(joined.Runtime, again.Runtime);
    }

    [Fact]
    public async Task UndeclaredParameterShouldNotSeparateTwoVisitsToOneAddress()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "1"), ("from", "mail")), "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-identity", ("id", "1"), ("from", "search")), "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.Same(first.Runtime, second.Runtime);
    }

    [Fact]
    public async Task PreparedRuntimeShouldBecomeTheTabsWhenItAttaches()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution prepared = await PrepareAsync(testHost, "/runtime", "page-1");

        Assert.NotNull(prepared.Runtime);
        Assert.True(testHost.Host.DetachRuntime(prepared.Handle));

        RuntimeResolution attached = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime"), "tab-1", "instance-1", "page-1");

        Assert.Same(prepared.Runtime, attached.Runtime);
    }

    [Fact]
    public async Task PreparedRuntimeShouldBeDiscardedWhenTheTabAlreadyHasOne()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution existing = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime"), "tab-1", "instance-1");

        RuntimeResolution prepared = await PrepareAsync(testHost, "/runtime", "page-2");

        Assert.NotNull(prepared.Runtime);
        Assert.True(testHost.Host.DetachRuntime(prepared.Handle));

        RuntimeResolution reloaded = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime"), "tab-1", "instance-2", "page-2");

        Assert.Same(existing.Runtime, reloaded.Runtime);
        Assert.NotSame(prepared.Runtime, reloaded.Runtime);
    }

    [Fact]
    public async Task DetachRuntimeShouldReturnTrueOnlyForAttachedRuntime()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));
        Assert.False(testHost.Host.DetachRuntime(resolution.Handle));
    }

    [Fact]
    public async Task DetachRuntimeShouldNotDisposeCachedPerWindowRuntime()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.True(testHost.Host.DetachRuntime(first.Handle));

        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(second.Runtime);
        Assert.Same(first.Runtime, second.Runtime);
        Assert.True(second.Runtime.IsStarted);
    }

    [Fact]
    public async Task DetachedPerWindowHandleShouldNotProcessEvents()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.True(testHost.Host.DetachRuntime(first.Handle));

        CompiledUIEvent compiledEvent = first.CompiledView.Events.All.Single(compiledEvent =>
            compiledEvent.Command == nameof(UITestController.Click)
        );

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            testHost.Host.ProcessEventAsync(
                first.Handle,
                new UICommandRequest
                {
                    EventId = compiledEvent.Id,
                    DynamicParameters = []
                },
                TestContext.Current.CancellationToken
            )
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            second.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
    }

    [Fact]
    public async Task PerClientRuntimeShouldBeSharedAcrossTabsAndRunCommandsForTheInvokingConnection()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.NotEqual(first.Handle.Instance.Id, second.Handle.Instance.Id);

        CompiledUIEvent compiledEvent = first.CompiledView.Events.All.Single(compiledEvent =>
            compiledEvent.Command == nameof(UITestController.Click)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            first.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);

        UITestController controller = Assert.IsType<UITestController>(first.Runtime!.Controller);

        Assert.Equal(first.Handle.Instance.Id, controller.LastInvokerInstanceId);
    }

    /// <summary>
    /// An instance maps to exactly one runtime key, so the first route must let it go or that runtime leaks.
    /// </summary>
    [Fact]
    public async Task AttachingOneInstanceToASecondRouteShouldReleaseItFromTheFirst()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime"), "tab-1", "instance-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-twin"), "tab-1", "instance-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);
        Assert.NotSame(first.Runtime, second.Runtime);

        Assert.False(testHost.Host.DetachRuntime(first.Handle));
        Assert.True(testHost.Host.DetachRuntime(second.Handle));
    }

    /// <summary>
    /// The gate holds the first attach inside initialization to make the race deterministic.
    /// </summary>
    [Fact]
    public async Task AttachShouldWaitForARuntimeThatIsStillInitializing()
    {
        UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        Task entered = UITestSlowInitController.ArmAsync();

        try
        {
            Task<RuntimeResolution> first = UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-slow-init"), "tab-1", "instance-1");

            await entered.ConfigureAwait(true);

            Task<RuntimeResolution> second = UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation("/runtime-slow-init"), "tab-1", "instance-2");

            // Unbarriered, the second attach would return well inside this window.
            _ = await Task.WhenAny(second, Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken)).ConfigureAwait(true);

            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);

            UITestSlowInitController.Release();

            RuntimeResolution[] resolutions = await Task.WhenAll(first, second).ConfigureAwait(true);

            foreach (RuntimeResolution resolution in resolutions)
            {
                Assert.NotNull(resolution.Runtime);
                Assert.True(resolution.Runtime.IsInitialized);
                Assert.True(resolution.Runtime.IsStarted);
            }

            _ = Assert.Single(resolutions.Select(static resolution => resolution.Runtime).Distinct());
        }
        finally
        {
            UITestSlowInitController.Release();
            await testHost.DisposeAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// A page render must not read a runtime a concurrent request is still initializing: its state is not the page's yet, and
    /// reading it would fail the render.
    /// </summary>
    [Fact]
    public async Task RenderShouldNotReadAPerClientRuntimeThatIsStillInitializing()
    {
        UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

        Task entered = UITestSlowInitController.ArmAsync();

        try
        {
            Task<RuntimeResolution> prepared = PrepareAsync(testHost, "/runtime-slow-init", "page-1");

            await entered.ConfigureAwait(true);

            UIViewResolution view = await testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/runtime-slow-init"),
                UITestData.AuthenticatedSession("tab-2"),
                cancellationToken: TestContext.Current.CancellationToken
            ).ConfigureAwait(true);

            Assert.Null(testHost.Host.TryGetRenderRuntime(view));

            UITestSlowInitController.Release();

            RuntimeResolution resolution = await prepared.ConfigureAwait(true);

            Assert.Same(resolution.Runtime, testHost.Host.TryGetRenderRuntime(view));
        }
        finally
        {
            UITestSlowInitController.Release();
            await testHost.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task PerClientConnectionPassesToARemainingTabWhenTheLastAttachedLeaves()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Equal(second.Handle, second.Runtime!.Handle);

        Assert.True(testHost.Host.DetachRuntime(second.Handle.Instance.Id));

        UITestController controller = Assert.IsType<UITestController>(first.Runtime!.Controller);

        Assert.Equal(first.Handle, first.Runtime.Handle);
        Assert.Equal(first.Handle, controller.Context.Handle);
    }

    /// <summary>Stands in for a page render: a runtime keyed by the page id rather than by a tab.</summary>
    private static Task<RuntimeResolution> PrepareAsync(UITestHost testHost, string route, string pageId)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation(route), clientWindowId: pageId, instanceId: pageId, pageId: pageId);
}
