using System.Collections.Generic;
using DemoApp.Controllers.Overlays;
using DemoApp.Views.Base;

namespace DemoApp.Views.Overlays;

/// <summary>
/// Five things a page asks a dialog for, each answered on the page itself: a confirmation, an edit, a sheet of filters,
/// a sheet of details, and a wait.
/// </summary>
/// <remarks>
/// A dialog is declared by the view, rendered closed by the shell, and opened by key — from a command that fills it first, or from a
/// press alone (the filters). The page is words, not samples:
/// every title, note, button and line is a key, in each of the demo's languages; the deploys it lists are its data.
/// </remarks>
internal sealed class DialogTestView : DemoTestView, IUIViewDefinition
{
    private const string ConfirmGroup = nameof(DialogTestController.ConfirmGroup);
    private const string EditGroup = nameof(DialogTestController.EditGroup);
    private const string FiltersGroup = nameof(DialogTestController.FiltersGroup);
    private const string DetailsGroup = nameof(DialogTestController.DetailsGroup);
    private const string ProgressGroup = nameof(DialogTestController.ProgressGroup);
    private const string RuleGroup = nameof(DialogTestController.RuleGroup);
    private const string LazyGroup = nameof(DialogTestController.LazyGroup);
    private const string StackGroup = nameof(DialogTestController.StackGroup);
    private const string Words = "demo.overlays.dialog.";

    public static string ViewKey => "demo.overlays.dialog.test";

