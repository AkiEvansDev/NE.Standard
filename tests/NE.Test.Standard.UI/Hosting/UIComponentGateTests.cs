using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestGateController : UIControllerBase
{
    [RecursiveMember]
    public partial string Name { get; set; } = "Saved";

    [RecursiveMember]
    public partial string Note { get; set; } = "Fixed";

    [RecursiveMember]
    public partial bool CanEdit { get; set; } = true;

    [RecursiveMember]
    public partial bool IsBusy { get; set; }

    [RecursiveMember]
    public partial string? Chosen { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ChosenMany { get; set; }

    [RecursiveMember]
    public partial bool DetailsOpen { get; set; }

    [RecursiveMember]
    public partial string Attached { get; set; } = "None";

    [RecursiveMember]
    public partial string Revealed { get; set; } = "None";

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
    [
        new TextItem { Id = "open" },
        new TextItem { Id = "off", Enabled = false },
        new TextItem { Id = "fixed", CanSelect = false }
    ];

    public int Saves { get; private set; }

    public string? Picked { get; private set; }

    [UICommand]
    internal void Save()
        => Saves++;

    [UICommand]
    internal void Pick(TextItem item)
        => Picked = item.Id;
}

internal sealed class UITestGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("gate-name").BindValue(nameof(UITestGateController.Name)).BindEnabled(nameof(UITestGateController.CanEdit)))
            .AddChild(new TextInputComponent("gate-note").BindValue(nameof(UITestGateController.Note)).SetIsReadOnly(true))
            .AddChild(new ButtonComponent("gate-save").OnClick(nameof(UITestGateController.Save)).BindLoading(nameof(UITestGateController.IsBusy)))
            .AddChild(new ContainerComponent("gate-panel")
                .BindEnabled(nameof(UITestGateController.CanEdit))
                .AddChild(new ButtonComponent("gate-inner").OnClick(nameof(UITestGateController.Save)))
            )
            .AddChild(new ContainerComponent("gate-folded")
                .SetVisibility(UIVisibility.Collapsed)
                .AddChild(new TextInputComponent("gate-attached").BindValue(nameof(UITestGateController.Attached)))
            )
            .AddChild(new ButtonComponent("gate-reveal"))
            .AddChild(new ContainerComponent("gate-revealed")
                .SetVisibility(UIVisibility.Collapsed)
                .InteractOn("gate-reveal", EventNames.Click, IVisualComponent.VisibilityProperty, UIVisibility.Visible)
                .AddChild(new TextInputComponent("gate-revealed-name").BindValue(nameof(UITestGateController.Revealed)).SetEnabled(false).InteractOn("gate-reveal", EventNames.Click, IVisualComponent.EnabledProperty, true))
                .AddChild(new ButtonComponent("gate-revealed-save").OnClick(nameof(UITestGateController.Save)))
            )
            .AddChild(new ItemsViewComponent("gate-rows")
                .BindItems(nameof(UITestGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestGateController.Chosen))
                .SetTemplate(new DefaultTextTemplate(binds: true))
            )
            .AddChild(new ItemsViewComponent("gate-many")
                .BindItems(nameof(UITestGateController.Rows))
                .SetSelectionMode(UISelectionMode.Many)
                .BindSelectedKeys(nameof(UITestGateController.ChosenMany))
                .SetTemplate(new DefaultTextTemplate(binds: true))
            )
            .AddChild(new ItemsViewComponent("gate-buttons")
                .BindItems(nameof(UITestGateController.Rows))
                .SetTemplate(new DefaultButtonTemplate(binds: true).OnClick(nameof(UITestGateController.Pick), UIAction.ArgCurrentItem("item")))
            )
            .AddChild(new FlyoutComponent("gate-details").BindIsOpen(nameof(UITestGateController.DetailsOpen)));
}

/// <summary>A row holding a list of its own, as #106's nested items view does.</summary>
internal sealed partial class UITestHostSwitchGateController : UIControllerBase
{
    [RecursiveMember]
    public partial string? ChosenStaticTab { get; set; } = "a";

    [RecursiveMember]
    public partial string? ChosenTabView { get; set; } = "free";

    [RecursiveMember]
    public partial string? ChosenStep { get; set; } = "a";

    [RecursiveMember]
    public partial string? ChosenButton { get; set; } = "a";

    [RecursiveMember]
    public partial string? ChosenOne { get; set; } = "free";

    [RecursiveMember]
    public partial string? ChosenInteraction { get; set; } = "free";

