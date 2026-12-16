using System.Collections.Generic;
using DemoApp.Controllers.Actions;
using DemoApp.Controllers.Base;
using DemoApp.Views.Base;

namespace DemoApp.Views.Actions;

/// <summary>
/// One split button in each of its two modes, and every button property bound to both through <see cref="DemoButtonBindings"/>;
/// then the places one is written: a primary action with its variants, a toolbar of menu buttons, a menu whose entries are the
/// controller's list, and a field's end.
/// </summary>
/// <remarks>
/// Two panes because <c>Mode</c> is not bindable; the menu adds no property of its own, only entries and a command. Of the examples
/// only the targets group is bound; the others are unbound shapes with nowhere to report to.
/// </remarks>
internal sealed class SplitButtonView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ButtonGroup = nameof(SplitButtonController.ButtonGroup);
    private const string LabelGroup = nameof(SplitButtonController.LabelGroup);
    private const string BorderGroup = nameof(SplitButtonController.BorderGroup);
    private const string TargetsGroup = nameof(SplitButtonController.TargetsGroup);

    public static string ViewKey => "demo.actions.split-button";

    protected override string ComponentRoute => "/actions/split-button";
    protected override string Header => "demo.actions.split-button.header";
    protected override string HeaderDescription => "demo.actions.split-button.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/chat", "demo.nav.screens.chat");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(360,
            ("Split: the label is the command, the end opens the menu", frame => frame.AddChild(CreatePane(UISplitButtonMode.Split))),
            ("Menu: the whole button opens the menu", frame => frame.AddChild(CreatePane(UISplitButtonMode.Menu)))
        );

    private static StackPanelComponent CreatePane(UISplitButtonMode mode)
    {
        SplitButtonComponent button = DemoButtonBindings.Bind(new SplitButtonComponent(), ButtonGroup, LabelGroup, BorderGroup)
            .SetMode(mode)
            .SetItems(CreateEntries())
            .OnItemClickWithItemKey(nameof(SplitButtonController.RestartAs));

        // A menu button's own click never runs, and the renderer refuses one: only the split pane carries it.
        if (mode == UISplitButtonMode.Split)
            _ = button.OnClick(nameof(SplitButtonController.Restart));

        return UILayout.Stack(12)
            .AddChild(button)
            .AddChild(new TextComponent()
                .SetTitleType(UITextAppearance.Caption)
                .SetTitleColor(UIThemeColor.Muted)
                .BindTitle<SplitButtonController>(static x => x.LastPress)
            )
            .SetPlacement(1, 1, 24, 1);
    }

    private static MenuItem[] CreateEntries()
        =>
        [
            new() { Id = "restart-hard", Title = "Restart hard", Icon = DemoIcons.Outline(DemoIcons.Check) },
            new() { Id = "stop", Title = "Stop the server", Icon = DemoIcons.Outline(DemoIcons.History) },
            new() { Id = "rule", Kind = UIMenuItemKind.Separator },
            new() { Id = "maintenance", Title = "Move to maintenance", Icon = DemoIcons.Outline(DemoIcons.Edit), Enabled = false }
        ];

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ButtonGroup, "Button"),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateVariantsGroup()], [CreateTargetsGroup()]), CreateToolbarGroup(), CreateFieldGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateModeAndDarkMatrixGroup()])];

    /// <summary>
    /// The shape the control exists for: one obvious action, and the less common ways of doing the same thing behind it.
    /// </summary>
    private static ContainerComponent CreateVariantsGroup()
    {
        return DemoUI.CreateExample("An action and its variants",
            UILayout.Row(16)
                .AddChild(new SplitButtonComponent()
                    .SetIcon(DemoIcons.Outline(DemoIcons.Download))
                    .SetTitle("Download")
                    .SetItems([
                        new MenuItem { Id = "image", Title = "As a disk image" },
                        new MenuItem { Id = "tar", Title = "As a tarball" },
                        new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
                        new MenuItem { Id = "clone", Title = "Clone to another region", Icon = DemoIcons.Outline(DemoIcons.Copy) }
                    ])
                )
                .AddChild(new SplitButtonComponent()
                    .SetVariant(UIButtonVariant.Outline)
                    .SetTitle("Restart")
                    .SetItems([
                        new MenuItem { Id = "restart-graceful", Title = "Restart gracefully", Shortcut = "F5" },
                        new MenuItem { Id = "restart-hard", Title = "Restart hard" },
                        new MenuItem { Id = "restart-maintenance", Title = "Restart into maintenance", Enabled = false }
                    ])
                )
                .AddChild(new SplitButtonComponent()
                    .SetVariant(UIButtonVariant.Danger)
                    .SetSize(UISize.Small)
                    .SetTitle("Delete")
                    .SetItems([
                        new MenuItem { Id = "delete-all", Title = "Delete the snapshots too" },
                        new MenuItem { Id = "delete-keep", Title = "Keep the last snapshot" }
                    ])
                ),
            note: "The label runs the ordinary case; the end opens the rest. A disabled entry stays in the list and takes no press."
        );
    }

    /// <summary>
    /// Menu buttons: nothing happens on the label, every choice is in the list — the shape a toolbar's "New…" and "View" take.
    /// </summary>
    private static ContainerComponent CreateToolbarGroup()
    {
        return DemoUI.CreateExample("A toolbar of menu buttons",
            new SurfaceComponent()
                .SetPadding(UIThickness.All(12, 8, 12, 8))
                .SetContent(UILayout.Row(4)
                    .AddChild(new SplitButtonComponent()
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetIcon(DemoIcons.Outline(DemoIcons.File))
                        .SetTitle("New")
                        .SetItems([
                            new MenuItem { Id = "new-server", Title = "Server", Shortcut = "Alt+N" },
                            new MenuItem { Id = "new-subscription", Title = "Subscription" },
                            new MenuItem { Id = "new-certificate", Title = "Certificate…" }
                        ])
                    )
                    .AddChild(new SplitButtonComponent()
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetIcon(DemoIcons.Outline(DemoIcons.LayoutDashboard))
                        .SetTitle("View")
                        .SetItems([
                            new MenuItem { Id = "view-heading", Title = "Panels", Kind = UIMenuItemKind.Header },
                            new MenuItem { Id = "view-servers", Title = "Servers", Shortcut = "Ctrl+Shift+S" },
                            new MenuItem { Id = "view-regions", Title = "Regions", Shortcut = "Ctrl+Shift+R" },
                            new MenuItem { Id = "view-rule", Kind = UIMenuItemKind.Separator },
                            new MenuItem { Id = "view-invoices", Title = "Invoices" }
                        ])
                    )
                    .AddChild(new SplitButtonComponent()
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Send))
                        .SetTitle("Share")
                        .SetItems([
                            new MenuItem { Id = "share-link", Title = "Copy a link", Icon = DemoIcons.Outline(DemoIcons.Link) },
                            new MenuItem { Id = "share-mail", Title = "Send by mail", Icon = DemoIcons.Outline(DemoIcons.Mail) }
                        ])
                    )
                ),
            columns: 24,
            note: "In Menu mode the whole button is the opener and the divider goes; the chevron is the only sign of the list."
        );
    }

    /// <summary>
    /// The entries are the controller's: a bound list, a tick that moves to the target chosen last, and a target added while the
    /// page is open — the menu follows each change the way any bound collection does.
    /// </summary>
    private static ContainerComponent CreateTargetsGroup()
    {
        return DemoUI.CreateExample("Bound dynamic menu items",
            UILayout.Row(16)
                .AddChild(new SplitButtonComponent()
                    .SetIcon(DemoIcons.Outline(DemoIcons.Upload))
                    .SetTitle("Deploy")
                    .BindItems<SplitButtonController>(static x => x.TargetsGroup.Targets)
                    .OnItemClickWithItemKey(nameof(SplitButtonController.DeployTo))
                    .OnClick(nameof(SplitButtonController.Deploy))
                )
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Add))
                    .SetTitle("Add a target")
                    .OnClick(nameof(SplitButtonController.AddTarget))
                ),
            context: TargetsGroup,
            note: "The main part deploys to the ticked target; an entry deploys there and takes the tick. Add a target and open the menu again: the entry is there, the list being the controller's."
        );
    }

    /// <summary>
    /// A field's trailing action: a plain button, and a split button — the menu case with nothing more to build.
    /// </summary>
    private static ContainerComponent CreateFieldGroup()
    {
        return DemoUI.CreateExample("Split button paired with an input",
            UILayout.Columns(24,
                new TextInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("API key")
                    .SetValue("orv_live_4f9c…d21e")
                    .SetIsReadOnly(true)
                    .SetTrailingAction(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                        .SetTooltip("Generate a new key")
                    ),
                new TextInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Assignee")
                    .SetValue("Grace Kim")
                    .SetTrailingAction(new SplitButtonComponent()
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetTitle("Assign")
                        .SetItems([
                            new MenuItem { Id = "me", Title = "Assign to me", Icon = DemoIcons.Outline(DemoIcons.User) },
                            new MenuItem { Id = "team", Title = "Assign to the team", Icon = DemoIcons.Outline(DemoIcons.Groups) },
                            new MenuItem { Id = "rule", Kind = UIMenuItemKind.Separator },
                            new MenuItem { Id = "clear", Title = "Unassign" }
                        ])
                    )
            ),
            columns: 24,
            note: "The field lays the control in its row and dresses it as an adornment: whatever Size a split button is given, among a field's actions it stands as tall as a plain one, so the row stays level with the text. The clipboard example on the Text input page is the other one."
        );
    }

    private static ContainerComponent CreateModeAndDarkMatrixGroup()
        => DemoUI.CreateExample("Split vs Menu mode × Size & Dark-theme matrix",
            UILayout.Stack(16,
                UILayout.Row(10,
                    new SplitButtonComponent()
                        .SetSize(UISize.Small)
                        .SetTitle("Small Split")
                        .SetItems(CreateEntries()),
                    new SplitButtonComponent()
                        .SetSize(UISize.Medium)
                        .SetVariant(UIButtonVariant.Outline)
                        .SetTitle("Medium Outline")
                        .SetItems(CreateEntries()),
                    new SplitButtonComponent()
                        .SetSize(UISize.Large)
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Sliders))
                        .SetTitle("Large Menu")
                        .SetItems(CreateEntries()),
                    new SplitButtonComponent()
                        .SetMode(UISplitButtonMode.Menu)
                        .SetVariant(UIButtonVariant.Outline)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Settings))
                        .SetTooltip("Chevron-free overflow menu")
                        .SetItems(CreateEntries())
                ).SetWrap(true),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Row(10,
                        new SplitButtonComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Upload))
                            .SetTitle("Dark Primary Split")
                            .SetItems(CreateEntries()),
                        new SplitButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetMode(UISplitButtonMode.Menu)
                            .SetTitle("Dark Menu")
                            .SetItems(CreateEntries()),
                        new SplitButtonComponent()
                            .SetVariant(UIButtonVariant.Danger)
                            .SetTitle("Dark Danger")
                            .SetItems(CreateEntries())
                    ).SetWrap(true))
            ),
            columns: 24
        );
}
