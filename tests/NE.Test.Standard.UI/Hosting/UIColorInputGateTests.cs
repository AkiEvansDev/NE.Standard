using System.Linq;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Styling;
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

internal sealed partial class UITestColorInputGateController : UIControllerBase
{
    [RecursiveMember]
    public partial UIThemeColor? Full { get; set; } = UITestColorInputGateValues.Parse("#224466");

    [RecursiveMember]
    public partial UIThemeColor? StaticOpaque { get; set; } = UITestColorInputGateValues.Parse("#224466");

    [RecursiveMember]
    public partial UIThemeColor? BoundOpaque { get; set; } = UITestColorInputGateValues.Parse("#224466");

    [RecursiveMember]
    public partial UIThemeColor? StaticPickerOnly { get; set; } = UITestColorInputGateValues.Parse("#224466");

    [RecursiveMember]
    public partial UIThemeColor? BoundPickerOnly { get; set; } = UITestColorInputGateValues.Parse("#224466");

    [RecursiveMember]
    public partial bool ShowOpacity { get; set; }

    [RecursiveMember]
    public partial bool ShowPalette { get; set; }
}

internal static class UITestColorInputGateValues
{
    public static UIThemeColor Parse(string canonical)
        => UIThemeColor.TryParse(canonical, out UIThemeColor parsed) ? parsed : default;
}

internal sealed class UITestColorInputGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.color-input-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ColorInputComponent("full").BindValue(nameof(UITestColorInputGateController.Full)))
            .AddChild(new ColorInputComponent("static-opaque").SetShowOpacity(false).BindValue(nameof(UITestColorInputGateController.StaticOpaque)))
            .AddChild(new ColorInputComponent("bound-opaque").BindShowOpacity(nameof(UITestColorInputGateController.ShowOpacity)).BindValue(nameof(UITestColorInputGateController.BoundOpaque)))
            .AddChild(new ColorInputComponent("static-picker").SetShowPalette(false).BindValue(nameof(UITestColorInputGateController.StaticPickerOnly)))
            .AddChild(new ColorInputComponent("bound-picker").BindShowPalette(nameof(UITestColorInputGateController.ShowPalette)).BindValue(nameof(UITestColorInputGateController.BoundPickerOnly)));
}

public sealed class UIColorInputGateTests
{
    private const string Route = "/color-input-gates";

    [Fact]
    public async Task SemanticRolesAndSplitLightDarkPairsAreRefusedWhileSingleVariantsAndNullPass()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestColorInputGateController controller) = await AttachAsync(testHost);
        UIThemeColor initial = UITestColorInputGateValues.Parse("#224466");

        ServerChangeSet roleRefused = await WriteAsync(testHost, resolution, "full", "@Primary");

        Assert.Equal(initial, controller.Full);
        Assert.Equal(initial, Assert.Single(roleRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        UIThemeColor split = UIThemeColor.Create(new ColorVariant(ColorName.StellarRed), new ColorVariant(ColorName.QuantumBlue));
        ServerChangeSet splitRefused = await WriteAsync(testHost, resolution, "full", split);

        Assert.Equal(initial, controller.Full);
        Assert.Equal(initial, Assert.Single(splitRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "full", "#006e6480");
        Assert.Equal(UITestColorInputGateValues.Parse("#006e6480"), controller.Full);

        _ = await WriteAsync(testHost, resolution, "full", "AstralTeal/None/0/255");
        Assert.Equal(UIThemeColor.FromColorVariant(ColorName.AstralTeal), controller.Full);

        _ = await WriteAsync(testHost, resolution, "full", value: null);
        Assert.Null(controller.Full);
    }

    [Fact]
    public async Task StaticAndBoundShowOpacityGatesRefuseTranslucentWritesWhenClosed()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestColorInputGateController controller) = await AttachAsync(testHost);
        UIThemeColor initial = UITestColorInputGateValues.Parse("#224466");

        ServerChangeSet staticRefused = await WriteAsync(testHost, resolution, "static-opaque", "#006e6480");

        Assert.Equal(initial, controller.StaticOpaque);
        Assert.Equal(initial, Assert.Single(staticRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "static-opaque", "#006e64");
        Assert.Equal(UITestColorInputGateValues.Parse("#006e64"), controller.StaticOpaque);

        ServerChangeSet boundRefused = await WriteAsync(testHost, resolution, "bound-opaque", "#006e6480");

        Assert.Equal(initial, controller.BoundOpaque);
        Assert.Equal(initial, Assert.Single(boundRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        controller.ShowOpacity = true;

        _ = await WriteAsync(testHost, resolution, "bound-opaque", "#006e6480");
        Assert.Equal(UITestColorInputGateValues.Parse("#006e6480"), controller.BoundOpaque);
    }

    [Fact]
    public async Task StaticAndBoundShowPaletteGatesRefuseNamedPaletteWritesWhenClosed()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestColorInputGateController controller) = await AttachAsync(testHost);
        UIThemeColor initial = UITestColorInputGateValues.Parse("#224466");

        ServerChangeSet staticRefused = await WriteAsync(testHost, resolution, "static-picker", "AstralTeal/None/0/255");

        Assert.Equal(initial, controller.StaticPickerOnly);
        Assert.Equal(initial, Assert.Single(staticRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "static-picker", "#006e64");
        Assert.Equal(UITestColorInputGateValues.Parse("#006e64"), controller.StaticPickerOnly);

        ServerChangeSet boundRefused = await WriteAsync(testHost, resolution, "bound-picker", "AstralTeal/None/0/255");

        Assert.Equal(initial, controller.BoundPickerOnly);
        Assert.Equal(initial, Assert.Single(boundRefused.Updates.OfType<ServerValueUIUpdate>()).Value);

        controller.ShowPalette = true;

        _ = await WriteAsync(testHost, resolution, "bound-picker", "AstralTeal/None/0/255");
        Assert.Equal(UIThemeColor.FromColorVariant(ColorName.AstralTeal), controller.BoundPickerOnly);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.Route<UITestColorInputGateView, UITestColorInputGateController>(Route));

    private static async Task<(RuntimeResolution Resolution, UITestColorInputGateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestColorInputGateController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), IInputComponent.ValueProperty), Value = value }] },
            TestContext.Current.CancellationToken
        );
}
