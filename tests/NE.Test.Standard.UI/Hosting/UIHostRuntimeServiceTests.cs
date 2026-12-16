using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeServiceTests
{
    [Fact]
    public async Task CommandShouldCallDialogServiceThroughContext()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ShowDetailsDialog)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.True(result.Changes.IsEmpty);

        (UIHandle handle, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(resolution.Handle, handle);
        Assert.Equal("details", Assert.IsType<OpenDialogEffect>(Assert.Single(pushed.Command.Effects)).DialogKey);
    }

    /// <summary>
    /// A dialog shown outside a command's answer is an effect sent outside a command: the runtime builds it as it builds every such send,
    /// so it reaches the page exactly as the same effect sent through <see cref="UIContext.SendEffectsAsync"/> does.
    /// </summary>
    [Fact]
    public async Task ADialogShownOutsideACommandIsSentAsTheRuntimeSendsEveryEffectOutsideOne()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIContext context = ((UIHostRuntimeScenarioController)resolution.Runtime!.Controller).Context;

        _ = await context.Dialogs.ShowAsync(resolution.Handle, "details", TestContext.Current.CancellationToken);
        _ = await context.Dialogs.HideAsync(resolution.Handle, "details", TestContext.Current.CancellationToken);
        await context.SendEffectsAsync([new OpenDialogEffect("details")], TestContext.Current.CancellationToken);

        (UIHandle Handle, UICommandExecutionResult Result)[] pushed = [.. testHost.Updates.CommandResults];

        Assert.Equal(3, pushed.Length);
        Assert.All(pushed, entry => Assert.Equal(resolution.Handle, entry.Handle));
        Assert.Equal("details", Assert.IsType<OpenDialogEffect>(Assert.Single(pushed[0].Result.Command.Effects)).DialogKey);
        Assert.Equal("details", Assert.IsType<CloseDialogEffect>(Assert.Single(pushed[1].Result.Command.Effects)).DialogKey);
        Assert.Equal(pushed[2].Result.Changes.Updates.Length, pushed[0].Result.Changes.Updates.Length);
        Assert.True(pushed[0].Result.Command.Success);
    }

    /// <summary>A dialog the page's view does not declare would find nothing there: the effect is dropped, the send still goes.</summary>
    [Fact]
    public async Task ADialogTheViewDoesNotDeclareIsDropped()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIContext context = ((UIHostRuntimeScenarioController)resolution.Runtime!.Controller).Context;

        await context.SendEffectsAsync([new OpenDialogEffect("detail"), new CloseDialogEffect("detail")], TestContext.Current.CancellationToken);

        Assert.All(testHost.Updates.CommandResults, static entry => Assert.DoesNotContain(entry.Result.Command.Effects, static effect => effect is OpenDialogEffect or CloseDialogEffect));
    }

    [Fact]
    public async Task CommandShouldCallDownloadServiceThroughContext()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.DownloadReport)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.True(result.Changes.IsEmpty);

        (UIHandle Handle, var FileName, var ContentType) = Assert.Single(testHost.Downloads.Downloads);

        Assert.Equal(resolution.Handle, Handle);
        Assert.Equal("report.txt", FileName);
        Assert.Equal("text/plain", ContentType);
    }

    /// <summary>
    /// The stager owns the file; the fetch it answers is an effect sent outside a command, built by the runtime as every such send is,
    /// so it reaches the page exactly as the same effect sent through <see cref="UIContext.SendEffectsAsync"/> does.
    /// </summary>
    [Fact]
    public async Task ADownloadsFetchIsSentAsTheRuntimeSendsEveryEffectOutsideACommand()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIContext context = ((UIHostRuntimeScenarioController)resolution.Runtime!.Controller).Context;

        UITransferResult sent = await context.Downloads.DownloadAsync(resolution.Handle, "report.txt", "text/plain", [1, 2, 3], TestContext.Current.CancellationToken);
        await context.SendEffectsAsync([new DownloadFileEffect("/files/report.txt", "report.txt")], TestContext.Current.CancellationToken);

        (UIHandle Handle, UICommandExecutionResult Result)[] pushed = [.. testHost.Updates.CommandResults];

        Assert.True(sent.Success);
        Assert.Equal(2, pushed.Length);
        Assert.All(pushed, entry => Assert.Equal(resolution.Handle, entry.Handle));

        DownloadFileEffect fetch = Assert.IsType<DownloadFileEffect>(Assert.Single(pushed[0].Result.Command.Effects));

        Assert.Equal("/files/report.txt", fetch.RequestPath);
        Assert.Equal("report.txt", fetch.FileName);
        Assert.Equal(pushed[1].Result.Changes.Updates.Length, pushed[0].Result.Changes.Updates.Length);
    }

    /// <summary>A download the caller cancels is answered as cancelled, and nothing is sent.</summary>
    [Fact]
    public async Task ACancelledDownloadIsAnsweredAsCancelled()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        using CancellationTokenSource cancelled = new();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIContext context = ((UIHostRuntimeScenarioController)resolution.Runtime!.Controller).Context;

        await cancelled.CancelAsync();

        UITransferResult result = await context.Downloads.DownloadAsync(resolution.Handle, "report.txt", "text/plain", [1], cancelled.Token);

        Assert.True(result.Cancelled);
        Assert.Empty(testHost.Updates.CommandResults);
    }

    [Fact]
    public async Task CommandShouldCallUploadServiceThroughContext()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        testHost.Uploads.Selection = new UIUploadSelection(
        [
            new UIUploadFile
            {
                FileId = "file-1",
                FileName = "input.txt",
                ContentType = "text/plain",
                Size = 10
            }
        ]);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ReadUploadSelection)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("input.txt", controller.LastUploadFileName);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "input.txt");
    }

    [Fact]
    public async Task RuntimeShouldReturnNavigateEffectInCommandResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.NavigateToError)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);

        NavigateEffect effect = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));

        Assert.Equal("/error", effect.Request.Route);
        Assert.Empty(testHost.Updates.CommandResults);
    }
}