    protected override string ComponentRoute => "/overlays/dialog";
    protected override string Header => "demo.overlays.dialog.header";
    protected override string HeaderDescription => "demo.overlays.dialog.description";

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [
            // The preset's question: a press beside it is no answer, Escape is Cancel, and both Cancel and Escape keep the release.
            UIDialogs.BoundConfirm(
                DialogTestController.ConfirmKey,
                Words + "confirm.heading",
                $"{ConfirmGroup}.{nameof(ConfirmGroupContext.Question)}",
                Words + "delete",
                nameof(DialogTestController.DeleteRelease),
                cancelCommand: nameof(DialogTestController.KeepRelease)
            ),
            // Wider than a centred dialog's own cap: the width is the dialog's to name, and the fields stretch to it.
            // Filled fields: a short form the dialog already frames, not a long one whose fields stack. Headed by the preset: its mark,
            // its title and an × that closes it as Escape does, which cancels the edit as Cancel does.
            new UIDialog
            {
                Key = DialogTestController.EditKey,
                TitleId = UIDialogs.TitleId(DialogTestController.EditKey),
                Width = UILayoutLength.Absolute(640),
                Content = UIDialogs.Content(DialogTestController.EditKey, Words + "edit.heading", UILayout.Stack(12,
                    new TextInputComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "edit.name")
                        .BindValue<DialogTestController>(static x => x.EditGroup.DraftName),
                    new TextInputComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "edit.owner")
                        .BindValue<DialogTestController>(static x => x.EditGroup.DraftOwner),
                    CreateButtons(
                        CreateButton(Words + "cancel", nameof(DialogTestController.CancelEdit), UIButtonVariant.Ghost),
                        CreateButton(Words + "save", nameof(DialogTestController.SaveEdit), UIButtonVariant.Primary)
                    )
                ), DemoIcons.Outline(DemoIcons.Edit))
            }.OnClose(nameof(DialogTestController.CancelEdit)),
            // A sheet at the left edge, not modal: the page keeps answering, so the count follows each switch as it is thrown.
            // On the page's own ground, not lifted: a drawer is part of the page, so it wears the first surface, not the second.
            new UIDialog
            {
                Key = DialogTestController.FiltersKey,
                AccessibleName = Words + "filters",
                Placement = UIDialogPlacement.Left,
                Surface = UISurfaceStyle.Background,
                Modal = false,
                Content = CreatePanel(Words + "filters",
                    CreateFilter(Words + "filters.only-failures", nameof(FiltersGroupContext.OnlyFailures)),
                    CreateFilter(Words + "filters.include-retries", nameof(FiltersGroupContext.IncludeRetries)),
                    CreateFilter(Words + "filters.last-day", nameof(FiltersGroupContext.LastDay)),
                    CreateButtons(CreateButton(Words + "close", nameof(DialogTestController.CloseFilters), UIButtonVariant.Ghost))
                )
            },
            // A sheet at the right edge over a backdrop: a click beside it, or Escape, puts the list back.
            new UIDialog
            {
                Key = DialogTestController.DetailsKey,
                AccessibleName = Words + "details.name",
                Placement = UIDialogPlacement.Right,
                Width = UILayoutLength.Absolute(480),
                Content = UILayout.Stack(12)
                    .AddChild(new TextComponent()
                        .BindTitle<DialogTestController>(static x => x.DetailsGroup.SelectedService)
                        .SetTitleType(UITextAppearance.Title)
                        .BindDescription<DialogTestController>(static x => x.DetailsGroup.SelectedStatus)
                        .BindDescriptionColor<DialogTestController>(static x => x.DetailsGroup.SelectedColor)
                    )
                    .AddChild(new ParagraphComponent()
                        .BindDescription<DialogTestController>(static x => x.DetailsGroup.SelectedDetails)
                    )
                    .AddChild(CreateButtons(CreateButton(Words + "close", nameof(DialogTestController.CloseDetails), UIButtonVariant.Ghost)))
            },
            // Nothing on it closes it: the command that showed it hides it when the work is done.
            new UIDialog
            {
                Key = DialogTestController.ProgressKey,
                AccessibleName = Words + "progress.name",
                CloseOnBackdrop = false,
                CloseOnEscape = false,
                Content = new SpinnerComponent()
                    .SetTitle(Words + "progress.spinner")
            },
            UIDialogs.Form(
                DialogTestController.RuleFormKey,
                Words + "rule.heading",
                Words + "rule.description",
                UILayout.Stack(12,
                    new TextInputComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "rule.pattern")
                        .Required(Words + "rule.pattern-required", UIValidationTrigger.Submit)
                        .BindValue<DialogTestController>(static x => x.RuleGroup.Pattern),
                    new SelectComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "rule.action")
                        .SetOptions(
                        [
                            new OptionItem { Id = "allow", Title = Words + "rule.action.allow" },
                            new OptionItem { Id = "throttle", Title = Words + "rule.action.throttle" },
                            new OptionItem { Id = "block", Title = Words + "rule.action.block" }
                        ])
                        .BindValue<DialogTestController>(static x => x.RuleGroup.Action)
                ),
                UIButtons.Primary(Words + "save").OnClick(nameof(DialogTestController.SaveRule))
            ),
            UIDialogs.Create(
                DialogTestController.LazyKey,
                Words + "lazy.heading",
                UILayout.Stack(12,
                    new ParagraphComponent()
                        .BindDescription<DialogTestController>(static x => x.LazyGroup.Diagnostics)
                ),
                DemoIcons.Outline(DemoIcons.Refresh),
                UIColumnWidth.Form
            )
            .OnOpen(nameof(DialogTestController.LoadDiagnosticsAsync))
            .BindSurfaceLoading<DialogTestController>(static x => x.LazyGroup.Loading),
            UIDialogs.Create(
                DialogTestController.StackParentKey,
                Words + "stack.heading",
                UILayout.Stack(12,
                    new SelectComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "stack.env")
                        .SetOptions(
                        [
                            new OptionItem { Id = "eu-west", Title = Words + "stack.env.eu-west" },
                            new OptionItem { Id = "eu-north", Title = Words + "stack.env.eu-north" },
                            new OptionItem { Id = "us-east", Title = Words + "stack.env.us-east" }
                        ])
                        .BindValue<DialogTestController>(static x => x.StackGroup.Environment),
                    UILayout.Row(8)
                        .AddChild(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Danger)
                            .SetTitle(Words + "stack.reset")
                            .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.StackConfirmKey))
                        )
                        .AddChild(UIDialogs.CloseButton(DialogTestController.StackParentKey))
                ),
                DemoIcons.Outline(DemoIcons.Sliders),
                UIColumnWidth.Form
            ),
            UIDialogs.Confirm(
                DialogTestController.StackConfirmKey,
                Words + "stack.confirm-title",
                Words + "stack.confirm-body",
                Words + "stack.confirm-button",
                nameof(DialogTestController.ConfirmClusterReset)
            ),
            new UIDialog
            {
                Key = DialogTestController.BottomSheetKey,
                TitleId = UIDialogs.TitleId(DialogTestController.BottomSheetKey),
                Placement = UIDialogPlacement.Bottom,
                Content = UIDialogs.Content(
                    DialogTestController.BottomSheetKey,
                    Words + "bottom.heading",
                    UILayout.Stack(8,
                        new ParagraphComponent().SetDescription(Words + "bottom.body"),
                        UIDialogs.CloseButton(DialogTestController.BottomSheetKey).SetHorizontalAlignment(UIAlignment.Start)
                    ),
                    DemoIcons.Outline(DemoIcons.List)
                )
            }
        ];

    protected override void DrawContent(WrapPanelComponent container)
    {
        TabsComponent tabs = new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1)
            .AddTab("core", Words + "tab.core", DemoUI.CreateTabPanel(
            [
                .. DemoUI.CreateColumns([CreateConfirmGroup(), CreateEditGroup()], [CreateFiltersGroup(), CreateDetailsGroup()]),
                CreateProgressGroup()
            ]))
            .AddTab("advanced", Words + "tab.advanced", DemoUI.CreateTabPanel(
            [
                .. DemoUI.CreateColumns([CreateRuleFormGroup()], [CreateLazyGroup()]),
                CreateStackedGroup()
            ]));

        _ = container.AddChild(tabs);
    }

    /// <summary>The list on the page shrinks when the dialog says Delete and stays when it says Cancel.</summary>
    private static ContainerComponent CreateConfirmGroup()
    {
        return DemoUI.CreateGroup(ConfirmGroup, Words + "confirm.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<ConfirmGroupContext>(static x => x.Releases, UIBindingScope.Relative)
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(CreateButton(Words + "confirm.delete-latest", nameof(DialogTestController.AskBeforeDelete), UIButtonVariant.Danger))
                        .AddChild(CreateButton(Words + "confirm.restore", nameof(DialogTestController.RestoreReleases), UIButtonVariant.Ghost))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "confirm.note",
            words: true
        );
    }

    /// <summary>The card shows the saved values; the dialog edits a draft, so Cancel really does cancel.</summary>
    private static ContainerComponent CreateEditGroup()
    {
        return DemoUI.CreateGroup(EditGroup, Words + "edit.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Ends(
                    new TextComponent()
                        .BindTitle<EditGroupContext>(static x => x.Name, UIBindingScope.Relative)
                        .SetTitleType(UITextAppearance.Subtitle)
                        .BindDescription<EditGroupContext>(static x => x.Owner, UIBindingScope.Relative)
                        .SetDescriptionColor(UIThemeColor.Muted),
                    CreateButton(Words + "edit", nameof(DialogTestController.BeginEdit), UIButtonVariant.Outline)
                ))
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "edit.note",
            words: true
        );
    }

    /// <summary>The dialog is shown and hidden by the command, and the page says when it finished.</summary>
    private static ContainerComponent CreateProgressGroup()
    {
        return DemoUI.CreateGroup(ProgressGroup, Words + "progress.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Ends(
                    new ParagraphComponent()
                        .BindDescription<ProgressGroupContext>(static x => x.Published, UIBindingScope.Relative),
                    new ButtonComponent()
                        .OnClickShowingLoading(nameof(DialogTestController.PublishAsync))
                        .SetVariant(UIButtonVariant.Primary)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetTitle(Words + "progress.publish")
                ))
                .SetPlacement(1, 1, 24, 1)
            ),
            columns: 24,
            note: Words + "progress.note",
            words: true
        );
    }

    /// <summary>The count on the page follows each switch while the sheet stays open beside it.</summary>
    private static ContainerComponent CreateFiltersGroup()
    {
        return DemoUI.CreateGroup(FiltersGroup, Words + "filters.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<FiltersGroupContext>(static x => x.Summary, UIBindingScope.Relative)
                    )
                    // Opened by the press alone: the sheet shows the filters as they stand, so no command fills it first.
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Outline)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetTitle(Words + "filters")
                        .SetIcon(DemoIcons.Outline(DemoIcons.Filter))
                        .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.FiltersKey))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "filters.note",
            words: true
        );
    }

    /// <summary>A row opens the sheet with its own details; the list stays where it was.</summary>
    private static ContainerComponent CreateDetailsGroup()
    {
        return DemoUI.CreateGroup(DetailsGroup, Words + "details.title",
            content => content.AddChild(new KeyValueActionComponent()
                .SetShowActions(false)
                .SetRowHoverable(true)
                .BindItems<DetailsGroupContext>(static x => x.Rows, UIBindingScope.Relative)
                .OnItemClickWithItemKey(nameof(DialogTestController.ShowDeploy))
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "details.note",
            words: true
        );
    }

    private static ContainerComponent CreateRuleFormGroup()
        => DemoUI.CreateGroup(RuleGroup, Words + "rule.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<RuleFormGroupContext>(static x => x.SavedRule, UIBindingScope.Relative)
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Primary)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Add))
                        .SetTitle(Words + "rule.open")
                        .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.RuleFormKey))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "rule.note",
            words: true
        );

    private static ContainerComponent CreateLazyGroup()
        => DemoUI.CreateGroup(LazyGroup, Words + "lazy.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<LazyDialogGroupContext>(static x => x.Diagnostics, UIBindingScope.Relative)
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Outline)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                        .SetTitle(Words + "lazy.open")
                        .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.LazyKey))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "lazy.note",
            words: true
        );

    private static ContainerComponent CreateStackedGroup()
        => DemoUI.CreateGroup(StackGroup, Words + "stack.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Ends(
                    new ParagraphComponent()
                        .BindDescription<StackedDialogGroupContext>(static x => x.ClusterLine, UIBindingScope.Relative),
                    UILayout.Row(8)
                        .AddChild(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Primary)
                            .SetTitle(Words + "stack.open")
                            .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.StackParentKey))
                        )
                        .AddChild(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetTitle(Words + "bottom.open")
                            .InteractOn(EventNames.Click, new OpenDialogEffect(DialogTestController.BottomSheetKey))
                        )
                ))
                .SetPlacement(1, 1, 24, 1)
            ),
            columns: 24,
            note: Words + "stack.note",
            words: true
        );

    private static SwitchComponent CreateFilter(string title, string property)
        => new SwitchComponent()
            .SetTitle(title)
            .BindValue($"{FiltersGroup}.{property}")
            .OnChange(nameof(DialogTestController.ApplyFilters));

    private static StackPanelComponent CreateButtons(params ButtonComponent[] buttons)
    {
        StackPanelComponent row = new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetSpacing(8)
            .SetHorizontalAlignment(UIAlignment.End);

        foreach (ButtonComponent button in buttons)
            _ = row.AddChild(button.SetHorizontalAlignment(UIAlignment.End));

        return row;
    }

    /// <summary>A title and whatever the dialog holds below.</summary>
    private static StackPanelComponent CreatePanel(string title, params IVisualComponent[] body)
    {
        // A paragraph, not a text: the title is prose, which wraps rather than ending in an ellipsis.
        ParagraphComponent heading = new ParagraphComponent()
            .SetTitle(title)
            .SetTitleType(UITextAppearance.Title)
            .SetTitleWrap(true);

        StackPanelComponent panel = UILayout.Stack(12)
            .SetMinWidth(UILayoutLength.Absolute(320))
            .AddChild(heading);

        foreach (IVisualComponent component in body)
            _ = panel.AddChild(component);

        return panel;
    }
}
