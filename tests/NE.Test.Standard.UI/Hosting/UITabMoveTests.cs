using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A tab dropped or pinned tells the server where it goes, and the server writes the orders the strip sorts on — refusing a drag of
/// a tab that may not be dragged, and every order the page writes itself.
/// </summary>
public sealed class UITabMoveTests
{
    [Fact]
    public async Task ADroppedTabTakesAnOrderBetweenItsNewNeighbours()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0);

            Assert.True(result.Command.Success);
            Assert.Equal([1d, 2d, 0d], controller.Tabs.Select(static tab => tab.Order!.Value));
        }
    }

    /// <summary>A tab with no order sorts ahead of any number, so no order of the moved tab's own keeps it before one: the strip is numbered.</summary>
    [Fact]
    public async Task ATabMovedInAStripWithoutOrdersNumbersTheStrip()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(null, null, null);

        using (testHost)
        {
            _ = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0);

            Assert.Equal([1d, 2d, 0d], controller.Tabs.Select(static tab => tab.Order!.Value));
        }
    }

    [Fact]
    public async Task ATabThatMayNotBeDraggedIsNotMoved()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            controller.Tabs[2].CanDrag = false;

            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0);

            Assert.False(result.Command.Success);
            Assert.True(result.Refused);
            Assert.Equal(3d, controller.Tabs[2].Order);
        }
    }

    /// <summary>A pin is the reader's to make whether or not the tab may be dragged: the tab goes right after the last pinned one.</summary>
    [Fact]
    public async Task APinnedTabGoesAfterTheLastPinnedOneEvenUndraggable()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            controller.Tabs[0].Pinned = true;
            controller.Tabs[2].CanDrag = false;

            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "c");

            Assert.True(result.Command.Success);
            Assert.True(controller.Tabs[2].Pinned);
            Assert.Equal(1.5d, controller.Tabs[2].Order);
        }
    }

    /// <summary>A stale or forged page drags a pinned tab: refused, as the page itself refuses the drag.</summary>
    [Fact]
    public async Task APinnedTabIsNotMovedByADrop()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            controller.Tabs[0].Pinned = true;

            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "a", 2);

            Assert.False(result.Command.Success);
            Assert.True(result.Refused);
            Assert.Equal(1d, controller.Tabs[0].Order);
        }
    }

    /// <summary>An unpinned tab dropped among the pinned ones lands right after the last of them: the pinned tabs stay the head.</summary>
    [Fact]
    public async Task ATabDroppedAmongThePinnedOnesLandsAfterThem()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            controller.Tabs[0].Pinned = true;
            controller.Tabs[1].Pinned = true;

            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0);

            Assert.True(result.Command.Success);
            Assert.Equal(3d, controller.Tabs[2].Order);
        }
    }

    [Fact]
    public async Task APagesOwnWriteOfATabsOrderIsRefused()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            CompiledUIBinding order = Assert.Single(resolution.CompiledView.Bindings.All, static binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && binding.Address.Property == TabItemComponent.OrderProperty);

            ServerChangeSet answer = await testHost.Host.ProcessChangeSetAsync(
                resolution.Handle,
                new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(order.Address.Component.Id, order.Address.Property, ["c"]), Value = 0d }] },
                TestContext.Current.CancellationToken
            );

            Assert.Equal(3d, controller.Tabs[2].Order);
            _ = Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>());
        }
    }

    [Fact]
    public async Task APagesOwnWriteOfATabsPinIsRefused()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            CompiledUIBinding pin = Assert.Single(resolution.CompiledView.Bindings.All, static binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && binding.Address.Property == TabItemComponent.PinnedProperty);

            ServerChangeSet answer = await testHost.Host.ProcessChangeSetAsync(
                resolution.Handle,
                new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(pin.Address.Component.Id, pin.Address.Property, ["c"]), Value = true }] },
                TestContext.Current.CancellationToken
            );

            Assert.NotEqual(true, controller.Tabs[2].Pinned);
            _ = Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>());
        }
    }

    [Fact]
    public async Task APinInPlaceStillWritesThePin()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            UICommandExecutionResult pinned = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "a");

            Assert.True(pinned.Command.Success);
            Assert.True(controller.Tabs[0].Pinned);
            Assert.Equal(1d, controller.Tabs[0].Order);

            UICommandExecutionResult unpinned = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "a");

            Assert.True(unpinned.Command.Success);
            Assert.False(controller.Tabs[0].Pinned);
            Assert.Equal(1d, controller.Tabs[0].Order);
        }
    }

    [Fact]
    public async Task ATabPinIsRefusedWhenTheTabMenuDoesNotOfferPin()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestUnpinnableTabsView, UITestUndraggableTabsController>("/unpinnable-tabs"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/unpinnable-tabs", "tab-1");
        UITestUndraggableTabsController controller = Assert.IsType<UITestUndraggableTabsController>(resolution.Runtime!.Controller);

        UICommandExecutionResult placed = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "b");

        Assert.True(placed.Refused);
        Assert.NotEqual(true, controller.Tabs[1].Pinned);
        Assert.Equal(4d, controller.Tabs[1].Order);

        UICommandExecutionResult forgedKey = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, 1);

        Assert.True(forgedKey.Refused);
    }

    /// <summary>A tab is named by its key: a number in its place would reach a tab by its place, past its item's own word.</summary>
    [Fact]
    public async Task ATabNamedByItsPlaceIsRefused()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3);

        using (testHost)
        {
            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, 2, 0);

            Assert.False(result.Command.Success);
            Assert.True(result.Refused);
            Assert.Equal(3d, controller.Tabs[2].Order);
        }
    }

    /// <summary>The framework's own tab commands pass the application's command filters as a controller's command does.</summary>
    [Fact]
    public async Task ATabsMovePassesTheApplicationsCommandFilters()
    {
        UITestRecordingCommandFilter filter = new(refuse: false);
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3, application => _ = application.AddCommandFilter(filter));

        using (testHost)
        {
            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0);

            Assert.True(result.Command.Success);
            Assert.Equal([UIBuiltInCommands.MoveTab], filter.Commands);
            Assert.Equal(0d, controller.Tabs[2].Order);
        }
    }

    [Fact]
    public async Task ATabsPinACommandFilterRefusesIsNotMade()
    {
        UITestRecordingCommandFilter filter = new(refuse: true);
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(1, 2, 3, application => _ = application.AddCommandFilter(filter));

        using (testHost)
        {
            UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "c");

            Assert.False(result.Command.Success);
            Assert.True(result.Refused);
            Assert.Equal(3d, controller.Tabs[2].Order);
        }
    }

    /// <summary>A filter the controller declares holds for the framework's own tab commands, as for every command the controller runs.</summary>
    [Fact]
    public async Task ATabsPinTheControllersFilterRefusesIsNotMade()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestFilteredTabsView, UITestFilteredTabsController>("/filtered-tabs"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/filtered-tabs", "tab-1");
        UITestFilteredTabsController controller = Assert.IsType<UITestFilteredTabsController>(resolution.Runtime!.Controller);

        UICommandExecutionResult result = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "b");

        Assert.True(result.Refused);
        Assert.Equal(2d, controller.Tabs[1].Order);
    }

    [Fact]
    public async Task ATabMovesWhenTheIndexArrivesAsUInt64OrWholeDecimalAndRefusesFractionalDecimal()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(2, 4, 6);

        using (testHost)
        {
            UICommandExecutionResult byUInt64 = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "c", 0UL);
            Assert.True(byUInt64.Command.Success);
            Assert.Equal(1d, controller.Tabs[2].Order);

            UICommandExecutionResult byWholeDecimal = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "a", 2m);
            Assert.True(byWholeDecimal.Command.Success);
            Assert.Equal(5d, controller.Tabs[0].Order);

            UICommandExecutionResult fractional = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "b", 0.4m);
            Assert.False(fractional.Command.Success);
            Assert.Equal(4d, controller.Tabs[1].Order);
        }
    }

    [Fact]
    public async Task ATabMoveIsRefusedWhenTheHostIsNotDraggableWhilePinningStaysOpen()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestUndraggableTabsView, UITestUndraggableTabsController>("/undraggable-tabs"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/undraggable-tabs", "tab-1");
        UITestUndraggableTabsController controller = Assert.IsType<UITestUndraggableTabsController>(resolution.Runtime!.Controller);

        UICommandExecutionResult moved = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, "b", 0);
        Assert.True(moved.Refused);
        Assert.Equal(4d, controller.Tabs[1].Order);

        UICommandExecutionResult placed = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "b");
        Assert.False(placed.Refused);
        Assert.True(placed.Command.Success);
        Assert.Equal(1d, controller.Tabs[1].Order);
    }

    [Fact]
    public async Task AnUnpinnedTabWithoutOrderStandsAfterAPinnedOneAndTakesItsPlaceWhenPinned()
    {
        await using UITestApp app = UITestApp.Create<UITestTabsStartup>();
        UITestPage page = await app.OpenAsync("/undraggable-tabs", cancellationToken: TestContext.Current.CancellationToken);
        UITestUndraggableTabsController controller = page.Controller<UITestUndraggableTabsController>();

        controller.Tabs.Clear();
        controller.Tabs.Add(new TabItem { Id = "unpinned", Title = "Unpinned", Order = null });
        controller.Tabs.Add(new TabItem { Id = "pinned", Title = "Pinned", Pinned = true, Order = 10 });
        controller.Tabs.Add(new TabItem { Id = "tail", Title = "Tail", Order = 20 });
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["pinned", "unpinned", "tail"], page.Component("undraggable-tabs").Rows.Select(static row => row.Key));
    }

    [Fact]
    public async Task ATabPinAcrossAnUnorderedUnpinnedNeighbourRenumbersTheStrip()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(null, 10, 20);

        using (testHost)
        {
            controller.Tabs[1].Pinned = true;
            _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

            UICommandExecutionResult placed = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "c");

            Assert.True(placed.Command.Success);
            Assert.True(controller.Tabs[2].Pinned);
            Assert.True(controller.Tabs[1].Order < controller.Tabs[2].Order);
            Assert.True(controller.Tabs[2].Order < controller.Tabs[0].Order);
        }
    }

    [Fact]
    public async Task ATabPinWithoutAWritablePinnedBindingLeavesOrdersUntouched()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestUnboundPinTabsView, UITestUndraggableTabsController>("/unbound-pin-tabs"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/unbound-pin-tabs", "tab-1");
        UITestUndraggableTabsController controller = Assert.IsType<UITestUndraggableTabsController>(resolution.Runtime!.Controller);

        UICommandExecutionResult placed = await RaiseAsync(testHost, resolution, UIBuiltInCommands.PlaceTab, "b");

        Assert.True(placed.Command.Success);
        Assert.False(controller.Tabs[1].Pinned);
        Assert.Equal(2d, controller.Tabs[0].Order);
        Assert.Equal(4d, controller.Tabs[1].Order);
    }

    [Fact]
    public async Task RepeatedAdjacentTabMovesRenumberTheStripWhenMidpointPrecisionExhausts()
    {
        (UITestHost testHost, RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(0, 1, 2);

        using (testHost)
        {
            for (var step = 0; step < 60; step++)
            {
                var movedKey = controller.Tabs
                    .OrderBy(static tab => tab.Order)
                    .Last()
                    .Id;

                UICommandExecutionResult moved = await RaiseAsync(testHost, resolution, UIBuiltInCommands.MoveTab, movedKey, 1);

                Assert.True(moved.Command.Success);

                double[] ordered = [.. controller.Tabs.Select(static tab => tab.Order!.Value).OrderBy(static order => order)];

                Assert.True(ordered[0] < ordered[1]);
                Assert.True(ordered[1] < ordered[2]);
            }
        }
    }

    private static async Task<(UITestHost TestHost, RuntimeResolution Resolution, UIHostRuntimeScenarioController Controller)> AttachAsync(double? a, double? b, double? c, Action<UIApplicationBuilder>? configureApplication = null)
    {
        UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureApplication);
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-tabs-view", "tab-1").ConfigureAwait(false);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Tabs.Add(new TabItem { Id = "a", Title = "A", Order = a });
        controller.Tabs.Add(new TabItem { Id = "b", Title = "B", Order = b });
        controller.Tabs.Add(new TabItem { Id = "c", Title = "C", Order = c });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken).ConfigureAwait(false);

        return (testHost, resolution, controller);
    }

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
    {
        CompiledUIEvent raised = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = raised.Id, DynamicParameters = dynamicParameters }, TestContext.Current.CancellationToken);
    }
}

