using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestWriteCheckController : UIControllerBase
{
    [RecursiveMember]
    public partial int? Level { get; set; } = 2;

    [RecursiveMember]
    public partial string? Note { get; set; } = "first";

    [RecursiveMember]
    public partial string? LevelText { get; set; } = "2";

    [RecursiveMember]
    public partial int? Plain { get; set; } = 2;

    [RecursiveMember]
    public partial double? Split { get; set; } = 0.4;
}

/// <summary>A level the page may write from one to three, and a note it holds to nothing.</summary>
internal sealed class UITestLevelUpToThree : UIClientWriteCheck
{
    public static UITestLevelUpToThree Instance { get; } = new();

    public override bool Accepts(UIProperty property, object? value)
        => property != UITestCheckedLevelComponent.LevelProperty || value is int and >= 1 and <= 3;
}

internal abstract partial class UITestCheckedLevelComponent<T>(string? id = null) : VisualComponentBase<T>(id), IClientWriteCheckComponent
    where T : UITestCheckedLevelComponent<T>, IUIComponentDefinition
{
    [UIComponentProperty(BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource, DefaultBindingMode = UIBindingMode.TwoWay, DefaultValue = null)]
    public int? Level { get; set; }

    [UIComponentProperty(BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource, DefaultBindingMode = UIBindingMode.TwoWay, DefaultValue = null)]
    public string? Note { get; set; }

    /// <inheritdoc/>
    [UIComponentProperty(Contract = typeof(IClientWriteCheckComponent), IsBindable = false, GenerateSetter = false, DefaultValue = null)]
    public UIClientWriteCheck? ClientWriteCheck => UITestLevelUpToThree.Instance;
}

internal sealed class UITestCheckedLevelComponent(string? id = null) : UITestCheckedLevelComponent<UITestCheckedLevelComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.write-check.checked";
}

internal abstract partial class UITestPlainLevelComponent<T>(string? id = null) : VisualComponentBase<T>(id)
    where T : UITestPlainLevelComponent<T>, IUIComponentDefinition
{
    [UIComponentProperty(BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource, DefaultBindingMode = UIBindingMode.TwoWay, DefaultValue = null)]
    public int? Level { get; set; }
}

internal sealed class UITestPlainLevelComponent(string? id = null) : UITestPlainLevelComponent<UITestPlainLevelComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.write-check.plain";
}

internal sealed class UITestWriteCheckView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.write-check";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new UITestCheckedLevelComponent("checked").BindLevel(nameof(UITestWriteCheckController.Level)).BindNote(nameof(UITestWriteCheckController.Note)))
            .AddChild(new UITestCheckedLevelComponent("held-as-text").BindLevel(nameof(UITestWriteCheckController.LevelText)))
            .AddChild(new UITestPlainLevelComponent("plain").BindLevel(nameof(UITestWriteCheckController.Plain)))
            .AddChild(new ContainerComponent("split-host")
                .SetColumn(12, UIGridUnit.Auto())
                .AddChild(new TextComponent().SetTitle("left").SetPlacement(1, 1, 11, 1))
                .AddChild(new GridSplitterComponent("splitter").SetPlacement(12, 1, 1, 1).BindPosition(nameof(UITestWriteCheckController.Split)))
                .AddChild(new TextComponent().SetTitle("right").SetPlacement(13, 1, 12, 1))
            );
}

/// <summary>
/// A component holding the page's writes to its own two-way properties (<see cref="IClientWriteCheckComponent"/>): a value it does
/// not offer is refused and answered with the server's, and a component with no check takes what it always took.
/// </summary>
public sealed class UIClientWriteCheckTests
{
    private const string Route = "/write-check";

    [Fact]
    public async Task AValueTheComponentDoesNotOfferIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "checked", UITestCheckedLevelComponent.LevelProperty, 5);

        Assert.Equal(2, controller.Level);
        Assert.Equal(2, Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "checked", UITestCheckedLevelComponent.LevelProperty, 3);

        Assert.Equal(3, controller.Level);
    }

    [Fact]
    public async Task APropertyTheCheckDoesNotHoldIsWrittenAsBefore()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "checked", UITestCheckedLevelComponent.NoteProperty, "second");

        Assert.Equal("second", controller.Note);
    }

    // The controller holds the level as text, which would take any text: the check reads the value in the component's own type.
    [Fact]
    public async Task AValueOfNoKindThePropertyTakesIsRefusedWhateverHoldsIt()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "held-as-text", UITestCheckedLevelComponent.LevelProperty, "high");
        _ = await WriteAsync(testHost, resolution, "held-as-text", UITestCheckedLevelComponent.LevelProperty, "7");

        Assert.Equal("2", controller.LevelText);

        _ = await WriteAsync(testHost, resolution, "held-as-text", UITestCheckedLevelComponent.LevelProperty, "1");

        Assert.Equal("1", controller.LevelText);
    }

    [Fact]
    public async Task AComponentWithNoCheckTakesTheValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        ServerChangeSet written = await WriteAsync(testHost, resolution, "plain", UITestPlainLevelComponent.LevelProperty, 5);

        Assert.Equal(5, controller.Plain);
        Assert.Empty(written.Updates.OfType<ServerValueUIUpdate>());
    }

    [Fact]
    public async Task AGridSplittersPositionTakesAShareFromZeroToOneOrNullAndRefusesOutOfRangeOrNonFinite()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        ServerChangeSet belowZero = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, -0.2d);
        ServerChangeSet aboveOne = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, 1.2d);
        ServerChangeSet notANumber = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, double.NaN);
        ServerChangeSet infinite = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, double.PositiveInfinity);

        Assert.Equal(0.4d, controller.Split);
        Assert.Equal(0.4d, Assert.Single(belowZero.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal(0.4d, Assert.Single(aboveOne.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal(0.4d, Assert.Single(notANumber.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal(0.4d, Assert.Single(infinite.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, 0d);

        Assert.Equal(0d, controller.Split);

        _ = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, 0.6d);

        Assert.Equal(0.6d, controller.Split);

        _ = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, 1d);

        Assert.Equal(1d, controller.Split);

        _ = await WriteAsync(testHost, resolution, "splitter", GridSplitterComponent.PositionProperty, null);

        Assert.Null(controller.Split);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.Route<UITestWriteCheckView, UITestWriteCheckController>(Route));

    private static async Task<(RuntimeResolution Resolution, UITestWriteCheckController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestWriteCheckController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, UIProperty property, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), property), Value = value }] },
            TestContext.Current.CancellationToken
        );
}
