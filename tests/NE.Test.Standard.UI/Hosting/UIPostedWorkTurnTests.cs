using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Posted work and an attach's or a stored session's hooks run between a runtime's exclusive commands, never beside one, so a page may
/// redraw both from them and inside its own commands; a background command still runs beside them, and nothing that waits for a
/// command's turn deadlocks.
/// </summary>
public sealed class UIPostedWorkTurnTests
{
    private const string Route = "/post-turn";

    // A true absence check: long enough for posted work, a command or a leave to run on the thread pool if nothing held it back.
    private static readonly TimeSpan HeldBack = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan Ends = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task PostedWorkWaitsForAnExclusiveCommandToEnd()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, resolution, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        TaskCompletionSource<string> seen = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime.Post(_ =>
        {
            seen.SetResult(controller.Title);

            return Task.CompletedTask;
        });

        Assert.NotSame(seen.Task, await Task.WhenAny(seen.Task, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Equal("Held", await seen.Task.WaitAsync(Ends, TestContext.Current.CancellationToken));
    }

    /// <summary>Posted work is given the runtime's lifetime: asked to go, the runtime cancels its token and waits for it to stop.</summary>
    [Fact]
    public async Task PostedWorkSeesItsTokenCancelledWhenTheRuntimeGoes()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        TaskCompletionSource running = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime!.Post(async cancellationToken =>
        {
            running.SetResult();

            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                stopped.SetResult(cancellationToken.IsCancellationRequested);
            }
        });

        await running.Task.WaitAsync(Ends, TestContext.Current.CancellationToken);
        await resolution.Runtime.DisposeAsync();

