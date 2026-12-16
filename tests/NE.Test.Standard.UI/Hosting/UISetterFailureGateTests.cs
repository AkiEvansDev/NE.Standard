using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestSetterFailureController : UIControllerBase
{
    [RecursiveMember]
    public partial string First { get; set; } = "";

    [RecursiveMember]
    public partial string Last { get; set; } = "";

    /// <summary>Written by hand, so its setter can refuse a long text by throwing.</summary>
    [RecursiveMember(false)]
    public string Strict
    {
        get;
        set => field = value.Length > 3 ? throw new ArgumentOutOfRangeException(nameof(value), value, "Too long.") : value;
    } = "";

    public Exception? Handled { get; private set; }

    /// <summary>Set, the handler answers with a notification of its own rather than the default one.</summary>
    internal bool AnswersOwnNotification { get; set; }

    public override async Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        Handled = context.Exception;

        RuntimeExceptionResult result = await base.HandleRuntimeExceptionAsync(context, cancellationToken).ConfigureAwait(false);

        return AnswersOwnNotification
            ? RuntimeExceptionResult.CommandResult(UICommandResult.Fail("Strict", [new ShowNotificationEffect("Keep it short.", UIColorStyle.Warning)]))
            : result;
    }
}

/// <summary>Three fields written in one set, the middle one's setter refusing a long text by throwing.</summary>
internal sealed class UITestSetterFailureView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.setter-failures";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("failure-first").BindValue(nameof(UITestSetterFailureController.First)))
            .AddChild(new TextInputComponent("failure-strict").BindValue(nameof(UITestSetterFailureController.Strict)))
            .AddChild(new TextInputComponent("failure-last").BindValue(nameof(UITestSetterFailureController.Last)));
}

/// <summary>
/// A setter of the author's that throws refuses its own value alone: the values around it in the set apply, the handler hears the
/// failure, and the page that wrote it is shown what the handler answers — the failure notification by default.
/// </summary>
public sealed class UISetterFailureGateTests
{
    [Fact]
    public async Task AThrowingSetterRefusesItsValueAndTheRestOfTheSetApplies()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestSetterFailureController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, ("failure-first", "A"), ("failure-strict", "Too long"), ("failure-last", "C"));

        Assert.Equal("A", controller.First);
        Assert.Equal("", controller.Strict);
        Assert.Equal("C", controller.Last);
        _ = Assert.IsType<ArgumentOutOfRangeException>(controller.Handled);
        Assert.Contains(answer.Updates.OfType<ServerValidationUIUpdate>(), static update => update.Message is not null);
    }

    [Fact]
    public async Task AThrowingSetterIsShownToTheWriterAsTheDefaultFailure()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, _) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, ("failure-strict", "Too long"));

        (_, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults, sent => sent.Handle.Instance.Id == resolution.Handle.Instance.Id);

        Assert.Equal(UIColorStyle.Danger, Assert.IsType<ShowNotificationEffect>(Assert.Single(pushed.Command.Effects)).Tone);
    }

    [Fact]
    public async Task AHandlersOwnNotificationIsShownInPlaceOfTheDefault()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestSetterFailureController controller) = await AttachAsync(testHost);

        controller.AnswersOwnNotification = true;
        _ = await WriteAsync(testHost, resolution, ("failure-strict", "Too long"));

        (_, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults, sent => sent.Handle.Instance.Id == resolution.Handle.Instance.Id);

        Assert.Equal(UIColorStyle.Warning, Assert.IsType<ShowNotificationEffect>(Assert.Single(pushed.Command.Effects)).Tone);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestSetterFailureView, UITestSetterFailureController>("/setter-failures"));

    private static async Task<(RuntimeResolution Resolution, UITestSetterFailureController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/setter-failures", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestSetterFailureController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, params (string ComponentId, string Value)[] writes)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates = [.. writes.Select(write => new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(write.ComponentId), IInputComponent.ValueProperty), Value = write.Value })]
            },
            TestContext.Current.CancellationToken
        );
}