/// <summary>An application's command filter that notes every command it sees, and may stop each as a refusal.</summary>
internal sealed class UITestRecordingCommandFilter(bool refuse) : IUICommandFilter
{
    public List<string> Commands { get; } = [];

    public Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        Commands.Add(context.Command.Name);

        return refuse ? throw new UnauthorizedAccessException($"'{context.Command.Name}' is refused by the filter.") : next();
    }
}

/// <summary>A controller's own filter turning away every command the framework runs for itself.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class UITestRefuseFrameworkCommandsAttribute : Attribute, IUICommandFilter
{
    public Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        return context.Command.Name.StartsWith("ui:", StringComparison.Ordinal) ? throw new UnauthorizedAccessException($"'{context.Command.Name}' is not this controller's.") : next();
    }
}

[UITestRefuseFrameworkCommands]
internal sealed partial class UITestFilteredTabsController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "a", Title = "A", Order = 1 },
        new TabItem { Id = "b", Title = "B", Order = 2 }
    ];
}

internal sealed class UITestFilteredTabsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filtered-tabs";

    protected override IVisualComponent CreateContent()
        => new TabsViewComponent("filtered-tabs").BindItems(nameof(UITestFilteredTabsController.Tabs)).SetTabMenuEntries(UITabMenuEntries.Pin);
}