        Assert.True(await stopped.Task.WaitAsync(Ends, TestContext.Current.CancellationToken));
        await resolution.Runtime.WhenPostedRanAsync().WaitAsync(Ends, TestContext.Current.CancellationToken);
    }

    /// <summary>A command raised while posted work runs — here by the work itself — waits for it, and runs once it ends.</summary>
    [Fact]
    public async Task AnExclusiveCommandWaitsForPostedWork()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<Task<UICommandExecutionResult>> raised = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime.Post(async cancellationToken =>
        {
            raised.SetResult(Raise(testHost.Host, resolution, nameof(UIPostTurnController.Bump)));

            await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            controller.Title = "Posted";
        });

        Task<UICommandExecutionResult> bump = await raised.Task.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.NotSame(bump, await Task.WhenAny(bump, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        gate.SetResult();

        Assert.True((await bump.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Equal("Bumped", controller.Title);
    }

    [Fact]
    public async Task ABackgroundCommandStillRunsBesidePostedWork()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        UICommandExecutionResult accepted = await Raise(testHost.Host, resolution, nameof(UIPostTurnController.HoldInBackground), requestId: 1);

        Assert.True(accepted.Accepted);
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        TaskCompletionSource<string> seen = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime.Post(_ =>
        {
            seen.SetResult(controller.Title);

            return Task.CompletedTask;
        });

        Assert.Equal("Initial", await seen.Task.WaitAsync(Ends, TestContext.Current.CancellationToken));

        controller.Release();

        _ = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Held", controller.Title);
    }

    /// <summary>
    /// Work a still-running command of one tab posts runs outside every command: it reads the attached connection, not that tab's,
    /// or a sign-in from it would land on the tab whose command started the posted queue.
    /// </summary>
    [Fact]
    public async Task PostedWorkReadsNoRunningCommandsConnection()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        RuntimeResolution second = await AttachAsync(testHost.Host, "tab-2", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Assert.True((await Raise(testHost.Host, first, nameof(UIPostTurnController.PostHandleAndHold), requestId: 1)).Accepted);

        UIHandle posted = await controller.PostedHandle.WaitAsync(Ends, TestContext.Current.CancellationToken);

        controller.Release();

        Assert.Equal(second.Handle.Instance.Id, posted.Instance.Id);
    }

    /// <summary>Work a command posts to its own runtime waits for that command, not the other way round.</summary>
    [Fact]
    public async Task ACommandPostingToItsOwnRuntimeEndsBeforeThePostRuns()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        UICommandExecutionResult result = await Raise(testHost.Host, resolution, nameof(UIPostTurnController.PostToItself)).WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);
        Assert.Equal("Command", await controller.Posted.WaitAsync(Ends, TestContext.Current.CancellationToken));
        Assert.Equal("Posted", controller.Title);
    }

    [Fact]
    public async Task ACommandAwaitingInvokeAsyncOnItsOwnRuntimeEnds()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        UICommandExecutionResult result = await Raise(testHost.Host, resolution, nameof(UIPostTurnController.WriteThroughInvoke)).WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);
        Assert.Equal("Invoked", controller.Title);

        // The runtime keeps the invoke's changes for the command's own push, sent ahead of its answer.
        Assert.True(result.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "Invoked");
    }

    /// <summary>Posted work runs outside the state lock, as a command's body does, so it may await <c>InvokeAsync</c> on its own runtime (#109).</summary>
    [Fact]
    public async Task PostedWorkAwaitingInvokeAsyncOnItsOwnRuntimeEnds()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);
        TaskCompletionSource invoked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        resolution.Runtime.Post(async cancellationToken =>
        {
            await resolution.Runtime.InvokeAsync(() => controller.Title = "Invoked", cancellationToken).ConfigureAwait(false);
            invoked.SetResult();
        });

        await invoked.Task.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.Equal("Invoked", controller.Title);
        Assert.True((await Raise(testHost.Host, resolution, nameof(UIPostTurnController.Bump)).WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Equal("Bumped", controller.Title);
    }

    /// <summary>An attach's hook runs outside the state lock too: one awaiting <c>InvokeAsync</c> on its own runtime ends, and the attach is answered.</summary>
    [Fact]
    public async Task AnAttachHookAwaitingInvokeAsyncOnItsOwnRuntimeEnds()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        controller.InvokeOnAttach = true;

        RuntimeResolution second = await AttachAsync(testHost.Host, "tab-2", TestContext.Current.CancellationToken).WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.Same(first.Runtime, second.Runtime);
        Assert.Equal("Attached", controller.Title);
        Assert.True((await Raise(testHost.Host, second, nameof(UIPostTurnController.Bump)).WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
    }

    [Fact]
    public async Task ALeaveWaitsForAnExclusiveCommand()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, resolution, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<UICommandExecutionResult> leave = testHost.Host.RequestLeaveAsync(resolution.Handle, "/elsewhere", TestContext.Current.CancellationToken);

        Assert.NotSame(leave, await Task.WhenAny(leave, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.True((await leave.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
    }

    [Fact]
    public async Task ADetachHeardWhileACommandRunsWaitsForIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, resolution, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));
        Assert.NotSame(controller.Detached, await Task.WhenAny(controller.Detached, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Equal("Held", await controller.Detached.WaitAsync(Ends, TestContext.Current.CancellationToken));
    }

    /// <summary>A reload attaches while the old connection's command still runs: its hooks wait for that command and see what it wrote.</summary>
    [Fact]
    public async Task AReloadsAttachWaitsForTheOldConnectionsCommand()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<RuntimeResolution> reload = AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);

        Assert.NotSame(reload, await Task.WhenAny(reload, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Same(first.Runtime, (await reload.WaitAsync(Ends, TestContext.Current.CancellationToken)).Runtime);
        Assert.Equal(["Initial", "Held"], controller.AttachTitles);
    }

    [Fact]
    public async Task AnotherTabsAttachWaitsForACommand()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<RuntimeResolution> second = AttachAsync(testHost.Host, "tab-2", TestContext.Current.CancellationToken);

        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.Same(first.Runtime, (await second.WaitAsync(Ends, TestContext.Current.CancellationToken)).Runtime);
        Assert.Equal(["Initial", "Held"], controller.AttachTitles);
    }

    /// <summary>What an attach's hook posts or raises waits for the hook's own turn to end, rather than for the hook.</summary>
    [Fact]
    public async Task AnAttachHookThatPostsAndRaisesACommandEnds()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        TaskCompletionSource<string> posted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<Task<UICommandExecutionResult>> raised = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        controller.OnAttach = () =>
        {
            first.Runtime.Post(cancellationToken =>
            {
                posted.SetResult(controller.Title);

                return Task.CompletedTask;
            });

            raised.SetResult(Raise(testHost.Host, first, nameof(UIPostTurnController.Bump)));
        };

        Task<RuntimeResolution> second = AttachAsync(testHost.Host, "tab-2", TestContext.Current.CancellationToken);

        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        _ = await second.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<UICommandExecutionResult> bump = await raised.Task.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.True((await bump.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        _ = await posted.Task.WaitAsync(Ends, TestContext.Current.CancellationToken);
    }

    /// <summary>A session the page stored — its theme switcher — tells the controller between commands, as an attach does.</summary>
    [Fact]
    public async Task AStoredSessionsHookWaitsForACommand()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        UIThemeMode other = first.Handle.Session.ThemeMode == UIThemeMode.Dark ? UIThemeMode.Light : UIThemeMode.Dark;
        UserSessionState? written = await testHost.Services.GetRequiredService<IUserSessionStore>().SetThemeModeAsync(first.Handle.Session.SessionId, other, TestContext.Current.CancellationToken);
        Task stored = testHost.Host.ApplySessionChangeAsync(first.Handle, written!, TestContext.Current.CancellationToken);

        Assert.NotSame(stored, await Task.WhenAny(stored, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        await stored.WaitAsync(Ends, TestContext.Current.CancellationToken);
        Assert.Equal("Held", await controller.ThemeHeard.WaitAsync(Ends, TestContext.Current.CancellationToken));
    }

    /// <summary>Nothing but its connection bounds an attach's wait: closed, it ends the wait, and the command goes on.</summary>
    [Fact]
    public async Task AnAttachWaitingForACommandEndsWhenItsConnectionCloses()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        using CancellationTokenSource connection = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<RuntimeResolution> second = AttachAsync(testHost.Host, "tab-2", connection.Token);

        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        await connection.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second.WaitAsync(Ends, TestContext.Current.CancellationToken));
        _ = Assert.Single(controller.AttachTitles);

        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
    }

    /// <summary>A leave and a runtime asked to go while an attach waits: each ends in its turn, and the runtime goes once all have.</summary>
    [Fact]
    public async Task ALeaveAndARuntimeAskedToGoWhileAnAttachWaitsAllEnd()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await AttachAsync(testHost.Host, "tab-1", TestContext.Current.CancellationToken);
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(first.Runtime!.Controller);

        Task<UICommandExecutionResult> held = Raise(testHost.Host, first, nameof(UIPostTurnController.Hold));
        await controller.Holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Task<RuntimeResolution> second = AttachAsync(testHost.Host, "tab-2", TestContext.Current.CancellationToken);
        Task<UICommandExecutionResult> leave = testHost.Host.RequestLeaveAsync(first.Handle, "/elsewhere", TestContext.Current.CancellationToken);

        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(HeldBack, TestContext.Current.CancellationToken)));

        await first.Runtime.DisposeAsync();
        controller.Release();

        Assert.True((await held.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        Assert.True((await leave.WaitAsync(Ends, TestContext.Current.CancellationToken)).Command.Success);
        _ = await second.WaitAsync(Ends, TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < 100 && first.Runtime.HasCommandsInFlight; attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.False(first.Runtime.HasCommandsInFlight);
    }

    private static UITestHost CreateHost(UIRuntimeLifetime lifetime = UIRuntimeLifetime.PerWindow)
        => UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(options => options.Lifetime = lifetime);
                _ = application.Route<UIPostTurnView, UIPostTurnController>(Route);
            },
            configureServices: services => _ = services.AddTransient(_ => new UIPostTurnController())
        );

    /// <summary>A tab's attach as its connection makes it, ended by <paramref name="cancellationToken"/> as a closed connection ends it.</summary>
    private static Task<RuntimeResolution> AttachAsync(UIHost host, string windowId, CancellationToken cancellationToken)
        => UITestHostFactory.AttachRuntimeAsync(host, UITestData.Navigation(Route), windowId, cancellationToken: cancellationToken);

    private static Task<UICommandExecutionResult> Raise(UIHost host, RuntimeResolution resolution, string command, int? requestId = null)
    {
        CompiledUIEvent raised = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = raised.Id, RequestId = requestId }, TestContext.Current.CancellationToken);
    }
}