    [RecursiveMember]
    public partial string? ModeNoneKey { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ModeNoneKeys { get; set; }

    [RecursiveMember]
    public partial string? ModeOneKey { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ModeOneKeys { get; set; }

    [RecursiveMember]
    public partial string? ModeManyKey { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ModeManyKeys { get; set; }

    [RecursiveMember]
    public partial UISelectionMode Mode { get; set; } = UISelectionMode.None;

    [RecursiveMember]
    public partial string? ModeBoundKey { get; set; }

    [RecursiveMember]
    public partial IReadOnlyList<string>? ModeBoundKeys { get; set; }

    [RecursiveMember]
    public partial string? ModeInteractionKey { get; set; }

    [RecursiveMember]
    public partial bool CanDragHost { get; set; }

    [RecursiveMember]
    public partial string SectionTitle { get; set; } = "Overview";

    [RecursiveMember]
    public partial bool CanRenameHost { get; set; }

    [RecursiveMember]
    public partial bool CanRemoveTabs { get; set; }

    [RecursiveMember]
    public partial UITabMenuEntries MenuEntries { get; set; } = UITabMenuEntries.None;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
    [
        new TextItem { Id = "free", Title = "Free" },
        new TextItem { Id = "second", Title = "Second" }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "free", Title = "Free" },
        new TabItem { Id = "held", Title = "Held", CanRemove = false, CanRename = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } =
    [
        new TreeNode { Id = "folder", Title = "Folder", IsFolder = true },
        new TreeNode { Id = "free", Title = "Free" },
        new TreeNode { Id = "second", Title = "Second" },
        new TreeNode { Id = "held", Title = "Held", CanDrag = false, CanRename = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> DropNodes { get; } =
    [
        new TreeNode { Id = "root-folder", Title = "Root Folder", IsFolder = true },
        new TreeNode { Id = "child-folder", Title = "Child Folder", ParentId = "root-folder", IsFolder = true },
        new TreeNode { Id = "implicit-folder", Title = "Implicit Folder" },
        new TreeNode { Id = "implicit-child", Title = "Implicit Child", ParentId = "implicit-folder" },
        new TreeNode { Id = "has-children-folder", Title = "Has Children Folder", HasChildren = true },
        new TreeNode { Id = "kind-folder", Title = "Kind Folder", Kind = "folder" },
        new TreeNode { Id = "explicit-non-folder", Title = "Explicit Non Folder", IsFolder = false, HasChildren = true },
        new TreeNode { Id = "disabled-folder", Title = "Disabled Folder", IsFolder = true, Enabled = false },
        new TreeNode { Id = "hidden-folder", Title = "Hidden Folder", IsFolder = true, Visibility = UIVisibility.Collapsed },
        new TreeNode { Id = "leaf", Title = "Leaf" }
    ];

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void MoveTree(string id, int index)
        => Ran.Add($"{nameof(MoveTree)} {id} {index}");

    [UICommand]
    internal void RenameTree(string id)
        => Ran.Add($"{nameof(RenameTree)} {id}");

    [UICommand]
    internal void RemoveMenuTab(string id)
        => Ran.Add($"{nameof(RemoveMenuTab)} {id}");

    [UICommand]
    internal void RenameMenuTab(string id)
        => Ran.Add($"{nameof(RenameMenuTab)} {id}");

    [UICommand]
    internal void RenameSection()
        => Ran.Add(nameof(RenameSection));

    [UICommand]
    internal void RenameEffectText()
        => Ran.Add(nameof(RenameEffectText));

    [UICommand]
    internal void RenameEffectTree(string id)
        => Ran.Add($"{nameof(RenameEffectTree)} {id}");

    [UICommand]
    internal static UICommandResult BeginRenameSecond()
        => UICommandResult.Ok([new RenameItemEffect("host-effect-tree", "second")]);

    [UICommand]
    internal static UICommandResult BeginRenameHeld()
        => UICommandResult.Ok([new RenameItemEffect("host-effect-tree", "held")]);

    [UICommand]
    internal static UICommandResult BeginRenameEffectText()
        => UICommandResult.Ok([new RenameItemEffect("host-effect-text")]);
}

internal sealed class UITestHostSwitchGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.host-switch-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TabsComponent("choice-static-tabs")
                .AddTab("a", "A", new TextComponent().SetTitle("A"))
                .AddTab("b", "B", new TextComponent().SetTitle("B"))
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenStaticTab))
            )
            .AddChild(new TabsViewComponent("choice-tabs-view")
                .BindItems(nameof(UITestHostSwitchGateController.Tabs))
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenTabView))
            )
            .AddChild(new StepsComponent("choice-steps")
                .SetItems([new TextItem { Id = "a", Title = "A" }, new TextItem { Id = "b", Title = "B" }])
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenStep))
            )
            .AddChild(new ButtonGroupComponent("choice-buttons")
                .AddItems([UIStandardAction.Open.ToButtonItem("a", UIButtonVariant.Ghost), UIStandardAction.Save.ToButtonItem("b", UIButtonVariant.Ghost)])
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenButton))
            )
            .AddChild(new ItemsViewComponent("choice-one")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenOne))
            )
            .AddChild(new ButtonComponent("clear-choice-trigger"))
            .AddChild(new ItemsViewComponent("choice-interaction")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ChosenInteraction))
                .InteractOn("clear-choice-trigger", EventNames.Click, ISelectedKeyComponent.SelectedKeyProperty, null)
            )
            .AddChild(new ItemsViewComponent("mode-none")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.None)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ModeNoneKey))
                .BindSelectedKeys(nameof(UITestHostSwitchGateController.ModeNoneKeys))
            )
            .AddChild(new ItemsViewComponent("mode-one")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ModeOneKey))
                .BindSelectedKeys(nameof(UITestHostSwitchGateController.ModeOneKeys))
            )
            .AddChild(new ItemsViewComponent("mode-many")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.Many)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ModeManyKey))
                .BindSelectedKeys(nameof(UITestHostSwitchGateController.ModeManyKeys))
            )
            .AddChild(new ItemsViewComponent("mode-bound")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .Bind(ISelectableItemsComponent.SelectionModeProperty, nameof(UITestHostSwitchGateController.Mode))
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ModeBoundKey))
                .BindSelectedKeys(nameof(UITestHostSwitchGateController.ModeBoundKeys))
            )
            .AddChild(new ItemsViewComponent("mode-interaction")
                .BindItems(nameof(UITestHostSwitchGateController.Rows))
                .SetSelectionMode(UISelectionMode.None)
                .BindSelectedKey(nameof(UITestHostSwitchGateController.ModeInteractionKey))
                .InteractOn("clear-choice-trigger", EventNames.Click, ISelectedKeyComponent.SelectedKeyProperty, "free")
            )
            .AddChild(new TreeComponent("host-tree")
                .BindItems(nameof(UITestHostSwitchGateController.Nodes))
                .Bind(IDraggableItemsComponent.DraggableProperty, nameof(UITestHostSwitchGateController.CanDragHost))
                .Bind(IItemsHostAbilitiesComponent.RenamableProperty, nameof(UITestHostSwitchGateController.CanRenameHost))
                .OnItemMoveWithItemKey(nameof(UITestHostSwitchGateController.MoveTree))
                .OnItemRenameWithItemKey(nameof(UITestHostSwitchGateController.RenameTree))
            )
            .AddChild(new TabsViewComponent("host-tabs-menu")
                .BindItems(nameof(UITestHostSwitchGateController.Tabs))
                .Bind(IItemsHostAbilitiesComponent.RemovableProperty, nameof(UITestHostSwitchGateController.CanRemoveTabs))
                .Bind(TabsViewComponent.TabMenuEntriesProperty, nameof(UITestHostSwitchGateController.MenuEntries))
                .OnItemRemoveWithItemKey(nameof(UITestHostSwitchGateController.RemoveMenuTab))
                .OnItemRenameWithItemKey(nameof(UITestHostSwitchGateController.RenameMenuTab))
            )
            .AddChild(new ButtonComponent("open-rename-free").InteractOn(EventNames.Click, new RenameItemEffect("host-effect-tree", "free")))
            .AddChild(new ButtonComponent("open-rename-held").InteractOn(EventNames.Click, new RenameItemEffect("host-effect-tree", "held")))
            .AddChild(new ButtonComponent("command-rename-second").OnClick(nameof(UITestHostSwitchGateController.BeginRenameSecond)))
            .AddChild(new ButtonComponent("command-rename-held").OnClick(nameof(UITestHostSwitchGateController.BeginRenameHeld)))
            .AddChild(new ButtonComponent("command-rename-text").OnClick(nameof(UITestHostSwitchGateController.BeginRenameEffectText)))
            .AddChild(new TextComponent("host-effect-text")
                .BindRenamedTitle(nameof(UITestHostSwitchGateController.SectionTitle))
                .OnRename(nameof(UITestHostSwitchGateController.RenameEffectText))
            )
            .AddChild(new ExpanderComponent("host-expander")
                .ConfigureDefaultHeader(header => header

                    .Bind(TextComponent.RenamableProperty, nameof(UITestHostSwitchGateController.CanRenameHost))
                    .BindRenamedTitle(nameof(UITestHostSwitchGateController.SectionTitle))
                    .OnRename(nameof(UITestHostSwitchGateController.RenameSection))
                )
            )
            .AddChild(new TreeComponent("host-effect-tree")
                .BindItems(nameof(UITestHostSwitchGateController.Nodes))
                .OnItemRenameWithItemKey(nameof(UITestHostSwitchGateController.RenameEffectTree))
            )
            .AddChild(new TreeComponent("drop-tree")
                .BindItems(nameof(UITestHostSwitchGateController.DropNodes))
                .SetDraggable(true)
                .AddNodeKind("folder", static folder => folder.SetIsFolder(true))
            );
}

