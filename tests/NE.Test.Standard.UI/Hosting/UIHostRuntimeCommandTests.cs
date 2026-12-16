using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeCommandTests
{
    [Fact]
    public async Task RuntimeShouldSendCommandChangesAheadOfItsResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)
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
        Assert.Equal("FromCommand", controller.Title);
        Assert.True(result.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "FromCommand");
        Assert.Empty(testHost.Updates.CommandResults);
        _ = Assert.Single(testHost.Updates.Changes);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldHandleThrowingCommand()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ThrowingCommand)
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

        Assert.False(result.Command.Success);
        Assert.Equal("Handled runtime error.", result.Command.Error);
        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessExclusiveCommand", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task ProcessEventAsyncShouldHandleMissingEvent()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.RuntimeExceptionCommandResult = UICommandResult.Fail("Missing event handled.");

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = new UIEventId(999),
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Missing event handled.", result.Command.Error);
        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ResolveCommand", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task ProcessEventAsyncShouldFallbackWhenRuntimeExceptionHandlerThrows()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ThrowingCommand)
        );

        controller.ThrowFromRuntimeExceptionHandler = true;

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Runtime error.", result.Command.Error);

        // A handler throwing while handling a throw must still produce a failed result: nothing above can report it.
        ClientEffect effect = Assert.Single(result.Command.Effects);
        ShowNotificationEffect notification = Assert.IsType<ShowNotificationEffect>(effect);

        Assert.Equal(UIStrings.CommandFailed, notification.Message.Key);
        Assert.True(result.Changes.IsEmpty);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldRequestFullResyncFromRuntimeExceptionResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ThrowingCommand)
        );

        controller.RequestFullResyncOnRuntimeException = true;

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Runtime error.", result.Command.Error);
        Assert.Contains(testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates, update => update is ServerFullResyncUIUpdate);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldUseCustomRuntimeExceptionCommandResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ThrowingCommand)
        );

        controller.RuntimeExceptionCommandResult = UICommandResult.Fail(
            "Custom handled error.",
            [
                new ShowNotificationEffect("Custom handled error.", UIColorStyle.Danger)
            ]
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

        Assert.False(result.Command.Success);
        Assert.Equal("Custom handled error.", result.Command.Error);

        ShowNotificationEffect effect = Assert.IsType<ShowNotificationEffect>(
            Assert.Single(result.Command.Effects)
        );

        Assert.Equal("Custom handled error.", effect.Message.Key);
        Assert.Equal(UIColorStyle.Danger, effect.Tone);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task BackgroundCommandShouldNotBlockFlushAsync()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.BackgroundWork)
        );

        Task<UICommandExecutionResult> commandTask = testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        await controller.BackgroundStarted.WaitAsync(TestContext.Current.CancellationToken);

        controller.Title = "Progress";

        ServerChangeSet progressChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestHostFactory.AssertContainsValueUpdate(progressChanges, "Progress");

        controller.ReleaseBackground();

        UICommandExecutionResult commandResult =
            await commandTask.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(commandResult.Command.Success);
        Assert.Equal("BackgroundDone", controller.Title);
        Assert.True(commandResult.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "BackgroundDone");
    }

    /// <summary>A command reading no instance state is one the analyzers ask to be static, so discovery must find it.</summary>
    [Fact]
    public async Task RuntimeShouldRunAStaticCommand()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ReportFromStaticCommand)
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

        ShowNotificationEffect notification = Assert.IsType<ShowNotificationEffect>(Assert.Single(result.Command.Effects));

        Assert.Equal("From a static command.", notification.Message.Key);
    }

    [Fact]
    public async Task RuntimeShouldResolveComponentEffectsBeforeReturningCommandResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ReturnResolvableEffects)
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
        Assert.Equal(2, result.Command.Effects.Length);

        AssertResolvedEffect(result.Command.Effects[0], "FocusEffect", ["item-1"]);
        AssertResolvedEffect(result.Command.Effects[1], "ScrollToEffect", ["item-2"]);

        Assert.Empty(testHost.Updates.CommandResults);
    }

    /// <summary>
    /// An effect naming a component the view lacks is dropped, not sent to find nothing: the command's result stands, the log says so as
    /// an error, and in Development the page's console does too.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RuntimeShouldDropAnEffectThatNamesNothingOnThePage(bool development)
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => services.AddSingleton(new UIPlatformDefaults { ReportsToPage = development }));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.ReturnUnresolvableEffect)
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

        if (!development)
        {
            Assert.Empty(result.Command.Effects);
            return;
        }

        DevelopmentReportEffect report = Assert.IsType<DevelopmentReportEffect>(Assert.Single(result.Command.Effects));

        Assert.Contains("missing-component", report.Message, StringComparison.Ordinal);
    }

    private static void AssertResolvedEffect(ClientEffect effect, string expectedTypeName, object?[] expectedDynamicParameters)
    {
        Assert.Equal(expectedTypeName, effect.GetType().Name);

        TargetedClientEffect targeted = Assert.IsAssignableFrom<TargetedClientEffect>(effect);
        UIComponentAddress target = Assert.NotNull(targeted.ResolvedTarget);

        Assert.False(target.Id.IsEmpty);
        Assert.Equal(expectedDynamicParameters, target.DynamicParameters);
    }
}