/// <summary>Commands that hold their turn until a test lets them go, and record what posted work and a detach found.</summary>
internal sealed partial class UIPostTurnController : UIControllerBase
{
    private readonly TaskCompletionSource _holding = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _posted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _detached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _themeHeard = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<UIHandle> _postedHandle = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<string> _attachTitles = new();

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    /// <summary>Completes once a holding command is under way.</summary>
    public Task Holding => _holding.Task;

    /// <summary>The title the work <see cref="PostToItself"/> posted found as it ran.</summary>
    public Task<string> Posted => _posted.Task;

    /// <summary>The title the detach found as it ran.</summary>
    public Task<string> Detached => _detached.Task;

    /// <summary>The title each attach's hook found as it ran, in order.</summary>
    public string[] AttachTitles => [.. _attachTitles];

    /// <summary>The title the theme hook found as it ran.</summary>
    public Task<string> ThemeHeard => _themeHeard.Task;

    /// <summary>The connection the work <see cref="PostHandleAndHold"/> posted read as it ran.</summary>
    public Task<UIHandle> PostedHandle => _postedHandle.Task;

    /// <summary>Run inside the next attach's hook, after it records the title.</summary>
    internal Action? OnAttach { get; set; }

    /// <summary>Whether an attach's hook writes the title through <c>InvokeAsync</c> on its own runtime.</summary>
    internal bool InvokeOnAttach { get; set; }

