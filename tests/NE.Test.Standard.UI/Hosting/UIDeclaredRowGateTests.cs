using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestDeclaredRowController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Chosen { get; set; }

    [RecursiveMember]
    public partial string? ChosenBound { get; set; }

    [RecursiveMember]
    public partial string? ChosenStep { get; set; }

    [RecursiveMember]
    public partial string Note { get; set; } = "None";

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
    [
        new TextItem { Id = "open", Title = "Open" },
        new TextItem { Id = "off", Title = "Off", Enabled = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Entries { get; } =
    [
        new MenuItem { Id = "copy", Title = "Copy" },
        new MenuItem { Id = "paste", Title = "Paste", Enabled = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } = [new TabItem { Id = "t-1", Title = "One" }];

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void Clicked(string id)
        => Ran.Add($"{nameof(Clicked)} {id}");

    [UICommand]
    internal void Pressed(string id)
        => Ran.Add($"{nameof(Pressed)} {id}");

    [UICommand]
    internal void Pinged()
        => Ran.Add(nameof(Pinged));

    [UICommand]
    internal void Entry(string id)
        => Ran.Add($"{nameof(Entry)} {id}");

    [UICommand]
    internal void TabEntry(string entry, string id)
        => Ran.Add($"{nameof(TabEntry)} {entry} {id}");
}

/// <summary>
/// Rows the author declared on a list — one of them disabled — chosen and clicked; the same rows bound to the controller with a button
/// and a field in each; and a menu bound to the controller, whose entries wear templates by their kind.
/// </summary>
internal sealed class UITestDeclaredRowView : UIViewBase, IUIViewDefinition
{
    public const string PingEvent = "declared-ping";

    public static string ViewKey => "test.declared-rows";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("declared-list")
                .SetItems([new TextItem { Id = "a", Title = "A" }, new TextItem { Id = "b", Title = "B", Enabled = false }])
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestDeclaredRowController.Chosen))
                .SetTemplate(new DefaultTextTemplate(binds: true))
                .OnItemClick(nameof(UITestDeclaredRowController.Clicked), UIAction.ArgCurrentItemKey("id"))
            )
            .AddChild(new StepsComponent("declared-steps")
                .SetItems(
                [
                    new TextItem { Id = "plan", Title = "Plan" },
                    new TextItem { Id = "locked", Title = "Locked", CanSelect = false },
                    new TextItem { Id = "off", Title = "Off", Enabled = false }
                ])
                .BindSelectedKey(nameof(UITestDeclaredRowController.ChosenStep))
            )
            .AddChild(new ItemsViewComponent("bound-list")
                .BindItems(nameof(UITestDeclaredRowController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestDeclaredRowController.ChosenBound))
                .SetTemplate(new StackPanelComponent()
                    .AddChild(new ButtonComponent("bound-button").OnClick(nameof(UITestDeclaredRowController.Pressed), UIAction.ArgCurrentItemKey("id")))
                    .AddChild(new TextInputComponent("bound-note").BindValue(nameof(UITestDeclaredRowController.Note)))
                )
                .On(PingEvent, nameof(UITestDeclaredRowController.Pinged))
            )
            .AddChild(new MenuComponent("bound-menu")
                .BindItems(nameof(UITestDeclaredRowController.Entries))
                .OnItemClick(nameof(UITestDeclaredRowController.Entry), UIAction.ArgCurrentItemKey("id"))
            )
            .AddChild(new TabsViewComponent("declared-tabs")
                .BindItems(nameof(UITestDeclaredRowController.Tabs))
                .AddTabMenuEntries(
                    new MenuItem { Id = "archive", Title = "Archive" },
                    new MenuItem { Id = "purge", Title = "Purge", Enabled = false },
                    new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
                    CreateGroup()
                )
                .OnItemMenuEntry(nameof(UITestDeclaredRowController.TabEntry))
            );

    private static MenuItem CreateGroup()
    {
        MenuItem group = new() { Id = "share", Title = "Share" };

        group.Items.Add(new MenuItem { Id = "share-mail", Title = "Mail" });

        return group;
    }
}