internal sealed partial class UITestAbilityGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Children { get; } = [new TextItem { Id = "child", Title = "Child" }];
}

internal sealed partial class UITestAbilityGateController : UIControllerBase
{
    [RecursiveMember]
    public partial bool CanEdit { get; set; } = true;

    [RecursiveMember]
    public partial string? Chosen { get; set; }

    [RecursiveMember]
    public partial string? ChosenRow { get; set; }

    [RecursiveMember]
    public partial string? ChosenNode { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
    [
        new TextItem { Id = "free", Title = "Free" },
        new TextItem { Id = "held", Title = "Held", CanSelect = false, CanDrag = false, CanRemove = false, CanRename = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } =
    [
        new TabItem { Id = "free", Title = "Free" },
        new TabItem { Id = "held", Title = "Held", CanRemove = false, CanRename = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } =
    [
        new TreeNode { Id = "folder", Title = "Folder", IsFolder = true },
        new TreeNode { Id = "free", Title = "Free" },
        new TreeNode { Id = "held", Title = "Held", CanSelect = false, CanDrag = false, CanRename = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestAbilityGroup> Groups { get; } = [new UITestAbilityGroup("group")];

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void MoveRow(string id, int index)
        => Ran.Add($"{nameof(MoveRow)} {id} {index}");

    [UICommand]
    internal void RemoveRow(string id)
        => Ran.Add($"{nameof(RemoveRow)} {id}");

    [UICommand]
    internal void MovePlain(string id, int index)
        => Ran.Add($"{nameof(MovePlain)} {id} {index}");

    [UICommand]
    internal void RemovePlain(string id)
        => Ran.Add($"{nameof(RemovePlain)} {id}");

    [UICommand]
    internal void RemoveTab(string id)
        => Ran.Add($"{nameof(RemoveTab)} {id}");

    [UICommand]
    internal void RenameTab(string id)
        => Ran.Add($"{nameof(RenameTab)} {id}");

    [UICommand]
    internal void MoveNode(string id, int index)
        => Ran.Add($"{nameof(MoveNode)} {id} {index}");

    [UICommand]
    internal void RenameNode(string id)
        => Ran.Add($"{nameof(RenameNode)} {id}");

    [UICommand]
    internal void MoveChild(string id)
        => Ran.Add($"{nameof(MoveChild)} {id}");
}

/// <summary>
/// Rows whose items refuse what a host may do with them: under an ability template, under a template that says nothing, as tabs,
/// as tree nodes and table rows, and a nested list whose template takes its drag from the controller.
/// </summary>
internal sealed class UITestAbilityGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.ability-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("ability-rows")
                .BindItems(nameof(UITestAbilityGateController.Rows))
                .SetDraggable(true)
                .SetTemplate(new DefaultTextTemplate(binds: true))
                .OnItemMoveWithItemKey(nameof(UITestAbilityGateController.MoveRow))
                .OnItemRemoveWithItemKey(nameof(UITestAbilityGateController.RemoveRow))
            )
            .AddChild(new ItemsViewComponent("ability-plain")
                .BindItems(nameof(UITestAbilityGateController.Rows))
                .SetDraggable(true)
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestAbilityGateController.Chosen))
                .SetTemplate(new StackPanelComponent().AddChild(new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative)))
                .OnItemMoveWithItemKey(nameof(UITestAbilityGateController.MovePlain))
                .OnItemRemoveWithItemKey(nameof(UITestAbilityGateController.RemovePlain))
            )
            .AddChild(new TabsViewComponent("ability-tabs")
                .BindItems(nameof(UITestAbilityGateController.Tabs))
                .SetRenamable(true)
                .OnItemRemoveWithItemKey(nameof(UITestAbilityGateController.RemoveTab))
                .OnItemRenameWithItemKey(nameof(UITestAbilityGateController.RenameTab))
            )
            .AddChild(new TreeComponent("ability-tree")
                .BindItems(nameof(UITestAbilityGateController.Nodes))
                .SetRenamable(true)
                .SetDraggable(true)
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestAbilityGateController.ChosenNode))
                .OnItemMoveWithItemKey(nameof(UITestAbilityGateController.MoveNode))
                .OnItemRenameWithItemKey(nameof(UITestAbilityGateController.RenameNode))
            )
            .AddChild(new TableComponent("ability-table")
                .BindItems(nameof(UITestAbilityGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestAbilityGateController.ChosenRow))
                .AddTextColumn("Title", nameof(TextItem.Title))
            )
            .AddChild(new ItemsViewComponent("ability-groups")
                .BindItems(nameof(UITestAbilityGateController.Groups))
                .SetTemplate(new ItemsViewComponent("ability-children")
                    .BindItems(nameof(UITestAbilityGroup.Children), UIBindingScope.Relative)
                    .SetDraggable(true)
                    .SetTemplate(new DefaultTextTemplate(binds: true).Bind(IItemAbilitiesComponent.CanDragProperty, nameof(UITestAbilityGateController.CanEdit), UIBindingScope.Root))
                    .OnItemMove(nameof(UITestAbilityGateController.MoveChild), UIAction.ArgCurrentItemKey("id"))
                )
            );
}

