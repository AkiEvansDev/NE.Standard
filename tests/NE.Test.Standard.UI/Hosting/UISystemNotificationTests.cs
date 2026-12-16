using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A system notification sent to every page of a runtime: shown once — by one page off screen only while none is on screen, or by
/// one page where it is shown always — its click's command offered as a toast's is.
/// </summary>
public sealed class UISystemNotificationTests
{
    private static readonly UIClientState Hidden = new(IsVisible: false, UINotificationPermission.Granted);

    /// <summary>While a page is on screen the reader is told there: a page off screen is not sent what it would show only off screen.</summary>
    [Fact]
    public async Task APageOffScreenIsLeftOutWhileAnotherIsOnScreen()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution shown = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution hidden = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");
        UITestController controller = Assert.IsType<UITestController>(shown.Runtime!.Controller);

        testHost.Host.ReportClientState(hidden.Handle, Hidden);
        await controller.Context.SendEffectsToAllAsync([new ShowSystemNotificationEffect("New message")], TestContext.Current.CancellationToken);

        Assert.Equal([shown.Handle.Instance.Id], SentSince(testHost, 0).Select(static result => result.Handle.Instance.Id));

        var before = testHost.Updates.CommandResults.Count;

        await controller.Context.SendEffectsToAllAsync([new ShowSystemNotificationEffect("New message") { When = UINotificationWhen.Always }, new AnnounceEffect("Saved")], TestContext.Current.CancellationToken);

        // Shown always, it still sounds once: the page on screen shows it, and the other is sent only what else the send carried.
        (UIHandle Handle, UICommandExecutionResult Result)[] always = SentSince(testHost, before);

        Assert.Equal(2, always.Length);
        Assert.Equal(shown.Handle.Instance.Id, Assert.Single(always, static result => result.Result.Command.Effects.OfType<ShowSystemNotificationEffect>().Any()).Handle.Instance.Id);
        Assert.All(always, static result => Assert.Single(result.Result.Command.Effects.OfType<AnnounceEffect>()));

        // Both off screen now: one of them shows it, so it sounds once; the other is sent what else the send carried.
        before = testHost.Updates.CommandResults.Count;
        testHost.Host.ReportClientState(shown.Handle, Hidden);
        await controller.Context.SendEffectsToAllAsync([new ShowSystemNotificationEffect("New message"), new AnnounceEffect("Saved")], TestContext.Current.CancellationToken);

        (UIHandle Handle, UICommandExecutionResult Result)[] sent = SentSince(testHost, before);

        Assert.Equal(2, sent.Length);
        _ = Assert.Single(sent, static result => result.Result.Command.Effects.OfType<ShowSystemNotificationEffect>().Any());
        Assert.All(sent, static result => Assert.Single(result.Result.Command.Effects.OfType<AnnounceEffect>()));
    }

    /// <summary>A page the send leaves out is not the one picked to show it off screen: another hidden page is.</summary>
    [Fact]
    public async Task APageLeftOutIsNotPickedToShowItOffScreen()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        testHost.Host.ReportClientState(first.Handle, Hidden);
        testHost.Host.ReportClientState(second.Handle, Hidden);
        await first.Runtime!.SendEffectsToAllAsync([new ShowSystemNotificationEffect("New message")], except: first.Handle, TestContext.Current.CancellationToken);

        Assert.Equal([second.Handle.Instance.Id], SentSince(testHost, 0).Select(static result => result.Handle.Instance.Id));
    }

    /// <summary>The click's command is offered as a toast's action is, and a tag the application gave is kept.</summary>
    [Fact]
    public async Task TheClicksCommandIsOfferedAndTheGivenTagKept()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        await controller.Context.SendEffectsToAllAsync([new ShowSystemNotificationEffect("New message") { Tag = "chat:42", Action = new UINotificationAction(UIPhrase.Text("Open"), nameof(UITestController.Click)) }], TestContext.Current.CancellationToken);

        ShowSystemNotificationEffect sent = Assert.IsType<ShowSystemNotificationEffect>(Assert.Single(Assert.Single(testHost.Updates.CommandResults).Result.Command.Effects));

        Assert.Equal("chat:42", sent.Tag);
        Assert.NotNull(sent.Action!.Id);

        UICommandExecutionResult pressed = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { Action = sent.Action.Id }, TestContext.Current.CancellationToken);

        Assert.True(pressed.Command.Success);
        Assert.Equal(1, controller.ClickCount);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

    private static (UIHandle Handle, UICommandExecutionResult Result)[] SentSince(UITestHost testHost, int before)
        => [.. testHost.Updates.CommandResults.Skip(before)];
}
