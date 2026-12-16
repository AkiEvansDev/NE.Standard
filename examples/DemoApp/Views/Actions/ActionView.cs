using System.Collections.Generic;
using DemoApp.Controllers.Actions;
using DemoApp.Controllers.Base;
using DemoApp.Views.Base;

namespace DemoApp.Views.Actions;

/// <summary>
/// One action, and every property that can be bound to it — the button's bindings plus the trailing pair; then what an action is
/// for: a column of them.
/// </summary>
/// <remarks>Everything a button can be asked is asked on the button's page; what is left is a row among rows.</remarks>
internal sealed class ActionView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ButtonGroup = nameof(ActionController.ButtonGroup);
    private const string ActionGroup = nameof(ActionController.ActionGroup);
    private const string LabelGroup = nameof(ActionController.LabelGroup);
    private const string BorderGroup = nameof(ActionController.BorderGroup);

    public static string ViewKey => "demo.actions.action";

    protected override string ComponentRoute => "/actions/action";
    protected override string Header => "demo.actions.action.header";
    protected override string HeaderDescription => "demo.actions.action.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(
            DemoButtonBindings.Bind(new ActionComponent(), ButtonGroup, LabelGroup, BorderGroup)
                .BindTrailingText<ActionController>(static x => x.ActionGroup.TrailingText)
                .BindTrailingIcon<ActionController>(static x => x.ActionGroup.TrailingIcon)
                .BindShowChevron<ActionController>(static x => x.ActionGroup.ShowChevron)
                .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ButtonGroup, "Button"),
            DemoUI.CreateOptionSection(ActionGroup, "Action"),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateSettingsGroup(), .. DemoUI.CreateColumns([CreateMenuGroup()], [CreateAgainstButtonGroup()])];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateVariantAndDarkMatrixGroup()])];

    /// <summary>
    /// The settings screen: every row a mark, a name, a line of explanation, and its state at the far end.
    /// </summary>
    private static ContainerComponent CreateSettingsGroup()
    {
        UIResponsive<UILayoutLength> columnWidth = UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), sm: UILayoutLength.Absolute(380));

        return DemoUI.CreateExample("A settings screen",
            // The sections run across rather than down: three columns of rows is a settings screen, one column is a list.
            UILayout.Row(32)
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .SetWidth(columnWidth)
                    .SetSpacing(4)
                    .AddChild(new TextComponent()
                        .SetTitle("Account")
                        .SetTitleType(UITextAppearance.Overline)
                        .SetTitleColor(UIThemeColor.Muted)
                    )
                    .AddChild(new ActionComponent()
                        // The same Icon property carrying a picture instead of a glyph name, drawn round: a person.
                        .SetIcon(DemoImages.Avatar)
                        .SetIconShape(UIShape.Circle)
                        .SetTitle("Profile")
                        .SetDescription("Robin Hale · Admin")
                        .SetTrailingText("Signed in")
                        .SetUrl("/screens/account")
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Lock)
                        .SetTitle("Password")
                        .SetDescription("Last changed 8 months ago")
                        .SetTrailingText("Change")
                        .SetUrl("/screens/account")
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Shield)
                        .SetTitle("Two-factor authentication")
                        .SetDescription("Asked on a new device")
                        .SetBadgeTitle("Recommended")
                        .SetBadgeVariant(UIBadgeVariant.Warning)
                        .SetUrl("/screens/settings")
                    )
                )
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .SetWidth(columnWidth)
                    .SetSpacing(4)
                    .AddChild(new TextComponent()
                        .SetTitle("Notifications")
                        .SetTitleType(UITextAppearance.Overline)
                        .SetTitleColor(UIThemeColor.Muted)
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Bell)
                        .SetTitle("Deploys")
                        .SetTrailingText("On")
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Mail)
                        .SetTitle("Weekly digest")
                        .SetTrailingText("Off")
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.ExternalLink)
                        .SetTitle("Fleet console")
                        .SetDescription("Opens live cluster status")
                        // A named glyph replaces the built-in chevron, saying the row leaves the current panel.
                        .SetTrailingIcon(DemoIcons.ExternalLink)
                        .SetUrl("/screens/admin")
                    )
                )
                .AddChild(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Vertical)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .SetWidth(columnWidth)
                    .SetSpacing(4)
                    .AddChild(new TextComponent()
                        .SetTitle("Danger zone")
                        .SetTitleType(UITextAppearance.Overline)
                        .SetTitleColor(UIThemeColor.Muted)
                    )
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Alert)
                        .SetVariant(UIButtonVariant.Danger)
                        .SetTitle("Delete this server")
                        .SetDescription("Cannot be undone")
                    )
                ),
            columns: 24
        );
    }

    /// <summary>
    /// The same rows with no ground and no chevron, which is what a menu or a popover wants.
    /// </summary>
    private static ContainerComponent CreateMenuGroup()
    {
        return DemoUI.CreateExample("Frameless action rows inside a card",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetHorizontalAlignment(UIAlignment.Start)
                .SetPadding(UIThickness.Uniform(6))
                .SetContent(UILayout.Stack(2)
                    .SetWidth(UILayoutLength.Absolute(260))
                    // No chevron: in a popover it would promise a submenu, and TrailingIcon cannot say that (unset draws it).
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Edit))
                        .SetTitle("Rename")
                    )
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                        .SetTitle("Duplicate")
                        .SetTrailingText("Ctrl+D")
                    )
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Download))
                        .SetTitle("Export")
                    )
                    // Not Type.Danger: the row keeps its ghost ground and colours only its own label.
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Alert))
                        .SetTitle("Delete")
                        .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                    )
                )
        );
    }

    /// <summary>
    /// The pair, running the same command: a button takes the room its word needs, a row fills the width it is given.
    /// </summary>
    private static ContainerComponent CreateAgainstButtonGroup()
    {
        return DemoUI.CreateExample("ActionComponent vs ButtonComponent",
            // One column and one width for both, or how much of the offered width each takes cannot be seen.
            new SurfaceComponent()
                .SetHorizontalAlignment(UIAlignment.Start)
                .SetContent(UILayout.Stack(8)
                    .SetWidth(UILayoutLength.Absolute(300))
                    .AddChild(UIText.Label("ButtonComponent"))
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        // Asked for: a button centres itself, and the two only compare from the same edge.
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Bell))
                        .SetTitle("Notifications")
                        .SetDescription("Mailed to on-call")
                        .SetDescriptionType(UITextAppearance.Caption)
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(UIText.Label("ActionComponent"))
                    .AddChild(new ActionComponent()
                        .SetIcon(DemoIcons.Bell)
                        .SetTitle("Notifications")
                        .SetDescription("Mailed to on-call")
                        .SetTrailingText("On")
                    )
                )
        );
    }

    private static ContainerComponent CreateVariantAndDarkMatrixGroup()
        => DemoUI.CreateExample("Variant × Size & Dark-theme action row matrix",
            UILayout.Columns(16,
                UILayout.Stack(8,
                    new ActionComponent().SetSize(UISize.Small).SetIcon(DemoIcons.Outline(DemoIcons.Server)).SetTitle("Small Outline row").SetTrailingText("12 pods"),
                    new ActionComponent().SetVariant(UIButtonVariant.Primary).SetIcon(DemoIcons.Outline(DemoIcons.Upload)).SetTitle("Primary CTA action row").SetDescription("Promote revision 2.5.0"),
                    new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.FileText)).SetTitle("Ghost navigation row").SetTrailingText("Read"),
                    new ActionComponent().SetEnabled(false).SetIcon(DemoIcons.Outline(DemoIcons.Lock)).SetTitle("Disabled row").SetTrailingText("Locked")
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(8,
                        new ActionComponent().SetIcon(DemoIcons.Outline(DemoIcons.Shield)).SetTitle("Dark · TLS certificates").SetTrailingText("Valid"),
                        new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.History)).SetTitle("Dark · Audit log").SetTrailingText("48 events"),
                        new ActionComponent().SetVariant(UIButtonVariant.Danger).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetTitle("Dark · Drain node").SetDescription("Graceful 60 s timeout")
                    ))
            ),
            columns: 24
        );
}