/// <summary>
/// The server refuses what a component it knows to be closed sends — disabled, loading, hidden, read-only, a row not to be
/// chosen, dragged, removed or renamed — by a static value or the controller, and answers a refused value with its own.
/// </summary>
public sealed class UIComponentGateTests
{
    [Fact]
    public async Task AValueForADisabledInputIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        controller.CanEdit = false;

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "gate-name", IInputComponent.ValueProperty, [], "Forged");

        Assert.Equal("Saved", controller.Name);
        Assert.Equal("Saved", Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>()).Value);

        controller.CanEdit = true;
        _ = await WriteAsync(testHost, resolution, "gate-name", IInputComponent.ValueProperty, [], "Typed");

        Assert.Equal("Typed", controller.Name);
    }

    [Fact]
    public async Task AValueForAReadOnlyInputIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "gate-note", IInputComponent.ValueProperty, [], "Forged");

        Assert.Equal("Fixed", controller.Note);
        Assert.Equal("Fixed", Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>()).Value);
    }

    [Fact]
    public async Task AValueForAnInputInAHiddenContainerIsRefusedAndSaidInTheLog()
    {
        RecordingLogger<UIHost> log = new();
        using UITestHost testHost = CreateHost(log);
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "gate-attached", IInputComponent.ValueProperty, [], "picked");

        Assert.Equal("None", controller.Attached);
        Assert.Equal("None", Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Contains(log.Warnings, line => line.Contains("'gate-attached'", StringComparison.Ordinal) && line.Contains("hidden", StringComparison.Ordinal));
    }

    /// <summary>Past the allowance a minute, a refusal is a debug line: a forged page in a loop does not flood the log.</summary>
    [Fact]
    public async Task RefusalsPastTheMinutesAllowanceAreWrittenAtDebug()
    {
        RecordingLogger<UIHost> log = new();
        using UITestHost testHost = CreateHost(log, static security => security.RefusalWarningsPerMinute = 2);
        (RuntimeResolution resolution, _) = await AttachAsync(testHost);

        for (var i = 0; i < 4; i++)
            _ = await WriteAsync(testHost, resolution, "gate-attached", IInputComponent.ValueProperty, [], $"picked {i}");

        Assert.Equal(2, log.Warnings.Count(static line => line.Contains("'gate-attached'", StringComparison.Ordinal)));
        Assert.Equal(2, log.Debugs.Count(static line => line.Contains("'gate-attached'", StringComparison.Ordinal)));
    }

    /// <summary>An event id no page of this compile carries is a forged call: refused, and a debug line rather than an error.</summary>
    [Fact]
    public async Task AnEventThePageNeverHadIsRefusedNotFailed()
    {
        RecordingLogger<UIHost> log = new();
        using UITestHost testHost = CreateHost(log);
        (RuntimeResolution resolution, _) = await AttachAsync(testHost);

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = new UIEventId(int.MaxValue) }, TestContext.Current.CancellationToken);

        Assert.True(result.Refused);
        Assert.Empty(log.Errors);
        Assert.Contains(log.Debugs, static line => line.Contains("refused", StringComparison.Ordinal));
    }

    /// <summary>A value at an address no page of this compile binds is a forged call: refused, and a debug line rather than an error.</summary>
    [Fact]
    public async Task AValueAtAnAddressThePageNeverHadIsRefusedNotFailed()
    {
        RecordingLogger<UIHost> log = new();
        using UITestHost testHost = CreateHost(log);
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, new UIComponentId(int.MaxValue), IInputComponent.ValueProperty, [], "Forged");
        _ = await WriteAsync(testHost, resolution, "gate-name", IInputComponent.ValueProperty, [], "Typed");

        Assert.Equal("Typed", controller.Name);
        Assert.Empty(log.Errors);
        Assert.Contains(log.Debugs, static line => line.Contains("refused", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AValueForADisabledInputIsNotSaidInTheLog()
    {
        RecordingLogger<UIHost> log = new();
        using UITestHost testHost = CreateHost(log);
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        controller.CanEdit = false;
        _ = await WriteAsync(testHost, resolution, "gate-name", IInputComponent.ValueProperty, [], "Forged");

        Assert.Empty(log.Warnings);
    }

    [Fact]
    public async Task ACommandFromALoadingButtonIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        controller.IsBusy = true;

        Assert.False((await RaiseAsync(testHost, resolution, "gate-save", [])).Command.Success);
        Assert.Equal(0, controller.Saves);

        controller.IsBusy = false;

        Assert.True((await RaiseAsync(testHost, resolution, "gate-save", [])).Command.Success);
        Assert.Equal(1, controller.Saves);
    }

    /// <summary>
    /// A panel authored hidden and a field authored disabled that an interaction opens are the page's to open: the server never hears
    /// the interaction, so it holds neither to its authored value.
    /// </summary>
    [Fact]
    public async Task WhatAnInteractionOpensIsNotRefusedByItsAuthoredValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "gate-revealed-name", IInputComponent.ValueProperty, [], "typed");

        Assert.Equal("typed", controller.Revealed);
        Assert.True((await RaiseAsync(testHost, resolution, "gate-revealed-save", [])).Command.Success);
        Assert.Equal(1, controller.Saves);
    }
    [Fact]
    public async Task ACommandInsideADisabledContainerIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        controller.CanEdit = false;

        Assert.False((await RaiseAsync(testHost, resolution, "gate-inner", [])).Command.Success);
        Assert.Equal(0, controller.Saves);
    }

    [Fact]
    public async Task ARowCommandForADisabledRowIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);
        UIComponentId button = RowRoot(resolution, "gate-buttons");

        Assert.False((await RaiseAsync(testHost, resolution, button, ["off"])).Command.Success);
        Assert.Null(controller.Picked);

        Assert.True((await RaiseAsync(testHost, resolution, button, ["open"])).Command.Success);
        Assert.Equal("open", controller.Picked);
    }

    [Fact]
    public async Task AChoiceOfARowNotToBeChosenOrDisabledIsAnsweredWithTheCurrentChoice()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "gate-rows", ISelectedKeyComponent.SelectedKeyProperty, [], "open");

        Assert.Equal("open", controller.Chosen);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "gate-rows", ISelectedKeyComponent.SelectedKeyProperty, [], "fixed");

        Assert.Equal("open", controller.Chosen);
        Assert.Equal("open", Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "gate-rows", ISelectedKeyComponent.SelectedKeyProperty, [], "off");

        Assert.Equal("open", controller.Chosen);
    }

    /// <summary>
    /// A key past the rows a component stands in is trimmed before the gates read the write, so they judge the row the write lands on:
    /// a row not to be chosen stays refused, answered at the component's own address, and an open one is taken.
    /// </summary>
    [Fact]
    public async Task AChoiceNamingMoreKeysThanItsComponentStandsUnderIsJudgedByItsOwnKeys()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "gate-rows", ISelectedKeyComponent.SelectedKeyProperty, ["x"], "fixed");

        Assert.Null(controller.Chosen);
        Assert.Empty(Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Address.Component.DynamicParameters);

        _ = await WriteAsync(testHost, resolution, "gate-rows", ISelectedKeyComponent.SelectedKeyProperty, ["x"], "open");

        Assert.Equal("open", controller.Chosen);
    }

    /// <summary>
    /// A row's interaction writing back a component outside the rows sends the row's key along, as the page's write-back does: the
    /// write is the component's own and is taken.
    /// </summary>
    [Fact]
    public async Task ARowsInteractionWritingBackAComponentOutsideTheRowsIsTaken()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "gate-details", IOpenableComponent.IsOpenProperty, ["open"], true);

        Assert.True(controller.DetailsOpen);
        Assert.Empty(answer.Updates.OfType<ServerValueUIUpdate>());
    }

    /// <summary>A choice of many rows is judged by the rows it newly chooses: one chosen before it closed stays chosen.</summary>
    [Fact]
    public async Task AChoiceOfManyRowsIsJudgedByTheRowsItNewlyChooses()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestGateController controller) = await AttachAsync(testHost);

        IReadOnlyList<string> openThenFixed = ["open", "fixed"];
        IReadOnlyList<string> fixedThenOpen = ["fixed", "open"];

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "gate-many", ISelectableItemsComponent.SelectedKeysProperty, [], openThenFixed);

        Assert.Null(controller.ChosenMany);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        controller.ChosenMany = ["fixed"];
        _ = await WriteAsync(testHost, resolution, "gate-many", ISelectableItemsComponent.SelectedKeysProperty, [], fixedThenOpen);

        Assert.Equal(fixedThenOpen, controller.ChosenMany);
    }

    [Fact]
    public async Task AMoveOrRemovalOfARowItsItemRefusesIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);

        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveRow), "held", 0L)).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RemoveRow), "held")).Command.Success);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveRow), "free", 1L)).Command.Success);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RemoveRow), "free")).Command.Success);

        Assert.Equal(["MoveRow free 1", "RemoveRow free"], controller.Ran);
    }

    [Fact]
    public async Task AnItemsOwnAbilitiesHoldUnderATemplateThatSaysNothing()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);

        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MovePlain), "held", 0L)).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RemovePlain), "held")).Command.Success);
        Assert.Empty(controller.Ran);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "ability-plain", ISelectedKeyComponent.SelectedKeyProperty, [], "held");

        Assert.Null(controller.Chosen);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "ability-plain", ISelectedKeyComponent.SelectedKeyProperty, [], "free");

        Assert.Equal("free", controller.Chosen);
    }

    [Fact]
    public async Task ATabsCloseAndRenameItsItemRefusesAreRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);
        UIComponentId tab = Root(resolution, "ability-tabs", UIComponentSlotKind.Template);

        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RemoveTab), "held")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RenameTab), "held")).Command.Success);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, tab, TabItemComponent.RenamedTitleProperty, ["held"], "Forged");

        Assert.Equal("Held", controller.Tabs[1].Title);
        Assert.Equal("Held", Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, tab, TabItemComponent.RenamedTitleProperty, ["free"], "Renamed");

        Assert.Equal("Renamed", controller.Tabs[0].Title);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RenameTab), "free")).Command.Success);
        Assert.Equal(["RenameTab free"], controller.Ran);
    }

    [Fact]
    public async Task ATreeNodesMoveAndRenameItsItemRefusesAreRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);
        UIComponentId node = Root(resolution, "ability-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);

        _ = await WriteAsync(testHost, resolution, node, TreeNodeComponent.DropTargetProperty, ["held"], "folder");
        _ = await WriteAsync(testHost, resolution, node, TreeNodeComponent.RenamedTitleProperty, ["held"], "Forged");

        Assert.Null(controller.Nodes[2].DropTarget);
        Assert.Equal("Held", controller.Nodes[2].Title);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveNode), "held", 0L)).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.RenameNode), "held")).Command.Success);

        _ = await WriteAsync(testHost, resolution, node, TreeNodeComponent.DropTargetProperty, ["free"], "folder");

        Assert.Equal("folder", controller.Nodes[1].DropTarget);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveNode), "free", 0L)).Command.Success);
        Assert.Equal(["MoveNode free 0"], controller.Ran);
    }

    [Fact]
    public async Task AChoiceOfATablesOrTreesRowNotToBeChosenIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "ability-table", ISelectedKeyComponent.SelectedKeyProperty, [], "held");
        _ = await WriteAsync(testHost, resolution, "ability-tree", ISelectedKeyComponent.SelectedKeyProperty, [], "held");

        Assert.Null(controller.ChosenRow);
        Assert.Null(controller.ChosenNode);

        _ = await WriteAsync(testHost, resolution, "ability-table", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "ability-tree", ISelectedKeyComponent.SelectedKeyProperty, [], "free");

        Assert.Equal("free", controller.ChosenRow);
        Assert.Equal("free", controller.ChosenNode);
    }

    [Fact]
    public async Task ARootBoundAbilityOnANestedListsTemplateRefusesItsRowsMove()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestAbilityGateController controller) = await AttachAbilitiesAsync(testHost);

        controller.CanEdit = false;

        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveChild), "group", "child", 0L)).Command.Success);

        controller.CanEdit = true;

        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestAbilityGateController.MoveChild), "group", "child", 0L)).Command.Success);
        Assert.Equal(["MoveChild child"], controller.Ran);
    }

    [Fact]
    public async Task ASingleChoiceSelectedKeyRefusesClientClearingUnlessEmptyOrInteractionTargeted()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestHostSwitchGateController controller) = await AttachHostSwitchesAsync(testHost);

        ServerChangeSet refusedStaticTabs = await WriteAsync(testHost, resolution, "choice-static-tabs", ISelectedKeyComponent.SelectedKeyProperty, [], null);
        ServerChangeSet refusedTabsView = await WriteAsync(testHost, resolution, "choice-tabs-view", ISelectedKeyComponent.SelectedKeyProperty, [], "");
        ServerChangeSet refusedSteps = await WriteAsync(testHost, resolution, "choice-steps", ISelectedKeyComponent.SelectedKeyProperty, [], null);
        ServerChangeSet refusedButtons = await WriteAsync(testHost, resolution, "choice-buttons", ISelectedKeyComponent.SelectedKeyProperty, [], "");
        ServerChangeSet refusedOne = await WriteAsync(testHost, resolution, "choice-one", ISelectedKeyComponent.SelectedKeyProperty, [], null);

        Assert.Equal("a", controller.ChosenStaticTab);
        Assert.Equal("a", Assert.Single(refusedStaticTabs.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("free", controller.ChosenTabView);
        Assert.Equal("free", Assert.Single(refusedTabsView.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("a", controller.ChosenStep);
        Assert.Equal("a", Assert.Single(refusedSteps.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("a", controller.ChosenButton);
        Assert.Equal("a", Assert.Single(refusedButtons.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Equal("free", controller.ChosenOne);
        Assert.Equal("free", Assert.Single(refusedOne.Updates.OfType<ServerValueUIUpdate>()).Value);

        // When the controller itself clears the held key, empty client writes are accepted.
        controller.ChosenOne = "";
        _ = await WriteAsync(testHost, resolution, "choice-one", ISelectedKeyComponent.SelectedKeyProperty, [], null);

        Assert.Null(controller.ChosenOne);

        // An interaction targeting SelectedKeyProperty lifts the refusal.
        _ = await WriteAsync(testHost, resolution, "choice-interaction", ISelectedKeyComponent.SelectedKeyProperty, [], null);

        Assert.Null(controller.ChosenInteraction);
    }

    [Fact]
    public async Task ASelectableHostRefusesSelectedKeyOrSelectedKeysClosedByItsSelectionMode()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestHostSwitchGateController controller) = await AttachHostSwitchesAsync(testHost);
        IReadOnlyList<string> singleList = ["free"];
        IReadOnlyList<string> emptyList = [];

        _ = await WriteAsync(testHost, resolution, "mode-none", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "mode-none", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Null(controller.ModeNoneKey);
        Assert.Null(controller.ModeNoneKeys);

        _ = await WriteAsync(testHost, resolution, "mode-one", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "mode-one", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Equal("free", controller.ModeOneKey);
        Assert.Null(controller.ModeOneKeys);

        _ = await WriteAsync(testHost, resolution, "mode-many", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "mode-many", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Null(controller.ModeManyKey);
        Assert.Equal(singleList, controller.ModeManyKeys);

        _ = await WriteAsync(testHost, resolution, "mode-many", ISelectableItemsComponent.SelectedKeysProperty, [], emptyList);

        Assert.Equal(emptyList, controller.ModeManyKeys);

        _ = await WriteAsync(testHost, resolution, "mode-many", ISelectableItemsComponent.SelectedKeysProperty, [], null);

        Assert.Null(controller.ModeManyKeys);

        // Bound SelectionMode dynamically switches which property is open.
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Null(controller.ModeBoundKey);
        Assert.Null(controller.ModeBoundKeys);

        controller.Mode = UISelectionMode.One;
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectedKeyComponent.SelectedKeyProperty, [], "free");
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Equal("free", controller.ModeBoundKey);
        Assert.Null(controller.ModeBoundKeys);

        controller.Mode = UISelectionMode.Many;
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectedKeyComponent.SelectedKeyProperty, [], "second");
        _ = await WriteAsync(testHost, resolution, "mode-bound", ISelectableItemsComponent.SelectedKeysProperty, [], singleList);

        Assert.Equal("free", controller.ModeBoundKey);
        Assert.Equal(singleList, controller.ModeBoundKeys);

        // An interaction targeting SelectedKeyProperty lifts SelectionMode.None refusal.
        _ = await WriteAsync(testHost, resolution, "mode-interaction", ISelectedKeyComponent.SelectedKeyProperty, [], "free");

        Assert.Equal("free", controller.ModeInteractionKey);
    }

    [Fact]
    public async Task AHostsDraggableAndRemovableFlagsHoldItsRowsMoveDropAndRemoval()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestHostSwitchGateController controller) = await AttachHostSwitchesAsync(testHost);
        UIComponentId treeNode = Root(resolution, "host-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);

        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.DropTargetProperty, ["free"], "folder");

        Assert.Null(controller.Nodes[1].DropTarget);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.MoveTree), "free", 0L)).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RemoveMenuTab), "free")).Command.Success);
        Assert.Empty(controller.Ran);

        controller.CanDragHost = true;
        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.DropTargetProperty, ["free"], "folder");
        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.DropTargetProperty, ["held"], "folder");

        Assert.Equal("folder", controller.Nodes[1].DropTarget);
        Assert.Null(controller.Nodes[3].DropTarget);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.MoveTree), "free", 0L)).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.MoveTree), "held", 0L)).Command.Success);

        controller.CanRemoveTabs = true;

        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RemoveMenuTab), "free")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RemoveMenuTab), "held")).Command.Success);
        Assert.Equal(["MoveTree free 0", "RemoveMenuTab free"], controller.Ran);
    }

    [Fact]
    public async Task AHostsRenamableFlagHoldsRenameUnlessHostSwitchTabMenuOrRenameItemEffectOpensThatKey()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestHostSwitchGateController controller) = await AttachHostSwitchesAsync(testHost);
        UIComponentId treeNode = Root(resolution, "host-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);
        UIComponentId menuTab = Root(resolution, "host-tabs-menu", UIComponentSlotKind.Template);
        UIComponentId effectNode = Root(resolution, "host-effect-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);
        UIComponentId expanderHeader = Root(resolution, "host-expander", UIComponentSlotKind.Region, RegionNames.Header);

        // Host Renamable = false closes both RenamedTitleProperty and EventNames.Rename.
        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.RenamedTitleProperty, ["free"], "Forged");
        _ = await WriteAsync(testHost, resolution, expanderHeader, IRenamableComponent.RenamedTitleProperty, [], "Forged");

        Assert.Equal("Overview", controller.SectionTitle);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameSection))).Command.Success);

        Assert.Equal("Free", controller.Nodes[1].Title);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameTree), "free")).Command.Success);

        controller.CanRenameHost = true;
        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.RenamedTitleProperty, ["free"], "RenamedTree");
        _ = await WriteAsync(testHost, resolution, expanderHeader, IRenamableComponent.RenamedTitleProperty, [], "RenamedSection");

        Assert.Equal("RenamedSection", controller.SectionTitle);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameSection))).Command.Success);
        _ = await WriteAsync(testHost, resolution, treeNode, TreeNodeComponent.RenamedTitleProperty, ["held"], "Forged");

        Assert.Equal("RenamedTree", controller.Nodes[1].Title);
        Assert.Equal("Held", controller.Nodes[3].Title);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameTree), "free")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameTree), "held")).Command.Success);

        // TabsViewComponent with Renamable unset refuses rename until TabMenuEntries includes Rename; item CanRename = false still refuses.
        _ = await WriteAsync(testHost, resolution, menuTab, TabItemComponent.RenamedTitleProperty, ["free"], "Forged");

        Assert.Equal("Free", controller.Tabs[0].Title);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameMenuTab), "free")).Command.Success);

        controller.MenuEntries = UITabMenuEntries.Rename;
        _ = await WriteAsync(testHost, resolution, menuTab, TabItemComponent.RenamedTitleProperty, ["free"], "RenamedTab");
        _ = await WriteAsync(testHost, resolution, menuTab, TabItemComponent.RenamedTitleProperty, ["held"], "Forged");

        Assert.Equal("RenamedTab", controller.Tabs[0].Title);
        Assert.Equal("Held", controller.Tabs[1].Title);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameMenuTab), "free")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameMenuTab), "held")).Command.Success);

        // Compiled RenameItemEffect("host-effect-tree", "free") opens "free" only, while item CanRename = false ("held") and unopened "second" stay refused.
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["free"], "EffectFree");
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["held"], "Forged");
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["second"], "Forged");

        Assert.Equal("EffectFree", controller.Nodes[1].Title);
        Assert.Equal("Held", controller.Nodes[3].Title);
        Assert.Equal("Second", controller.Nodes[2].Title);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "free")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "held")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "second")).Command.Success);

        // Runtime-dispatched RenameItemEffect opens "second" alone; unopened "folder" and CanRename = false "held" remain refused.
        Assert.True((await RaiseAsync(testHost, resolution, "command-rename-second", [])).Command.Success);
        Assert.True((await RaiseAsync(testHost, resolution, "command-rename-held", [])).Command.Success);

        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["second"], "CommandSecond");
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["folder"], "Forged");
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["held"], "Forged");

        Assert.Equal("CommandSecond", controller.Nodes[2].Title);
        Assert.Equal("Folder", controller.Nodes[0].Title);
        Assert.Equal("Held", controller.Nodes[3].Title);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "second")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "folder")).Command.Success);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "held")).Command.Success);

        // One-shot consumption: replaying either RenamedTitleProperty or EventNames.Rename on "second" without a new RenameItemEffect is refused.
        _ = await WriteAsync(testHost, resolution, effectNode, TreeNodeComponent.RenamedTitleProperty, ["second"], "ReplayedSecond");

        Assert.Equal("CommandSecond", controller.Nodes[2].Title);
        Assert.False((await RaiseCommandAsync(testHost, resolution, nameof(UITestHostSwitchGateController.RenameEffectTree), "second")).Command.Success);

        // Standalone TextComponent opened by RenameItemEffect("host-effect-text") allows one write + one command, then closes again.
        _ = await WriteAsync(testHost, resolution, "host-effect-text", IRenamableComponent.RenamedTitleProperty, [], "ForgedText");
        Assert.Equal("RenamedSection", controller.SectionTitle);
        Assert.False((await RaiseAsync(testHost, resolution, "host-effect-text", [])).Command.Success);

        Assert.True((await RaiseAsync(testHost, resolution, "command-rename-text", [])).Command.Success);
        _ = await WriteAsync(testHost, resolution, "host-effect-text", IRenamableComponent.RenamedTitleProperty, [], "EffectSection");

        Assert.Equal("EffectSection", controller.SectionTitle);
        Assert.True((await RaiseAsync(testHost, resolution, "host-effect-text", [])).Command.Success);

        _ = await WriteAsync(testHost, resolution, "host-effect-text", IRenamableComponent.RenamedTitleProperty, [], "ReplayedSection");

        Assert.Equal("EffectSection", controller.SectionTitle);
        Assert.False((await RaiseAsync(testHost, resolution, "host-effect-text", [])).Command.Success);
    }

    [Fact]
    public async Task ATreeNodesDropTargetRefusesSelfMissingLeafDisabledAndCyclicTargets()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestHostSwitchGateController controller) = await AttachHostSwitchesAsync(testHost);
        UIComponentId dropNode = Root(resolution, "drop-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);

        // Self-drop, missing target, unmarked leaf, explicit IsFolder = false (even with HasChildren = true), disabled folder, and hidden folder are refused.
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "leaf");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "missing");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "implicit-child");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "explicit-non-folder");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "disabled-folder");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "hidden-folder");

        Assert.Null(controller.DropNodes[9].DropTarget);

        // Dropping an ancestor ("root-folder") into itself or its descendant ("child-folder") is refused as a ParentId cycle.
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["root-folder"], "root-folder");
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["root-folder"], "child-folder");

        Assert.Null(controller.DropNodes[0].DropTarget);

        // Valid destinations — explicit folder, implicit folder holding a child, HasChildren = true folder, node-kind folder template, and ""/null top level — are accepted.
        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "child-folder");
        Assert.Equal("child-folder", controller.DropNodes[9].DropTarget);

        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "implicit-folder");
        Assert.Equal("implicit-folder", controller.DropNodes[9].DropTarget);

        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "has-children-folder");
        Assert.Equal("has-children-folder", controller.DropNodes[9].DropTarget);

        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "kind-folder");
        Assert.Equal("kind-folder", controller.DropNodes[9].DropTarget);

        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], string.Empty);
        Assert.Equal(string.Empty, controller.DropNodes[9].DropTarget);

        _ = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], null);
        Assert.Null(controller.DropNodes[9].DropTarget);
    }

    [Fact]
    public async Task DisabledOrCollapsedCompositeTreeAndTableRowsRefuseChoiceRowCommandsAndCellActions()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/composite-row-gates", "tab-1");
        UITestCompositeRowGateController controller = Assert.IsType<UITestCompositeRowGateController>(resolution.Runtime!.Controller);
        UIComponentId cellButton = resolution.CompiledView.Graph.GetRequiredComponentId("table-cell-btn");

        foreach (var closedNode in new[] { "disabled-node", "collapsed-node", "locked-kind", "fallback-locked" })
        {
            ServerChangeSet refusedTreeChoice = await WriteAsync(testHost, resolution, "composite-tree", ISelectedKeyComponent.SelectedKeyProperty, [], closedNode);
            Assert.Null(controller.ChosenNode);
            _ = Assert.Single(refusedTreeChoice.Updates.OfType<ServerValueUIUpdate>());

            Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestCompositeRowGateController.ClickNode), closedNode)).Refused, closedNode);
            Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestCompositeRowGateController.OpenNode), closedNode)).Refused, closedNode);
            Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestCompositeRowGateController.RemoveNode), closedNode)).Refused, closedNode);
        }

        _ = await WriteAsync(testHost, resolution, "composite-tree", ISelectedKeyComponent.SelectedKeyProperty, [], "open-node");
        Assert.Equal("open-node", controller.ChosenNode);
        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestCompositeRowGateController.ClickNode), "open-node")).Command.Success);

        ServerChangeSet refusedTableChoice = await WriteAsync(testHost, resolution, "composite-table", ISelectedKeyComponent.SelectedKeyProperty, [], "disabled-row");
        Assert.Null(controller.ChosenRow);
        _ = Assert.Single(refusedTableChoice.Updates.OfType<ServerValueUIUpdate>());

        Assert.True((await RaiseCommandAsync(testHost, resolution, nameof(UITestCompositeRowGateController.ClickTableRow), "disabled-row")).Refused);
        Assert.True((await RaiseAsync(testHost, resolution, cellButton, ["disabled-row"])).Refused);
        Assert.Equal(["node:open-node"], controller.Ran);

        _ = await WriteAsync(testHost, resolution, "composite-table", ISelectedKeyComponent.SelectedKeyProperty, [], "open-row");
        Assert.Equal("open-row", controller.ChosenRow);
        Assert.True((await RaiseAsync(testHost, resolution, cellButton, ["open-row"])).Command.Success);
        Assert.Equal(["node:open-node", "cell:open-row"], controller.Ran);
    }

    [Fact]
    public async Task RootScopedTreeNodeFlagEvaluatesTreeDropWithoutParameterCountMismatch()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/composite-row-gates", "tab-1");
        UITestCompositeRowGateController controller = Assert.IsType<UITestCompositeRowGateController>(resolution.Runtime!.Controller);
        UIComponentId dropNode = Root(resolution, "root-flag-tree", UIComponentSlotKind.TemplateVariant, TemplateNames.Node);

        controller.AllowFolderDrops = false;
        ServerChangeSet refused = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "target");
        Assert.Null(controller.RootFlagNodes[1].DropTarget);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        controller.AllowFolderDrops = true;
        ServerChangeSet accepted = await WriteAsync(testHost, resolution, dropNode, TreeNodeComponent.DropTargetProperty, ["leaf"], "target");
        Assert.Empty(accepted.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal("target", controller.RootFlagNodes[1].DropTarget);
    }

    private static UITestHost CreateHost(ILogger<UIHost>? logger = null, Action<UISecurityOptions>? security = null)
        => UITestHostFactory.Create(
            configureServices: null,
            configureApplication: application =>
            {
                if (security is not null)
                    _ = application.ConfigureSecurity(security);

                _ = application.Route<UITestGateView, UITestGateController>("/gates");
                _ = application.Route<UITestAbilityGateView, UITestAbilityGateController>("/ability-gates");
                _ = application.Route<UITestHostSwitchGateView, UITestHostSwitchGateController>("/host-switch-gates");
                _ = application.Route<UITestCompositeRowGateView, UITestCompositeRowGateController>("/composite-row-gates");
            },
            logger
        );

    private static async Task<(RuntimeResolution Resolution, UITestHostSwitchGateController Controller)> AttachHostSwitchesAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/host-switch-gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestHostSwitchGateController>(resolution.Runtime!.Controller));
    }

    private static async Task<(RuntimeResolution Resolution, UITestAbilityGateController Controller)> AttachAbilitiesAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/ability-gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestAbilityGateController>(resolution.Runtime!.Controller));
    }

    private static UIComponentId Root(RuntimeResolution resolution, string hostId, UIComponentSlotKind kind, string? key = null)
        => resolution.CompiledView.Graph.GetRequiredSlot(resolution.CompiledView.Graph.GetRequiredComponentId(hostId), kind, key).RootComponentId;

    private static Task<UICommandExecutionResult> RaiseCommandAsync(UITestHost testHost, RuntimeResolution resolution, string command, params object?[] dynamicParameters)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = UITestHostFactory.GetEvent(resolution.CompiledView, command).Id,
                DynamicParameters = dynamicParameters
            },
            TestContext.Current.CancellationToken
        );

    private static async Task<(RuntimeResolution Resolution, UITestGateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestGateController>(resolution.Runtime!.Controller));
    }

    /// <summary>The root of a host's row template, which a row's own component is.</summary>
    private static UIComponentId RowRoot(RuntimeResolution resolution, string hostId)
        => resolution.CompiledView.Graph.GetRequiredSlot(resolution.CompiledView.Graph.GetRequiredComponentId(hostId), UIComponentSlotKind.Template).RootComponentId;

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, UIProperty property, object?[] dynamicParameters, object? value)
        => WriteAsync(testHost, resolution, resolution.CompiledView.Graph.GetRequiredComponentId(componentId), property, dynamicParameters, value);

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, UIComponentId componentId, UIProperty property, object?[] dynamicParameters, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(componentId, property, dynamicParameters),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, object?[] dynamicParameters)
        => RaiseAsync(testHost, resolution, resolution.CompiledView.Graph.GetRequiredComponentId(componentId), dynamicParameters);

    private static Task<UICommandExecutionResult> RaiseAsync(UITestHost testHost, RuntimeResolution resolution, UIComponentId componentId, object?[] dynamicParameters)
    {
        CompiledUIEvent compiledEvent = resolution.CompiledView.Events.All.Single(candidate => candidate.Address.ComponentId == componentId);

        return testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = dynamicParameters
            },
            TestContext.Current.CancellationToken
        );
    }
}

