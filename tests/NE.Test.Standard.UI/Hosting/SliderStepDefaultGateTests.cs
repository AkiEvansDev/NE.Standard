using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestSliderStepController : UIControllerBase
{
    [RecursiveMember]
    public partial decimal? Level { get; set; } = 40;
}

internal sealed class UITestSliderStepView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.slider-step-default";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(new SliderComponent("level").BindValue(nameof(UITestSliderStepController.Level)));
}

/// <summary>A slider with no step set lands on whole values, as its page draws it: a fraction written to it is refused.</summary>
public sealed class SliderStepDefaultGateTests
{
    [Fact]
    public async Task AnUnsetStepRefusesAFraction()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: null,
            configureApplication: static application => _ = application.Route<UITestSliderStepView, UITestSliderStepController>("/slider-step")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/slider-step", "tab-1");
        UITestSliderStepController controller = Assert.IsType<UITestSliderStepController>(resolution.Runtime!.Controller);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "40.5");

        Assert.Equal(40m, controller.Level);
        Assert.Equal(40m, Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "41");

        Assert.Equal(41m, controller.Level);
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId("level"), IInputComponent.ValueProperty),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
}
