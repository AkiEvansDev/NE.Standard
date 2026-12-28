using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Items.Tree;
using DemoApp.Views.Base;

namespace DemoApp.Views.Items.Tree;

/// <summary>
/// One tree over a bound collection of nodes and every property that can be bound to it; then what a tree is used for: a bucket's
/// objects with a menu per kind, two buckets and a list trading files, notes opened on a press, a settings tree whose chosen node is
/// the page's state, and folders filled in as they open.
/// </summary>
/// <remarks>
/// The tree is capped at a height it does not fill, so <c>VerticalScroll</c> has something to do. A menu whose entries come with each
/// item is the items view's feed.
/// </remarks>
internal sealed class TreeView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string TreeGroup = nameof(TreeController.TreeGroup);
    private const string EditingGroup = nameof(TreeController.EditingGroup);
    private const string ScrollingGroup = nameof(TreeController.ScrollingGroup);
    private const string SelectionGroup = nameof(TreeController.SelectionGroup);
    private const string NodesGroup = nameof(TreeController.NodesGroup);
    private const string BorderGroup = nameof(TreeController.BorderGroup);
    private const string FilesFilterId = "tree-examples-filter";
    private const string FilesGroup = nameof(TreeController.FilesGroup);
    private const string LazyGroup = nameof(TreeController.LazyGroup);
    private const string TransferGroup = nameof(TreeController.TransferGroup);
    private const string NotesGroup = nameof(TreeController.NotesGroup);

    public static string ViewKey => "demo.items.tree";

    protected override string ComponentRoute => "/items/tree";
    protected override string Header => "demo.items.tree.header";
    protected override string HeaderDescription => "demo.items.tree.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/files", "demo.nav.screens.files");

    // The tree is named, so the fold a viewer chooses is kept in the browser between visits.
    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new TreeComponent("bucket-objects")
            .BindItems<TreeController>(static x => x.NodesGroup.Items)
            .BindStandard()
            .BindSurface<TreeController>(static x => x.TreeGroup.Surface)
            .BindIndent<TreeController>(static x => x.TreeGroup.Indent)
            .BindShowChevron<TreeController>(static x => x.TreeGroup.ShowChevron)
            .BindRowHoverable<TreeController>(static x => x.TreeGroup.RowHoverable)
            .BindRenamable<TreeController>(static x => x.EditingGroup.Renamable)
            .BindRenameOnDoubleClick<TreeController>(static x => x.EditingGroup.RenameOnDoubleClick)
            .BindRemovable<TreeController>(static x => x.EditingGroup.Removable)
            .BindDraggable<TreeController>(static x => x.EditingGroup.Draggable)
            .BindHorizontalScroll<TreeController>(static x => x.ScrollingGroup.HorizontalScroll)
            .BindVerticalScroll<TreeController>(static x => x.ScrollingGroup.VerticalScroll)
            .BindScrollFade<TreeController>(static x => x.ScrollingGroup.ScrollFade)
            .BindSelection(SelectionGroup)
            .OnItemMoveWithItemKey(nameof(TreeController.MovePreviewNode))
            .OnItemRemoveWithItemKey(nameof(TreeController.RemovePreviewNode))
            .BindBorder(BorderGroup)
            .SetMaxHeight(UILayoutLength.Absolute(160))
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 260);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(TreeGroup, "Tree"),
            DemoUI.CreateOptionSection(EditingGroup, "Editing"),
            DemoUI.CreateOptionSection(ScrollingGroup, "Scrolling"),
            DemoUI.CreateOptionSection(SelectionGroup, "Selection"),
            DemoUI.CreateOptionSection(NodesGroup, "Nodes"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        // The bucket beside the two short trees stacked, as tall together; then cross-tree transfer and single-click notes across the page.
        => [CreateFilesGroup(), DemoUI.CreateHalf(CreateSettingsGroup(), CreateLazyGroup()), CreateTransferGroup(), CreateNotesGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateIndentAndThemeMatrixGroup()])];

    /// <summary>
    /// A folder and a file open different menus: the kind names the node template, and the template carries the menu. Enter
    /// opens, a double click, F2 or the menu renames, a drag moves — and every change comes back through the controller. A box
    /// over the tree narrows it the way a list is narrowed, and the sort rules order every folder's children alike.
    /// </summary>
    private static ContainerComponent CreateFilesGroup()
    {
        return DemoUI.CreateExample("Hierarchical object browser",
            UILayout.Stack(0)
                .AddChild(new TextInputComponent(FilesFilterId)
                    .SetAppearance(UIInputAppearance.Filled)
                    .SetSearch("Filter objects")
                    .SetDebounceMilliseconds(150)
                    .SetMargin(UIThickness.All(0, 0, 0, 8))
                )
                .AddChild(new TreeComponent(TreeController.FilesTreeId)
                    .BindItems<TreeController>(static x => x.FilesGroup.Items)
                    // A node stays while it or something under it matches, and its folders stand open for as long as the box holds a word.
                    .FilterBy(FilesFilterId, IInputComponent.ValueProperty, nameof(TreeNode.Title))
                    // One order for every folder's children: folders first, then by name — the same whatever a drag or a rename did.
                    .SortBy(nameof(TreeNode.Kind), UIItemsSortDirection.Descending)
                    .SortBy(nameof(TreeNode.Title), UIItemsSortDirection.Ascending, priority: 1)
                    // Many, so several nodes go together: Shift takes a range, Ctrl adds one, and a drag or Delete on a chosen node takes them all.
                    .SetSelectionMode(UISelectionMode.Many)
                    .SetRenamable(true)
                    .SetRenameOnDoubleClick(true)
                    .SetDraggable(true)
                    // Offered to the attachments below as well, which take a copy of what is dropped on them.
                    .SetDragKind(TreeFilesGroupContext.ObjectKind)
                    .AddNodeKind(DemoStorageTree.FolderKind, node => node
                        .SetShowContextMenuButton(true)
                        // The menu's entry names the action; the node the menu was opened on is the entry's parent scope.
                        .SetContextMenu(new MenuComponent()
                            .SetItems(
                            [
                                new MenuItem { Id = TreeFilesGroupContext.NewFileAction, Title = "New object", Icon = DemoIcons.Outline(DemoIcons.File) },
                                UIMenuItems.Rename(TreeFilesGroupContext.RenameAction),
                                UIMenuItems.Delete(TreeFilesGroupContext.DeleteAction)
                            ])
                            .OnItemClick(nameof(TreeController.NodeAction), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(TreeNode.Id)))
                        )
                    )
                    .AddNodeKind(DemoStorageTree.FileKind, node => node
                        .SetShowContextMenuButton(true)
                        .SetContextMenu(new MenuComponent()
                            .SetItems(
                            [
                                UIMenuItems.Rename(TreeFilesGroupContext.RenameAction),
                                UIMenuItems.Delete(TreeFilesGroupContext.DeleteAction)
                            ])
                            .OnItemClick(nameof(TreeController.NodeAction), UIAction.ArgCurrentItemKey("action"), UIAction.ArgParent("id", nameof(TreeNode.Id)))
                        )
                    )
                    .OnItemOpenWithItemKey(nameof(TreeController.OpenNode))
                    .OnItemRenameWithItemKey(nameof(TreeController.RenameNode))
                    .OnItemMoveWithItemKey(nameof(TreeController.MoveNode))
                    .OnItemRemoveWithItemKey(nameof(TreeController.DeleteNode))
                )
                .AddChild(new TextAreaComponent()
                    .SetTitle("Attachments")
                    .SetPlaceholder("Drag objects here to attach them")
                    .BindValue<TreeController>(static x => x.FilesGroup.Attachments)
                    .OnDrop(TreeFilesGroupContext.ObjectKind, nameof(TreeController.AttachObjects))
                    .SetMargin(UIThickness.All(0, 12, 0, 0))
                ),
            note: "Client-side filtering keeps ancestor folders open; right-click for per-kind menus, double-click or F2 to rename, Delete to remove, or drag into Attachments.",
            context: FilesGroup
        );
    }

    /// <summary>
    /// Two trees and a list offering their items as one kind: a node dragged from one tree into a folder of the other goes there with
    /// everything under it; a file dragged into the list becomes a row of it, drawn by the list's own template; a row dragged back
    /// into a folder is a file of that tree again. Where it lands and what it becomes is the controller's: the drop names the kind,
    /// the source, the keys, the folder or the place, and whether it moves or copies.
    /// </summary>
    private static ContainerComponent CreateTransferGroup()
    {
        return DemoUI.CreateExample("Cross-tree & list drag and drop",
            UILayout.Columns(16,
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(DemoUI.CreateLabelled("eu-west", CreateTransferTree(TreeTransferGroupContext.EuWest, nameof(TreeTransferGroupContext.EuWestNodes)))),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(DemoUI.CreateLabelled("us-east", CreateTransferTree(TreeTransferGroupContext.UsEast, nameof(TreeTransferGroupContext.UsEastNodes)))),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(DemoUI.CreateLabelled("To review", new ItemsViewComponent(TreeTransferGroupContext.Review)
                        .BindItems<TreeTransferGroupContext>(static x => x.ReviewFiles, UIBindingScope.Relative)
                        .SetDragKind(TreeTransferGroupContext.DragKind)
                        .SetDraggable(true)
                        .SetSelectionMode(UISelectionMode.Many)
                        .OnItemMoveWithItemKey(nameof(TreeController.MoveReviewFile))
                        .OnDrop(TreeTransferGroupContext.DragKind, nameof(TreeController.DropForReview))
                        .SetSpacing(4)
                        .SetMinHeight(UILayoutLength.Absolute(160))
                        .SetTemplate(new TextComponent()
                            .BindIcon<TextItem>(static x => x.Icon, UIBindingScope.Relative)
                            .SetIconColor(UIThemeColor.Muted)
                            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                            .AsBody()
                            .BindDescription<TextItem>(static x => x.Description, UIBindingScope.Relative)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    ))
            ),
            columns: 24,
            note: "Drag files or subtrees between buckets or drop files into the review list (hold Ctrl/⌥ to copy; folders are refused by the flat review list).",
            context: TransferGroup
        );
    }

    /// <summary>One bucket of the pair: it offers its nodes as files, takes them back from the other bucket and the list, and moves its own among its folders.</summary>
    private static TreeComponent CreateTransferTree(string id, string items)
        => new TreeComponent(id)
            .BindItems(items, UIBindingScope.Relative)
            .SortBy(nameof(TreeNode.Kind), UIItemsSortDirection.Descending)
            .SortBy(nameof(TreeNode.Title), UIItemsSortDirection.Ascending, priority: 1)
            .SetSelectionMode(UISelectionMode.Many)
            .SetDraggable(true)
            .SetDragKind(TreeTransferGroupContext.DragKind)
            .OnItemMove(nameof(TreeController.MoveTransferNode), UIAction.Arg("tree", id), UIAction.ArgCurrentItemKey("id"), UIAction.ArgEventValue("index"))
            .OnDrop(TreeTransferGroupContext.DragKind, nameof(TreeController.DropIntoTree), UIAction.Arg("tree", id))
            .SetMinHeight(UILayoutLength.Absolute(160));

    /// <summary>
    /// A press on a note runs a command, which opens the note beside the tree and answers with an effect; the selection follows the
    /// press first, as in a list. A folder refuses the choice (<c>CanSelect</c> false), so a press folds it and the chosen row is always
    /// the open note. Emptied, the tree shows its own empty template.
    /// </summary>
    private static ContainerComponent CreateNotesGroup()
    {
        return DemoUI.CreateExample("Single-click expand & command",
            UILayout.Columns(16,
                new SurfaceComponent()
                    .SetPadding(UIThickness.Uniform(12))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(new TreeComponent()
                        .BindItems<TreeController>(static x => x.NotesGroup.Items)
                        .SetSelectionMode(UISelectionMode.One)
                        .BindSelectedKey<TreeController>(static x => x.NotesGroup.SelectedKey)
                        .ConfigureDefaultEmptyTemplate(empty => empty
                            .SetIcon(DemoIcons.Outline(DemoIcons.FileText))
                            .SetTitle("No notes")
                            .SetDescription("Bring them back from the actions.")
                            .SetWrapMode(UITextWrapMode.Wrap)
                        )
                        .SetDraggable(true)
                        .OnItemClickWithItemKey(nameof(TreeController.OpenNote))
                        .OnItemMoveWithItemKey(nameof(TreeController.MoveNote))
                    ),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(new TextComponent()
                        .BindTitle<TreeController>(static x => x.NotesGroup.OpenTitle)
                        .AsBody()
                        .BindDescription<TreeController>(static x => x.NotesGroup.OpenText)
                        .SetDescriptionColor(UIThemeColor.Muted)
                        .SetWrapMode(UITextWrapMode.Wrap)
                    )
            ),
            note: "Clicking a folder toggles it without selecting; clicking a note opens it beside the tree, and Alt+Arrow reorders or reparents nodes.",
            context: NotesGroup,
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                ["Clear the notes"] = nameof(TreeController.ClearNotes),
                ["Bring them back"] = nameof(TreeController.RefillNotes)
            }),
            // Across the page: the tree and the open note keep their room beside the column of controls, which at half the page cut
            // both to a few letters.
            columns: 24
        );
    }

    /// <summary>
    /// The chosen node is state the page reads: the arrows and a click choose, and the key comes back two-way. A heading refuses
    /// the choice (<c>CanSelect</c> false), so a click on it folds it.
    /// </summary>
    private static ContainerComponent CreateSettingsGroup()
    {
        return DemoUI.CreateExample("Settings as a tree",
            UILayout.Stack(0)
                .AddChild(new TreeComponent()
                    .BindItems<TreeController>(static x => x.SettingsGroup.Items)
                    .SetSelectionMode(UISelectionMode.One)
                    .BindSelectedKey<TreeController>(static x => x.SettingsGroup.SelectedKey)
                )
                .AddChild(UIText.Label("Chosen")
                    .BindDescription<TreeController>(static x => x.SettingsGroup.SelectedKey)
                    .SetMargin(UIThickness.All(0, 8, 0, 0))
                )
        );
    }

    /// <summary>
    /// A folder that says it has children and holds none asks the controller when it is opened; the children go in under it.
    /// </summary>
    private static ContainerComponent CreateLazyGroup()
    {
        return DemoUI.CreateExample("Lazy child loading on expand",
            new TreeComponent()
                .BindItems<TreeController>(static x => x.LazyGroup.Items)
                .OnItemUnfoldWithItemKey(nameof(TreeController.LoadChildren)),
            note: "Every folder here starts empty and claims children; the first unfold asks the controller, which adds them, and the next folder down does the same.",
            context: LazyGroup
        );
    }

    private static ContainerComponent CreateIndentAndThemeMatrixGroup()
    {
        TreeNode[] sample =
        [
            new() { Id = "cluster", Title = "eu-west-prod", Icon = DemoIcons.Outline(DemoIcons.Cloud), Expanded = true },
            new() { Id = "api", ParentId = "cluster", Title = "api-gateway", Icon = DemoIcons.Outline(DemoIcons.Server), BadgeTitle = "12", BadgeVariant = UIBadgeVariant.Success },
            new() { Id = "db", ParentId = "cluster", Title = "db-primary", Icon = DemoIcons.Outline(DemoIcons.Server), BadgeTitle = "WAL", BadgeVariant = UIBadgeVariant.Info }
        ];

        return DemoUI.CreateExample("Indent × chevron & dark-theme explorer matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    DemoUI.CreateLabelled("Compact indent (12 px) · chevrons shown", new TreeComponent().SetIndent(12).SetSurface(UISurfaceStyle.Surface).SetItems(sample)),
                    DemoUI.CreateLabelled("Wide indent (28 px) · ShowChevron = false", new TreeComponent().SetIndent(28).SetShowChevron(false).SetSurface(UISurfaceStyle.Surface).SetItems(sample))
                ),
                DemoUI.CreateDarkIsland(UILayout.Stack(10,
                    UIText.Label("Dark theme explorer (SetTheme)"),
                    new TreeComponent().SetSurface(UISurfaceStyle.Surface).SetRowHoverable(true).SetItems(sample)
                ))
            ),
            columns: 24
        );
    }
}
