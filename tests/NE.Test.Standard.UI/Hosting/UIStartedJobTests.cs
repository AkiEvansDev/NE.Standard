using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A job the runtime owns (<c>Context.Runtime.Start</c>) runs beside the runtime's commands, outlives the connection that started
/// it, is told through its token when the runtime is asked to go — which waits for it — and hands a failure to the controller. It
/// keeps no runtime past its retention, and sees the runtime's connection, not the one of the command that started it.
/// </summary>
public sealed class UIStartedJobTests
{
    private const string Route = "/started-job";

    private static readonly TimeSpan Ends = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task AJobOutlivesItsConnectionAndWritesThroughInvoke()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIStartedJobController controller = Assert.IsType<UIStartedJobController>(resolution.Runtime!.Controller);

        Assert.True((await Raise(testHost.Host, resolution, nameof(UIStartedJobController.StartReply))).Command.Success);
        await controller.Running.WaitAsync(Ends, TestContext.Current.CancellationToken);

        // The page goes — a reload, a tablet's screen asleep — and the job goes on.
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        controller.Continue();

        Assert.Equal("Written", await controller.Written.WaitAsync(Ends, TestContext.Current.CancellationToken));
        Assert.Equal("Written", controller.Title);
    }

    [Fact]
    public async Task ARuntimeAskedToGoCancelsTheJobAndWaitsForIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIStartedJobController controller = Assert.IsType<UIStartedJobController>(resolution.Runtime!.Controller);

        Assert.True((await Raise(testHost.Host, resolution, nameof(UIStartedJobController.StartReply))).Command.Success);
        await controller.Running.WaitAsync(Ends, TestContext.Current.CancellationToken);

        await resolution.Runtime.DisposeAsync();

        // Told while the controller still stands: the runtime goes only once the job has left.
        Assert.False(await controller.Cancelled.WaitAsync(Ends, TestContext.Current.CancellationToken));

        await WhenDisposedAsync(controller);
    }

    [Fact]
    public async Task ARuntimeNobodyComesBackToIsSweptPastItsRetentionAndItsJobTold()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIStartedJobController controller = Assert.IsType<UIStartedJobController>(resolution.Runtime!.Controller);

        Assert.True((await Raise(testHost.Host, resolution, nameof(UIStartedJobController.StartReply))).Command.Success);
        await controller.Running.WaitAsync(Ends, TestContext.Current.CancellationToken);
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        // A job is no command: once the detach's own hooks have run, it alone keeps no runtime past its retention.
        for (var attempt = 0; attempt < 500 && resolution.Runtime.HasCommandsInFlight; attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.False(resolution.Runtime.HasCommandsInFlight);
        Assert.Equal(1, await testHost.Host.RuntimeStore.CleanupAsync(DateTime.UtcNow + TimeSpan.FromDays(1), TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(30)));

        Assert.False(await controller.Cancelled.WaitAsync(Ends, TestContext.Current.CancellationToken));

        await WhenDisposedAsync(controller);
    }

    [Fact]
    public async Task AJobStartedInACommandSeesTheRuntimesConnectionNotTheCommands()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);
        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");
        UIStartedJobController controller = Assert.IsType<UIStartedJobController>(first.Runtime!.Controller);

        Assert.Same(first.Runtime, second.Runtime);

        // Raised by the first tab while the runtime is attached to the second, the last to attach.
        Assert.True((await Raise(testHost.Host, first, nameof(UIStartedJobController.StartHandleProbe))).Command.Success);

        Assert.Equal(second.Handle.Instance.Id, await controller.HandleSeen.WaitAsync(Ends, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AFailingJobGoesToTheControllersHandler()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIStartedJobController controller = Assert.IsType<UIStartedJobController>(resolution.Runtime!.Controller);

        Assert.True((await Raise(testHost.Host, resolution, nameof(UIStartedJobController.StartFailing))).Command.Success);

        Exception handled = await controller.Handled.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.Equal("The job failed.", handled.Message);
    }

    private static UITestHost CreateHost(UIRuntimeLifetime lifetime = UIRuntimeLifetime.PerWindow)
        => UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: application =>
            {
                _ = application.Route<UIStartedJobView, UIStartedJobController>(Route);
                _ = application.ConfigurePersistence(options => options.Lifetime = lifetime);
            },
            configureServices: services => _ = services.AddTransient(_ => new UIStartedJobController())
        );

    /// <summary>Waits for the controller to be disposed: the runtime goes on the thread its last hold leaves on.</summary>
    private static async Task WhenDisposedAsync(UIStartedJobController controller)
    {
        for (var attempt = 0; attempt < 500 && !controller.Disposed; attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.True(controller.Disposed);
    }

    private static Task<UICommandExecutionResult> Raise(UIHost host, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent raised = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = raised.Id }, TestContext.Current.CancellationToken);
    }
}

/// <summary>Starts a job that waits for a test to let it go, and records what it wrote, whether it was cancelled and what failed.</summary>
internal sealed partial class UIStartedJobController : UIControllerBase
{
    private readonly TaskCompletionSource _running = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _continue = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _written = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Exception> _handled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _handleSeen = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    public Task Running => _running.Task;

    public Task<string> Written => _written.Task;

    /// <summary>Completes once the job was told the runtime is going, with whether the controller was disposed by then.</summary>
    public Task<bool> Cancelled => _cancelled.Task;

    public Task<Exception> Handled => _handled.Task;

    /// <summary>Completes with the connection a job sees as <c>Context.Handle</c>.</summary>
    public Task<string> HandleSeen => _handleSeen.Task;

    public bool Disposed => IsDisposed;

    public void Continue()
        => _continue.TrySetResult();

    [UICommand]
    internal void StartReply()
        => Context.Runtime.Start(async cancellationToken =>
        {
            _ = _running.TrySetResult();

            try
            {
                await _continue.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                _ = _cancelled.TrySetResult(IsDisposed);
                throw;
            }

            await Context.Runtime.InvokeAsync(() => Title = "Written", cancellationToken).ConfigureAwait(false);
            _ = _written.TrySetResult(Title);
        });

    [UICommand]
    internal void StartFailing()
        => Context.Runtime.Start(_ => throw new InvalidOperationException("The job failed."));

    [UICommand]
    internal void StartHandleProbe()
        => Context.Runtime.Start(cancellationToken =>
        {
            _ = _handleSeen.TrySetResult(Context.Handle.Instance.Id);
            return Task.CompletedTask;
        });

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = _handled.TrySetResult(context.Exception);

        return base.HandleRuntimeExceptionAsync(context, cancellationToken);
    }
}

internal sealed class UIStartedJobView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "started-job";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UIStartedJobController.Title)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIStartedJobController.StartReply)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIStartedJobController.StartFailing)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIStartedJobController.StartHandleProbe)));
}