    public void Release()
        => _release.TrySetResult();

    [UICommand]
    internal async Task Hold(CancellationToken cancellationToken)
    {
        _ = _holding.TrySetResult();

        await _release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        Title = "Held";
    }

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal Task HoldInBackground(CancellationToken cancellationToken)
        => Hold(cancellationToken);

    [UICommand]
    internal void Bump()
        => Title = "Bumped";

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal Task PostHandleAndHold(CancellationToken cancellationToken)
    {
        Context.Runtime.Post(_ =>
        {
            _postedHandle.SetResult(Context.Handle);

            return Task.CompletedTask;
        });

        return Hold(cancellationToken);
    }

    [UICommand]
    internal void PostToItself()
    {
        Context.Runtime.Post(cancellationToken =>
        {
            _ = _posted.TrySetResult(Title);
            Title = "Posted";

            return Task.CompletedTask;
        });

        Title = "Command";
    }

    [UICommand]
    internal async Task WriteThroughInvoke(CancellationToken cancellationToken)
        => await Context.Runtime.InvokeAsync(() => Title = "Invoked", cancellationToken).ConfigureAwait(false);

    protected override async Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        _attachTitles.Enqueue(Title);
        OnAttach?.Invoke();

        if (InvokeOnAttach)
            await Context.Runtime.InvokeAsync(() => Title = "Attached", cancellationToken).ConfigureAwait(false);
    }

    protected override Task OnDetachedAsync(CancellationToken cancellationToken)
    {
        _ = _detached.TrySetResult(Title);

        return Task.CompletedTask;
    }

    protected override Task OnThemeChangedAsync(UIThemeMode? previousMode, CancellationToken cancellationToken)
    {
        _ = _themeHeard.TrySetResult(Title);

        return Task.CompletedTask;
    }
}

internal sealed class UIPostTurnView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "post-turn";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UIPostTurnController.Title)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.Hold)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.HoldInBackground)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.Bump)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.PostHandleAndHold)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.PostToItself)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIPostTurnController.WriteThroughInvoke)));
}