internal sealed partial class UITestUndraggableTabsController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "a", Title = "A", Order = 2 },
        new TabItem { Id = "b", Title = "B", Order = 4 }
    ];
}

internal sealed class UITestUndraggableTabsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.undraggable-tabs";

    protected override IVisualComponent CreateContent()
        => new TabsViewComponent("undraggable-tabs").BindItems(nameof(UITestUndraggableTabsController.Tabs)).SetTabMenuEntries(UITabMenuEntries.Pin);
}

internal sealed class UITestUnpinnableTabsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.unpinnable-tabs";

    protected override IVisualComponent CreateContent()
        => new TabsViewComponent("unpinnable-tabs").BindItems(nameof(UITestUndraggableTabsController.Tabs)).SetTabMenuEntries(UITabMenuEntries.Close);
}

internal sealed class UITestUnboundPinTabsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.unbound-pin-tabs";

    protected override IVisualComponent CreateContent()
        => new TabsViewComponent("unbound-pin-tabs")
            .BindItems(nameof(UITestUndraggableTabsController.Tabs))
            .SetTabMenuEntries(UITabMenuEntries.Pin)
            .SetTemplate(new TabItemComponent()
                .ConfigureDefaultCaption(static caption => _ = caption.BindTitle(nameof(TabItem.Title), UIBindingScope.Relative))
                .BindOrder(nameof(TabItem.Order), UIBindingScope.Relative)
            );
}

internal sealed class UITestTabsStartup : UIStartupBase
{
    protected override void ConfigureApplication(UIApplicationBuilder application)
        => _ = application.Route<UITestUndraggableTabsView, UITestUndraggableTabsController>("/undraggable-tabs");
}