internal sealed partial class UITestCompositeRowGateController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } =
    [
        new TreeNode { Id = "open-node", Title = "Open" },
        new TreeNode { Id = "disabled-node", Title = "Disabled", Enabled = false },
        new TreeNode { Id = "collapsed-node", Title = "Collapsed", Visibility = UIVisibility.Collapsed },
        new TreeNode { Id = "locked-kind", Title = "Locked Kind", Kind = "locked" },
        new TreeNode { Id = "fallback-locked", Title = "Fallback Locked", Kind = "fallback-locked", Enabled = null }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
    [
        new TextItem { Id = "open-row", Title = "Open Row" },
        new TextItem { Id = "disabled-row", Title = "Disabled Row", Enabled = false }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> RootFlagNodes { get; } =
    [
        new TreeNode { Id = "target", Title = "Target" },
        new TreeNode { Id = "leaf", Title = "Leaf" }
    ];

    [RecursiveMember]
    public partial string? ChosenNode { get; set; }

    [RecursiveMember]
    public partial string? ChosenRow { get; set; }

    [RecursiveMember]
    public partial bool AllowFolderDrops { get; set; }

    public List<string> Ran { get; } = [];

    [UICommand]
    internal void ClickNode(string id)
        => Ran.Add($"node:{id}");

    [UICommand]
    internal void OpenNode(string id)
        => Ran.Add($"open:{id}");

    [UICommand]
    internal void RemoveNode(string id)
        => Ran.Add($"remove:{id}");

    [UICommand]
    internal void ClickTableRow(string id)
        => Ran.Add($"row:{id}");

    [UICommand]
    internal void ClickTableCell(string id)
        => Ran.Add($"cell:{id}");
}

internal sealed class UITestCompositeRowGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.composite-row-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TreeComponent("composite-tree")
                .BindItems(nameof(UITestCompositeRowGateController.Nodes))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestCompositeRowGateController.ChosenNode))
                .SetRemovable(true)
                .AddNodeKind("locked", new TreeNodeComponent().BindText().SetEnabled(false))
                .AddNodeKind("fallback-locked", static node => _ = node.SetEnabled(false))
                .OnItemClickWithItemKey(nameof(UITestCompositeRowGateController.ClickNode))
                .OnItemOpenWithItemKey(nameof(UITestCompositeRowGateController.OpenNode))
                .OnItemRemoveWithItemKey(nameof(UITestCompositeRowGateController.RemoveNode))
            )
            .AddChild(new TableComponent("composite-table")
                .BindItems(nameof(UITestCompositeRowGateController.Rows))
                .SetSelectionMode(UISelectionMode.One)
                .BindSelectedKey(nameof(UITestCompositeRowGateController.ChosenRow))
                .OnItemClickWithItemKey(nameof(UITestCompositeRowGateController.ClickTableRow))
                .AddColumn("Title", new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative), key: "title")
                .AddColumn(
                    "Action",
                    new ButtonComponent("table-cell-btn")
                        .SetTitle("Run")
                        .OnClick(nameof(UITestCompositeRowGateController.ClickTableCell), UIAction.ArgCurrentItemKey("id")),
                    key: "act"
                )
            )
            .AddChild(new TreeComponent("root-flag-tree")
                .BindItems(nameof(UITestCompositeRowGateController.RootFlagNodes))
                .SetDraggable(true)
                .ConfigureDefaultNode(static node => _ = node.Bind(TreeNodeComponent.IsFolderProperty, nameof(UITestCompositeRowGateController.AllowFolderDrops), UIBindingScope.Root))
            );
}
