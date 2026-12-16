using System.Collections.Generic;
using DemoApp.Controllers.Choices.Toggle;
using DemoApp.Views.Base;

namespace DemoApp.Views.Choices.Toggle;

/// <summary>
/// One checkbox and every property that can be bound to it; then a list of settings answered one at a time, the control at a row's
/// far end, the label that makes each answerable, and the control it is not.
/// </summary>
/// <remarks>
/// <c>BadgePlacement</c> has a row that shows nothing: a toggle is as wide as its text, so both placements agree. The switch is the
/// same component drawn differently, so its page keeps only the layout its drawing is made for and points here for the rest.
/// </remarks>
internal sealed class CheckboxView : ToggleView, IUIViewDefinition
{
    public static string ViewKey => "demo.choices.checkbox";

    protected override string ComponentRoute => "/choices/checkbox";
    protected override string Header => "demo.choices.checkbox.header";
    protected override string HeaderDescription => "demo.choices.checkbox.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/sign-up", "demo.nav.screens.sign-up");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(Bind(new CheckboxComponent())));

    protected override IVisualComponent[] CreateExamples()
        // Two balanced pairs above a full-width rich-labels band.
        => [.. DemoUI.CreateColumns([CreateSettingsGroup(), CreateTriStateGroup()], [CreateAgainstRadioGroup(), CreateRowEndGroup()]), CreateLabelGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndStateMatrixGroup()])];

    /// <summary>The ordinary case: a list of independent settings, each answered on its own.</summary>
    private static ContainerComponent CreateSettingsGroup()
    {
        return DemoUI.CreateExample("Independent boolean options",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(10)
                    .AddChild(new CheckboxComponent()
                        .SetTitle("Take automatic backups")
                        .SetValue(true)
                    )
                    .AddChild(new CheckboxComponent()
                        .SetTitle("Notify the on-call engineer")
                        .SetValue(true)
                    )
                    .AddChild(new CheckboxComponent()
                        .SetTitle("Restart the server on a failed health check")
                        .SetValue(false)
                    )
                    .AddChild(new CheckboxComponent()
                        .SetTitle("Keep snapshots for thirty days")
                        .SetValue(false)
                    )
                )
        );
    }

    /// <summary>
    /// The other layout a settings screen uses: the control at the far end of the row rather than in front of it.
    /// </summary>
    /// <remarks>Not a property: the row is <c>UILayout.Ends</c>, the control at its far end as wide as itself.</remarks>
    private static ContainerComponent CreateRowEndGroup()
    {
        return DemoUI.CreateExample("Trailing row alignment",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(4)
                    .AddChild(UILayout.Ends(
                        new TextComponent()
                            .SetIcon(DemoIcons.Bell)
                            .SetTitle("Deploy notifications")
                            .SetTitleType(UITextAppearance.Body)
                            .SetDescription("Mailed to the admins on call")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted),
                        new CheckboxComponent()
                            .SetValue(true)
                            .SetAccessibleName("Deploy notifications")
                        )
                        .SetPadding(UIThickness.All(0, 6, 0, 6))
                    )
                    .AddChild(UILayout.Ends(
                        new TextComponent()
                            .SetIcon(DemoIcons.History)
                            .SetTitle("Keep snapshots")
                            .SetTitleType(UITextAppearance.Body)
                            .SetDescription("Thirty days, then they are dropped")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted),
                        new CheckboxComponent()
                            .SetValue(false)
                            .SetAccessibleName("Keep snapshots")
                        )
                        .SetPadding(UIThickness.All(0, 6, 0, 6))
                    )
                ),
            note: "In front of the text the control is the row's subject; at the far end the text is, and the control only answers it."
        );
    }

    /// <summary>
    /// The label is a whole text component — icon, second line, badge, tooltip, help — which is what makes the question answerable.
    /// </summary>
    private static ContainerComponent CreateLabelGroup()
    {
        return DemoUI.CreateExample("Descriptions, icons, badges & help",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(24,
                    UILayout.Stack(12)
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Take automatic backups")
                            .SetDescription("**Every night**, into the region's object storage.")
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetValue(true)
                        )
                        .AddChild(new CheckboxComponent()
                            .SetIcon(DemoIcons.Shield)
                            .SetTitle("Two-factor authentication")
                            .SetDescription("A *second step* on a new device.")
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetBadgeTitle("Recommended")
                            .SetBadgeVariant(UIBadgeVariant.Success)
                            .SetValue(true)
                        )
                        .AddChild(new CheckboxComponent()
                            .SetIcon(DemoIcons.Alert)
                            .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                            .SetTitle("Allow public IPv4")
                            .SetDescription("**The server answers the whole internet.**")
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetBadgeTitle("Dangerous")
                            .SetBadgeVariant(UIBadgeVariant.Danger)
                            .SetValue(false)
                        ),
                    UILayout.Stack(12)
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Send a weekly digest")
                            .SetTooltip("Sent on **Monday at 09:00** in the account's own timezone — see [the docs](/screens/article).")
                            .SetValue(true)
                        )
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Delete the snapshots with the server")
                            .SetHelp("Off, they are kept for thirty days and billed as storage.")
                            .SetValue(false)
                        )
                )),
            columns: 24,
            note: "The last one carries a help badge (`SetHelp`): a press on it shows its words and leaves the box as it was, since the badge is not part of the label. It is no stop of its own: its words describe the checkbox."
        );
    }

    /// <summary>
    /// The control this one is not: one question with several answers is a radio group.
    /// </summary>
    /// <remarks>Side by side rather than stacked, or the two read as one list instead of as a choice between two controls.</remarks>
    private static ContainerComponent CreateAgainstRadioGroup()
    {
        return DemoUI.CreateExample("Checkboxes vs RadioGroup",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(24,
                    DemoUI.CreateLabelled("Two checkboxes, two answers", UILayout.Stack(8)
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Notify by email")
                            .SetValue(true)
                        )
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Notify by chat")
                            .SetValue(true)
                        )
                    ),
                    DemoUI.CreateLabelled("A radio group, exactly one", new RadioGroupComponent()
                        .SetTitle("Notify me by")
                        .SetOptions(
                        [
                            new OptionItem { Id = "email", Title = "Email" },
                            new OptionItem { Id = "chat", Title = "Chat" },
                            new OptionItem { Id = "none", Title = "Not at all" }
                        ])
                        .SetValue("email")
                    )
                )),
            note: "Building a one-of-several choice out of several checkboxes is the mistake this group exists to head off."
        );
    }

    private static ContainerComponent CreateTriStateGroup()
        => DemoUI.CreateExample("Live tri-state parent & child permissions (Indeterminate null)",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(10,
                    new CheckboxComponent()
                        .SetTitle("Grant all operator permissions")
                        .BindValue<PermissionsToggleGroupContext>(static x => x.AllSelected, UIBindingScope.Relative)
                        .OnChange(nameof(CheckboxController.ToggleAllPermissions)),
                    new SeparatorComponent(),
                    UILayout.Stack(8)
                        .SetMargin(UIThickness.All(20, 0, 0, 0))
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Read production logs")
                            .BindValue<PermissionsToggleGroupContext>(static x => x.ReadLogs, UIBindingScope.Relative)
                            .OnChange(nameof(CheckboxController.UpdateChildPermission))
                        )
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Deploy to staging clusters")
                            .BindValue<PermissionsToggleGroupContext>(static x => x.DeployStaging, UIBindingScope.Relative)
                            .OnChange(nameof(CheckboxController.UpdateChildPermission))
                        )
                        .AddChild(new CheckboxComponent()
                            .SetTitle("Rotate signing keys")
                            .BindValue<PermissionsToggleGroupContext>(static x => x.RotateKeys, UIBindingScope.Relative)
                            .OnChange(nameof(CheckboxController.UpdateChildPermission))
                        ),
                    new TextComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Shield))
                        .SetTitleType(UITextAppearance.Caption)
                        .SetTitleColor(UIThemeColor.Muted)
                        .BindTitle<PermissionsToggleGroupContext>(static x => x.Summary, UIBindingScope.Relative)
                )),
            context: nameof(CheckboxController.PermissionsGroup),
            note: "`bool?` `null` renders the indeterminate dash when some — not all — children are ticked."
        );

    private static ContainerComponent CreateSizeAndStateMatrixGroup()
        => DemoUI.CreateExample("Size × state & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    UIText.Label("Sizes (Small · Medium · Large)"),
                    new CheckboxComponent().SetSize(UISize.Small).SetTitle("Small checked").SetValue(true),
                    new CheckboxComponent().SetSize(UISize.Medium).SetTitle("Medium indeterminate (null)"),
                    new CheckboxComponent().SetSize(UISize.Large).SetTitle("Large checked").SetValue(true),
                    new CheckboxComponent().SetTitle("Read-only checked").SetValue(true).SetIsReadOnly(true),
                    new CheckboxComponent().SetTitle("Disabled checked").SetValue(true).SetEnabled(false)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme island"),
                        new CheckboxComponent().SetTitle("Checked on dark").SetValue(true),
                        new CheckboxComponent().SetTitle("Indeterminate on dark"),
                        new CheckboxComponent().SetTitle("Unchecked on dark").SetValue(false)
                    ))
            ),
            columns: 24
        );
}