/// <summary>
/// Rows the author declared are gated as the controller's are, read off the host by key; a key no row holds, on a host whose rows the
/// server holds, is a forged address — for a choice, a host's row event and an event raised in a row — and so is an address with
/// fewer keys than the rows its component stands in. A menu's entry, drawn by a template of its kind, answers to its own item.
/// </summary>
public sealed class UIDeclaredRowGateTests
{
    [Fact]
    public async Task AChoiceOfADisabledOrUnknownDeclaredRowIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "declared-list", ISelectedKeyComponent.SelectedKeyProperty, [], "b");

        Assert.Null(controller.Chosen);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "declared-list", ISelectedKeyComponent.SelectedKeyProperty, [], "z");

        Assert.Null(controller.Chosen);

        _ = await WriteAsync(testHost, resolution, "declared-list", ISelectedKeyComponent.SelectedKeyProperty, [], "a");

        Assert.Equal("a", controller.Chosen);
    }

    [Fact]
    public async Task AStepsStripTakesASelectableStepAndRefusesALockedDisabledOrUnknownOne()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        ServerChangeSet refusedLocked = await WriteAsync(testHost, resolution, "declared-steps", ISelectedKeyComponent.SelectedKeyProperty, [], "locked");
        ServerChangeSet refusedDisabled = await WriteAsync(testHost, resolution, "declared-steps", ISelectedKeyComponent.SelectedKeyProperty, [], "off");
        ServerChangeSet refusedUnknown = await WriteAsync(testHost, resolution, "declared-steps", ISelectedKeyComponent.SelectedKeyProperty, [], "missing");

        Assert.Null(controller.ChosenStep);
        _ = Assert.Single(refusedLocked.Updates.OfType<ServerValueUIUpdate>());
        _ = Assert.Single(refusedDisabled.Updates.OfType<ServerValueUIUpdate>());
        _ = Assert.Single(refusedUnknown.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "declared-steps", ISelectedKeyComponent.SelectedKeyProperty, [], "plan");

        Assert.Equal("plan", controller.ChosenStep);
    }

    [Fact]
    public async Task AClickOnADisabledOrUnknownDeclaredRowDoesNotRun()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Clicked), "b")).Refused);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Clicked), "z")).Refused);
        Assert.Empty(controller.Ran);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Clicked), "a")).Command.Success);
        Assert.Equal(["Clicked a"], controller.Ran);
    }

    [Fact]
    public async Task AChoiceOfARowTheControllerDoesNotHoldIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bound-list", ISelectedKeyComponent.SelectedKeyProperty, [], "gone");

        Assert.Null(controller.ChosenBound);

        _ = await WriteAsync(testHost, resolution, "bound-list", ISelectedKeyComponent.SelectedKeyProperty, [], "open");

        Assert.Equal("open", controller.ChosenBound);
    }

    /// <summary>A host's own event naming a row, and a button's in a row, are refused for a row the host does not hold.</summary>
    [Fact]
    public async Task AnEventNamingARowTheControllerDoesNotHoldIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Pinged), "gone")).Refused);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Pressed), "gone")).Refused);
        Assert.Empty(controller.Ran);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Pinged), "open")).Command.Success);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Pressed), "open")).Command.Success);
        Assert.Equal(["Pinged", "Pressed open"], controller.Ran);
    }

    [Fact]
    public async Task AnEventOrAWriteWithFewerKeysThanItsRowsIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.Pressed))).Refused);

        _ = await WriteAsync(testHost, resolution, "bound-note", IInputComponent.ValueProperty, [], "Forged");

        Assert.Equal("None", controller.Note);
        Assert.Empty(controller.Ran);

        _ = await WriteAsync(testHost, resolution, "bound-note", IInputComponent.ValueProperty, ["open"], "Typed");

        Assert.Equal("Typed", controller.Note);
    }

    [Fact]
    public async Task AMenuEntryThatIsDisabledOrNotThereDoesNotRun()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseEntryAsync(testHost, resolution, "paste")).Refused);
        Assert.True((await RaiseEntryAsync(testHost, resolution, "cut")).Refused);
        Assert.Empty(controller.Ran);

        Assert.True((await RaiseEntryAsync(testHost, resolution, "copy")).Command.Success);
        Assert.Equal(["Entry copy"], controller.Ran);
    }

    /// <summary>A tab menu's entry runs only as one its strip offers: a plain, enabled entry, at any depth — never a rule, a group or a key it lacks.</summary>
    [Fact]
    public async Task ATabMenuEntryTheStripDoesNotOfferDoesNotRun()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestDeclaredRowController controller) = await AttachAsync(testHost);

        foreach (var entry in new[] { "purge", "rule", "share", "missing", "tabs:close" })
            Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.TabEntry), "t-1", entry)).Refused, entry);

        Assert.Empty(controller.Ran);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.TabEntry), "t-1", "archive")).Command.Success);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestDeclaredRowController.TabEntry), "t-1", "share-mail")).Command.Success);
        Assert.Equal(["TabEntry archive t-1", "TabEntry share-mail t-1"], controller.Ran);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestDeclaredRowView, UITestDeclaredRowController>("/declared-rows"));

    private static async Task<(RuntimeResolution Resolution, UITestDeclaredRowController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/declared-rows", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestDeclaredRowController>(resolution.Runtime!.Controller));
    }

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
        => testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id, DynamicParameters = dynamicParameters }, TestContext.Current.CancellationToken);

    /// <summary>A click on a plain entry: raised on the root of the menu's template for its kind, as the page raises it.</summary>
    private static Task<UICommandExecutionResult> RaiseEntryAsync(UITestHost testHost, RuntimeResolution resolution, string key)
    {
        UIComponentId root = resolution.CompiledView.Graph.GetRequiredSlot(resolution.CompiledView.Graph.GetRequiredComponentId("bound-menu"), UIComponentSlotKind.Template).RootComponentId;
        CompiledUIEvent click = resolution.CompiledView.Events.All.Single(candidate => candidate.Address.ComponentId == root);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = click.Id, DynamicParameters = [key] }, TestContext.Current.CancellationToken);
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, UIProperty property, object?[] dynamicParameters, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), property, dynamicParameters), Value = value }] },
            TestContext.Current.CancellationToken
        );
}
