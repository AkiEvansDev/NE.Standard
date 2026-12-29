using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A row holding a strip of its own, whose second tab is disabled.</summary>
internal sealed partial class UITestTabGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    public string Kind { get; init; } = "plain";

    [RecursiveMember]
    public partial bool IsOpen { get; set; } = true;

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "open", Title = "Open" },
        new TabItem { Id = "shut", Title = "Shut", Enabled = false }
    ];
}

internal sealed partial class UITestRowKeyController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "free", Title = "Free" },
        new TabItem { Id = "held", Title = "Held", CanRemove = false, CanRename = false },
        new TabItem { Id = "off", Title = "Off", Enabled = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestTabGroup> Groups { get; } = [new UITestTabGroup("g-1"), new UITestTabGroup("g-2") { Kind = "flyout" }];

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void RenameTab(string id)
        => Ran.Add($"{nameof(RenameTab)} {id}");

    [UICommand]
    internal void MenuEntry(string entry, string id)
        => Ran.Add($"{nameof(MenuEntry)} {entry} {id}");

    [UICommand]
    internal void NestedMenuEntry(string entry, string id)
        => Ran.Add($"Nested {entry} {id}");

    [UICommand]
    internal void Ping()
        => Ran.Add(nameof(Ping));
}

/// <summary>
/// A strip whose second tab may not be renamed and third is disabled, with an entry of its own in the tab menu and an event of its own
/// naming a tab; and a strip standing in each row of a list, with its own entry.
/// </summary>
internal sealed class UITestRowKeyView : UIViewBase, IUIViewDefinition
{
    public const string PingEvent = "row-ping";

    public static string ViewKey => "test.row-keys";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TabsViewComponent("row-key-tabs")
                .BindItems(nameof(UITestRowKeyController.Tabs))
                .SetRenamable(true)
                .OnItemRenameWithItemKey(nameof(UITestRowKeyController.RenameTab))
                .AddTabMenuEntries(new MenuItem { Id = "archive", Title = "Archive" })
                .OnItemMenuEntry(nameof(UITestRowKeyController.MenuEntry))
                .On(PingEvent, nameof(UITestRowKeyController.Ping))
            )
            .AddChild(new ItemsViewComponent("row-key-groups")
                .BindItems(nameof(UITestRowKeyController.Groups))
                .SetTemplateKeyProperty(nameof(UITestTabGroup.Kind))
                .SetTemplate(new TabsViewComponent("row-key-nested")
                    .BindItems(nameof(UITestTabGroup.Tabs), UIBindingScope.Relative)
                    .AddTabMenuEntries(new MenuItem { Id = "archive", Title = "Archive" })
                    .OnItemMenuEntry(nameof(UITestRowKeyController.NestedMenuEntry))
                )
                .AddTemplateVariant("flyout", new FlyoutComponent("row-key-flyout")
                    .BindIsOpen(nameof(UITestTabGroup.IsOpen), UIBindingScope.Relative)
                    .SetAnchor(new TextComponent().SetTitle("More"))
                    .SetContent(new ContainerComponent())
                )
            );
}

/// <summary>
/// A row is named by its key, a text: a number in its place would reach a row by its place, past every gate read by key — a write,
/// a row's own event and its host's are refused for it.
/// </summary>
public sealed class UIRowKeyGateTests
{
    [Fact]
    public async Task ARenameWrittenToARowNamedByItsPlaceIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, TabRoot(resolution), TabItemComponent.RenamedTitleProperty, [1], "Forged");

        Assert.Equal("Held", controller.Tabs[1].Title);
        Assert.Empty(refused.Updates);

        _ = await WriteAsync(testHost, resolution, TabRoot(resolution), TabItemComponent.RenamedTitleProperty, ["free"], "Renamed");

        Assert.Equal("Renamed", controller.Tabs[0].Title);
    }

    [Fact]
    public async Task ClosingAFlyoutInARowNamedByItsPlaceOrUnwornVariantIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);
        UIComponentId flyoutId = resolution.CompiledView.Graph.GetRequiredComponentId("row-key-flyout");

        ServerChangeSet indexedClose = await WriteAsync(testHost, resolution, flyoutId, IOpenableComponent.IsOpenProperty, [1], false);
        Assert.Empty(indexedClose.Updates);
        Assert.True(controller.Groups[1].IsOpen);

        ServerChangeSet unwornClose = await WriteAsync(testHost, resolution, flyoutId, IOpenableComponent.IsOpenProperty, ["g-1"], false);
        _ = Assert.Single(unwornClose.Updates.OfType<ServerValueUIUpdate>());
        Assert.True(controller.Groups[0].IsOpen);

        _ = await WriteAsync(testHost, resolution, flyoutId, IOpenableComponent.IsOpenProperty, ["g-2"], false);
        Assert.False(controller.Groups[1].IsOpen);
    }

    [Fact]
    public async Task ARowsOwnEventNamingItsRowByItsPlaceIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);

        UICommandExecutionResult refused = await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.RenameTab), 0);

        Assert.True(refused.Refused);
        Assert.Empty(controller.Ran);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.RenameTab), "free")).Command.Success);
    }

    [Fact]
    public async Task AHostsEventNamingARowByItsPlaceIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);

        UICommandExecutionResult refused = await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.Ping), 1);

        Assert.True(refused.Refused);
        Assert.Empty(controller.Ran);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.Ping), "free")).Command.Success);
        Assert.Equal([nameof(UITestRowKeyController.Ping)], controller.Ran);
    }

    /// <summary>An entry of a tab's menu is the tab's as its own events are: a disabled tab, or one named by its place, takes none.</summary>
    [Fact]
    public async Task ATabMenuEntryOnADisabledTabOrOneNamedByItsPlaceIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.MenuEntry), "off", "archive")).Refused);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.MenuEntry), 0, "archive")).Refused);
        Assert.Empty(controller.Ran);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.MenuEntry), "free", "archive")).Command.Success);
        Assert.Equal(["MenuEntry archive free"], controller.Ran);
    }

    /// <summary>A strip standing in a row names its tab whole — the row's key, then the tab's — and is gated as a top-level one is.</summary>
    [Fact]
    public async Task ANestedStripsMenuEntryOnADisabledTabOrOneNamedByItsPlaceIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestRowKeyController controller) = await AttachAsync(testHost);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.NestedMenuEntry), "g-1", "shut", "archive")).Refused);
        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.NestedMenuEntry), "g-1", 1, "archive")).Refused);
        Assert.Empty(controller.Ran);

        Assert.True((await RaiseAsync(testHost, resolution, nameof(UITestRowKeyController.NestedMenuEntry), "g-1", "open", "archive")).Command.Success);
        Assert.Equal(["Nested archive open"], controller.Ran);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestRowKeyView, UITestRowKeyController>("/row-keys"));

    private static async Task<(RuntimeResolution Resolution, UITestRowKeyController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/row-keys", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestRowKeyController>(resolution.Runtime!.Controller));
    }

    private static UIComponentId TabRoot(RuntimeResolution resolution)
        => resolution.CompiledView.Graph.GetRequiredSlot(resolution.CompiledView.Graph.GetRequiredComponentId("row-key-tabs"), UIComponentSlotKind.Template).RootComponentId;

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
        => testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id, DynamicParameters = dynamicParameters }, TestContext.Current.CancellationToken);

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, UIComponentId componentId, UIProperty property, object?[] dynamicParameters, object? value)
        => testHost.Host.ProcessChangeSetAsync(resolution.Handle, new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(componentId, property, dynamicParameters), Value = value }] }, TestContext.Current.CancellationToken);
}
