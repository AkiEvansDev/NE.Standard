using System.Collections.Generic;
using DemoApp.Controllers.Choices.Toggle;
using DemoApp.Views.Base;

namespace DemoApp.Views.Choices.Toggle;

/// <summary>
/// One switch and every property that can be bound to it — the checkbox's page over the other drawing; then the one layout the drawing
/// is made for.
/// </summary>
/// <remarks>The label, the settings list and the control it is not are the checkbox's, shown once on its page.</remarks>
internal sealed class SwitchView : ToggleView, IUIViewDefinition
{
    public static string ViewKey => "demo.choices.switch";

    protected override string ComponentRoute => "/choices/switch";
    protected override string Header => "demo.choices.switch.header";
    protected override string HeaderDescription => "demo.choices.switch.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/settings", "demo.nav.screens.settings");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(Bind(new SwitchComponent())));

    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateRowEndGroup()], [CreateMasterDependentGroup()]), CreateInlineFlagsGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndThemeMatrixGroup()])];

    /// <summary>
    /// The layout a switch is drawn for: a settings list, the control at the far end of each row rather than in front of it.
    /// </summary>
    /// <remarks>Not a property: the row is <c>UILayout.Ends</c>, the control at its far end as wide as itself.</remarks>
    private static ContainerComponent CreateRowEndGroup()
    {
        return DemoUI.CreateExample("Trailing switch rows",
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
                        new SwitchComponent()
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
                        new SwitchComponent()
                            .SetValue(false)
                            .SetAccessibleName("Keep snapshots")
                        )
                        .SetPadding(UIThickness.All(0, 6, 0, 6))
                    )
                    .AddChild(UILayout.Ends(
                        new TextComponent()
                            .SetIcon(DemoIcons.Refresh)
                            .SetTitle("Restart on a failed health check")
                            .SetTitleType(UITextAppearance.Body)
                            .SetDescription("After three missed answers in a row")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted),
                        new SwitchComponent()
                            .SetValue(true)
                            .SetAccessibleName("Restart on a failed health check")
                        )
                        .SetPadding(UIThickness.All(0, 6, 0, 6))
                    )
                ),
            note: "A switch is a checkbox drawn as a track and a knob, for a setting that is turned on rather than agreed to; at the far end of its row the text is the subject and the switch only answers it. The label it carries and the control it is not are on [the checkbox's page](/choices/checkbox)."
        );
    }

    private static ContainerComponent CreateMasterDependentGroup()
        => DemoUI.CreateExample("Master–dependent failover policy switches",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(12,
                    new SwitchComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Shield))
                        .SetTitle("Automatic regional failover")
                        .SetDescription("Turn off to lock dependent promotion and drain switches below.")
                        .SetDescriptionColor(UIThemeColor.Muted)
                        .BindValue<FailoverSwitchGroupContext>(static x => x.MasterEnabled, UIBindingScope.Relative)
                        .OnChange(nameof(SwitchController.UpdateFailoverPolicy)),
                    new SeparatorComponent(),
                    new SwitchComponent()
                        .SetTitle("Promote standby read replica")
                        .SetBadgeTitle("RPO < 5 s")
                        .SetBadgeVariant(UIBadgeVariant.Success)
                        .BindEnabled<FailoverSwitchGroupContext>(static x => x.DependentAllowed, UIBindingScope.Relative)
                        .BindValue<FailoverSwitchGroupContext>(static x => x.PromoteReplica, UIBindingScope.Relative)
                        .OnChange(nameof(SwitchController.UpdateFailoverPolicy)),
                    new SwitchComponent()
                        .SetTitle("Drain edge VIP before DNS cutover")
                        .BindEnabled<FailoverSwitchGroupContext>(static x => x.DependentAllowed, UIBindingScope.Relative)
                        .BindValue<FailoverSwitchGroupContext>(static x => x.DrainEdge, UIBindingScope.Relative)
                        .OnChange(nameof(SwitchController.UpdateFailoverPolicy)),
                    new TextComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Shield))
                        .SetTitleType(UITextAppearance.Caption)
                        .SetTitleColor(UIThemeColor.Muted)
                        .BindTitle<FailoverSwitchGroupContext>(static x => x.PolicySummary, UIBindingScope.Relative)
                )),
            context: nameof(SwitchController.FailoverGroup)
        );

    private static ContainerComponent CreateInlineFlagsGroup()
        => DemoUI.CreateExample("Feature flags with badges, descriptions & borders",
            UILayout.Columns(16,
                new SwitchComponent()
                    .SetTitle("HTTP/3 QUIC ingress")
                    .SetDescription("Enabled on edge load balancers in eu-west and us-east.")
                    .SetDescriptionColor(UIThemeColor.Muted)
                    .SetBadgeTitle("GA")
                    .SetBadgeVariant(UIBadgeVariant.Success)
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetValue(true),
                new SwitchComponent()
                    .SetTitle("Zero-downtime kernel livepatch")
                    .SetDescription("Requires Dedicated compute hosts.")
                    .SetDescriptionColor(UIThemeColor.Muted)
                    .SetBadgeTitle("Beta")
                    .SetBadgeVariant(UIBadgeVariant.Info)
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetValue(false)
            ),
            columns: 24
        );

    private static ContainerComponent CreateSizeAndThemeMatrixGroup()
        => DemoUI.CreateExample("Size × state & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    new SwitchComponent().SetSize(UISize.Small).SetTitle("Small · On").SetValue(true),
                    new SwitchComponent().SetSize(UISize.Medium).SetTitle("Medium · On").SetValue(true),
                    new SwitchComponent().SetSize(UISize.Large).SetTitle("Large · On").SetValue(true),
                    new SwitchComponent().SetTitle("Read-only · On").SetValue(true).SetIsReadOnly(true),
                    new SwitchComponent().SetTitle("Disabled · Off").SetValue(false).SetEnabled(false)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme island"),
                        new SwitchComponent().SetTitle("Active on dark").SetValue(true),
                        new SwitchComponent().SetTitle("Inactive on dark").SetValue(false)
                    ))
            ),
            columns: 24
        );
}
