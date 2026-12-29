using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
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

    [RecursiveMember]
    public partial string? AvatarUrl { get; set; } = "/img/avatar.png";

    [RecursiveMember]
    public partial string? AvatarSelectionId { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? AvatarSelectionIds { get; set; }

    [RecursiveMember]
    public partial string? ShelfUrl { get; set; } = "/img/shelf.png";

    [RecursiveMember]
    public partial string? ShelfSelectionId { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ShelfSelectionIds { get; set; }

    [RecursiveMember]
    public partial string? PaneOrder { get; set; } = "chat,tasks";

    [RecursiveMember]
    public partial DateOnly? PickedDay { get; set; } = new DateOnly(2026, 9, 10);

    [RecursiveMember]
    public partial DateOnly? PickedEndDay { get; set; } = new DateOnly(2026, 9, 14);

    [RecursiveMember]
    public partial bool? Pinned { get; set; } = true;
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
            )
            .AddChild(new ImageInputComponent("single-avatar")
                .SetVariant(UIImageInputVariant.Avatar)
                .BindValue(nameof(UITestWriteCheckController.AvatarUrl))
                .BindSelectionId(nameof(UITestWriteCheckController.AvatarSelectionId))
                .BindSelectionIds(nameof(UITestWriteCheckController.AvatarSelectionIds))
            )
            .AddChild(new FileInputComponent("file-shelf")
                .SetVariant(UIFileInputVariant.Tiles)
                .BindValue(nameof(UITestWriteCheckController.ShelfUrl))
                .BindSelectionId(nameof(UITestWriteCheckController.ShelfSelectionId))
                .BindSelectionIds(nameof(UITestWriteCheckController.ShelfSelectionIds))
            )
            .AddChild(new PaneContainerComponent("panes")
                .BindLayout(nameof(UITestWriteCheckController.PaneOrder))
                .AddPane("chat", new UIGridPlacement(1, 1, 12, 1), new TextComponent().SetTitle("Chat"))
                .AddPane("tasks", new UIGridPlacement(13, 1, 12, 1), new TextComponent().SetTitle("Tasks"))
            )
            .AddChild(new CalendarComponent("calendar")
                .SetIsRange(true)
                .BindValue(nameof(UITestWriteCheckController.PickedDay))
                .BindEndValue(nameof(UITestWriteCheckController.PickedEndDay))
            )
            .AddChild(new ButtonComponent("toggle-btn")
                .SetTitle("Pin")
                .BindPressed(nameof(UITestWriteCheckController.Pinned))
            );
}

/// <summary>
/// A component holding the page's writes to its own two-way properties (<see cref="IClientWriteCheckComponent"/>): a value it does
/// not offer is refused and answered with the server's, and a component with no check takes what it always took.
/// </summary>
public sealed class UIClientWriteCheckTests
{
    private const string Route = "/write-check";

    private static readonly string[] SingleHandle = ["sel-1"];
    private static readonly string[] BlankShelfHandles = ["sel-1", " "];
    private static readonly string[] ValidShelfHandles = ["sel-1", "sel-2"];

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

    [Fact]
    public async Task FileAndImagePickersRefuseDisplayValueAndVariantMismatchedSelectionHandles()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        ServerChangeSet forgedUrl = await WriteAsync(testHost, resolution, "single-avatar", IInputComponent.ValueProperty, "https://attacker.example/x.png");
        Assert.Equal("/img/avatar.png", controller.AvatarUrl);
        Assert.Equal("/img/avatar.png", Assert.Single(forgedUrl.Updates.OfType<ServerValueUIUpdate>()).Value);

        ServerChangeSet wrongListHandle = await WriteAsync(testHost, resolution, "single-avatar", IFilePickerInputComponent.SelectionIdsProperty, SingleHandle);
        Assert.Null(controller.AvatarSelectionIds);
        _ = Assert.Single(wrongListHandle.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "single-avatar", IFilePickerInputComponent.SelectionIdProperty, "sel-1");
        Assert.Equal("sel-1", controller.AvatarSelectionId);

        ServerChangeSet forgedShelfValue = await WriteAsync(testHost, resolution, "file-shelf", IInputComponent.ValueProperty, "bundle.zip");
        Assert.Equal("/img/shelf.png", controller.ShelfUrl);
        _ = Assert.Single(forgedShelfValue.Updates.OfType<ServerValueUIUpdate>());

        ServerChangeSet wrongSingleHandle = await WriteAsync(testHost, resolution, "file-shelf", IFilePickerInputComponent.SelectionIdProperty, "sel-1");
        Assert.Null(controller.ShelfSelectionId);
        _ = Assert.Single(wrongSingleHandle.Updates.OfType<ServerValueUIUpdate>());

        ServerChangeSet blankShelfHandle = await WriteAsync(testHost, resolution, "file-shelf", IFilePickerInputComponent.SelectionIdsProperty, BlankShelfHandles);
        Assert.Null(controller.ShelfSelectionIds);
        _ = Assert.Single(blankShelfHandle.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "file-shelf", IFilePickerInputComponent.SelectionIdsProperty, ValidShelfHandles);
        Assert.Equal(["sel-1", "sel-2"], controller.ShelfSelectionIds);
    }

    [Fact]
    public async Task PaneContainerCalendarAndToggleButtonRefuseMalformedWrites()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWriteCheckController controller) = await AttachAsync(testHost);

        foreach (var badLayout in new[] { "", "chat", "chat,chat", "chat,unknown", "chat,tasks,extra" })
        {
            ServerChangeSet refusedLayout = await WriteAsync(testHost, resolution, "panes", PaneContainerComponent.LayoutProperty, badLayout);
            Assert.Equal("chat,tasks", controller.PaneOrder);
            Assert.Equal("chat,tasks", Assert.Single(refusedLayout.Updates.OfType<ServerValueUIUpdate>()).Value);
        }

        _ = await WriteAsync(testHost, resolution, "panes", PaneContainerComponent.LayoutProperty, "tasks,chat");
        Assert.Equal("tasks,chat", controller.PaneOrder);

        _ = await WriteAsync(testHost, resolution, "panes", PaneContainerComponent.LayoutProperty, null);
        Assert.Null(controller.PaneOrder);

        ServerChangeSet clearedCalendar = await WriteAsync(testHost, resolution, "calendar", IInputComponent.ValueProperty, null);
        Assert.Equal(new DateOnly(2026, 9, 10), controller.PickedDay);
        _ = Assert.Single(clearedCalendar.Updates.OfType<ServerValueUIUpdate>());

        // Range calendar's first click legitimately clears EndValue while setting a valid start day.
        _ = await WriteAsync(testHost, resolution, "calendar", IPeriodInputComponent.EndValueProperty, null);
        Assert.Null(controller.PickedEndDay);

        _ = await WriteAsync(testHost, resolution, "calendar", IInputComponent.ValueProperty, "2026-09-12");
        Assert.Equal(new DateOnly(2026, 9, 12), controller.PickedDay);

        ServerChangeSet clearedToggle = await WriteAsync(testHost, resolution, "toggle-btn", ButtonComponent.PressedProperty, null);
        Assert.Equal(true, controller.Pinned);
        Assert.Equal(true, Assert.Single(clearedToggle.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "toggle-btn", ButtonComponent.PressedProperty, false);
        Assert.Equal(false, controller.Pinned);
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
