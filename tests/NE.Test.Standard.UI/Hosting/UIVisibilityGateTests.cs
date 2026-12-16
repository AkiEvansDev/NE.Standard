using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestVisibilityGateController : UIControllerBase
{
    [RecursiveMember]
    public partial UIVisibility Panel { get; set; } = UIVisibility.Collapsed;

    [RecursiveMember]
    public partial string Name { get; set; } = "Saved";

    [UICommand]
    internal void Show()
        => Panel = UIVisibility.Visible;

    [UICommand]
    internal void Hide()
        => Panel = UIVisibility.Collapsed;
}

/// <summary>A panel whose visibility the controller holds, a field inside it, and the commands that show and hide it.</summary>
internal sealed class UITestVisibilityGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.visibility-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("visibility-show").OnClick(nameof(UITestVisibilityGateController.Show)))
            .AddChild(new ButtonComponent("visibility-hide").OnClick(nameof(UITestVisibilityGateController.Hide)))
            .AddChild(new ContainerComponent("visibility-panel")
                .Bind(IVisualComponent.VisibilityProperty, nameof(UITestVisibilityGateController.Panel))
                .AddChild(new TextInputComponent("visibility-name").BindValue(nameof(UITestVisibilityGateController.Name)))
            );
}

/// <summary>
/// A bound <c>Visibility</c> gates what stands inside it by the controller's value now: a command showing the panel lets a write in, one
/// hiding it refuses it, and a page attached again is gated the same.
/// </summary>
public sealed class UIVisibilityGateTests
{
    [Fact]
    public async Task AWriteInsideAPanelFollowsTheVisibilityACommandSets()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestVisibilityGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "Hidden");

        Assert.Equal("Saved", controller.Name);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestVisibilityGateController.Show))).Command.Success);
        _ = await WriteAsync(testHost, resolution, "Shown");

        Assert.Equal("Shown", controller.Name);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestVisibilityGateController.Hide))).Command.Success);
        ServerChangeSet refused = await WriteAsync(testHost, resolution, "Hidden again");

        Assert.Equal("Shown", controller.Name);
        Assert.Equal("Shown", Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);
    }

    [Fact]
    public async Task APageAttachedAgainIsGatedByTheVisibilityTheControllerHolds()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestVisibilityGateController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestVisibilityGateController.Show))).Command.Success);

        (RuntimeResolution reloaded, _) = await AttachAsync(testHost);

        Assert.Same(controller, reloaded.Runtime!.Controller);

        _ = await WriteAsync(testHost, reloaded, "After reload");

        Assert.Equal("After reload", controller.Name);

        Assert.True((await RaiseAsync(testHost, reloaded, nameof(UITestVisibilityGateController.Hide))).Command.Success);

        (RuntimeResolution hidden, _) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, hidden, "Hidden after reload");

        Assert.Equal("After reload", controller.Name);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestVisibilityGateView, UITestVisibilityGateController>("/visibility-gates"));

    private static async Task<(RuntimeResolution Resolution, UITestVisibilityGateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/visibility-gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestVisibilityGateController>(resolution.Runtime!.Controller));
    }

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, string command)
        => testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id }, TestContext.Current.CancellationToken);

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId("visibility-name"), IInputComponent.ValueProperty), Value = value }] },
            TestContext.Current.CancellationToken
        );
}
