using DemoApp.Controllers.Screens;
using DemoApp.Views.Base;

namespace DemoApp.Views.Screens;

/// <summary>
/// An editor of the operator's files: the folders as a tree, the files open in a strip of tabs over the text, and a status line —
/// beside the tree from the medium width, in its place on a phone once a file is pressed (<see cref="UILayout.Panes(IVisualComponent, IVisualComponent, string, IVisualComponent?, bool, bool)"/>). The
/// strip is an items view, so every gesture on it — open, close, rename, pin, drag — is a change to one document the controller sees
/// and may refuse.
/// </summary>
internal sealed class FilesView : DemoScreenView, IUIViewDefinition
{
    public const string TabsId = "files-tabs";

    public static string ViewKey => "demo.screens.files";

    protected override string ComponentRoute => "/screens/files";
    protected override string Header => "demo.screens.files.header";
    protected override string HeaderDescription => "demo.screens.files.description";

    /// <summary>An editor's panes are the region's height from the medium width up, the text scrolling inside.</summary>
    protected override UIResponsive<UILayoutLength>? ScreenHeight => PaneHeight;

    private static readonly UIResponsive<UILayoutLength> PaneHeight = UIResponsive<UILayoutLength>.Create(UILayoutLength.Auto(), md: UILayoutLength.Fill());

    protected override IVisualComponent CreateScreen()
        => UILayout.Panes(CreateExplorer(), CreateEditor(), nameof(FilesController.Panes), splitter: true)
            .SetPadding(UIThickness.All(0, 8, 0, 24))
            .SetHeight(PaneHeight)
            .SetPlacement(1, 1, 24, 1);

    /// <summary>
    /// The folders and their files; a press on a file opens it. A folder takes no selection, so a press only folds it and the chosen
    /// row is always the open file — the same key the strip shows.
    /// </summary>
    private static SurfaceComponent CreateExplorer()
        => new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetPadding(UIThickness.All(8, 8, 8, 12))
            // Rows, not a stack: the tree takes the pane's height under its caption and scrolls in it.
            .SetContent(new ContainerComponent()
                .SetRow(1, UIGridUnit.Auto())
                .AddRow(UIGridUnit.Star())
                .SetSpacing(4)
                .AddChild(UIPage.Header(UIHeaderSize.Strip, null, "Explorer", null, UIIconButtons.New().OnClick(nameof(FilesController.NewFile))).SetPlacement(1, 1, 24, 1))
                .AddChild(new TreeComponent()
                    .BindItems<FilesController>(static x => x.Tree)
                    .SetSelectionMode(UISelectionMode.One)
                    .BindSelectedKey<FilesController>(static x => x.SelectedKey)
                    .OnItemClickWithItemKey(nameof(FilesController.OpenFile))
                    .VerticalScrollOnly()
                    .SetPlacement(1, 2, 24, 1)
                )
            );

    /// <summary>
    /// The open files over their text, and the line under them: where the file lives and what the controller last did. The strip's
    /// menu is its own — Rename, Pin, Close — with the editor's Close others before Close.
    /// </summary>
    private static SurfaceComponent CreateEditor()
        => new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetPadding(UIThickness.Uniform(0))
            // Rows, not a stack: the text takes what the strip and the status line leave, so the line never drops out of sight.
            .SetContent(new ContainerComponent()
                .SetRow(1, UIGridUnit.Auto())
                .AddRow(UIGridUnit.Star())
                .AddRow(UIGridUnit.Auto())
                .AddRow(UIGridUnit.Auto())
                // On a phone the editor stands in the tree's place: the way back to it.
                .AddChild(UIPage.Header(UIHeaderSize.Strip, UIIconButtons.Back().OnClick(nameof(FilesController.ShowExplorer)), "Explorer")
                    .ShownBelow(UIResponsiveTier.Md)
                    .SetMargin(UIThickness.All(8, 8, 8, 0))
                    .SetPlacement(1, 1, 24, 1)
                )
                .AddChild(new TabsViewComponent(TabsId)
                    .BindItems<FilesController>(static x => x.Documents)
                    .BindSelectedKey<FilesController>(static x => x.SelectedKey)
                    .SetRenamable(true)
                    .SetDraggable(true)
                    .SetTabMenuEntries(UITabMenuEntries.Rename | UITabMenuEntries.Pin | UITabMenuEntries.Close)
                    .AddTabMenuEntries(new MenuItem { Id = FilesController.CloseOthersAction, Title = "Close others", Icon = DemoIcons.Outline(DemoIcons.Close) })
                    .OnItemMenuEntry(nameof(FilesController.TabAction))
                    .OnItemRemoveWithItemKey(nameof(FilesController.CloseDocument))
                    .OnItemRenameWithItemKey(nameof(FilesController.RenameDocument))
                    // The text is the document's own: an edit stays with its tab, as an editor's buffer does until it is saved.
                    .SetPageTemplate(new CodeInputComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Code))
                        .BindTitle<DemoFileDocument>(static x => x.Title, UIBindingScope.Relative)
                        .SetExpandable()
                        .BindValue<DemoFileDocument>(static x => x.Body, UIBindingScope.Relative)
                        .BindLanguage<DemoFileDocument>(static x => x.Language, UIBindingScope.Relative)
                        .SetWrapLines()
                        .SetStatusBar(false)
                        .SetRows(18)
                        .SetHeight(PaneHeight)
                    )
                    .ConfigureDefaultEmptyTemplate(template => _ = template
                        .SetIcon(DemoIcons.Outline(DemoIcons.File))
                        .SetTitle("No file is open")
                        .SetDescription("Press one in the tree, or make a new one.")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                    .SetMargin(UIThickness.All(8, 4, 8, 0))
                    .SetPlacement(1, 2, 24, 1)
                )
                .AddChild(new SeparatorComponent().SetPlacement(1, 3, 24, 1))
                .AddChild(new ContainerComponent()
                    .SetColumn(24, UIGridUnit.Auto())
                    .SetPadding(UIThickness.All(16, 6, 16, 6))
                    .AddChild(new TextComponent()
                        .BindTitle<FilesController>(static x => x.Status)
                        .SetTitleType(UITextAppearance.Caption)
                        .SetTitleWrap(true)
                        .SetTitleColor(UIThemeColor.Muted)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetPlacement(1, 1, 23, 1)
                    )
                    .AddChild(new TextComponent()
                        .BindTitle<FilesController>(static x => x.Location)
                        .SetTitleType(UITextAppearance.Caption)
                        .SetTitleColor(UIThemeColor.Muted)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetMargin(UIThickness.All(12, 0, 0, 0))
                        .SetPlacement(24, 1, 1, 1)
                    )
                    .SetPlacement(1, 4, 24, 1)
                )
            );
}
