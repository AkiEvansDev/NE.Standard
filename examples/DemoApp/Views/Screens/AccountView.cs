using DemoApp.Controllers.Screens;
using DemoApp.Views.Base;

namespace DemoApp.Views.Screens;

/// <summary>
/// Who is signed in and what they may do, with the three kinds of press: one every account may make, one only a permission
/// allows, and one that leads to a page only a role may open. The audit trail under them is what the command filter wrote.
/// </summary>
internal sealed class AccountView : DemoScreenView, IUIViewDefinition
{
    public static string ViewKey => "demo.screens.account";

    protected override string ComponentRoute => "/screens/account";
    protected override string Header => "demo.screens.account.header";
    protected override string HeaderDescription => "demo.screens.account.description";

    protected override IVisualComponent CreateScreen()
        => UILayout.Stack(16, UILayout.Columns(16, UIAlignment.Stretch, CreateSession(), CreateReports()), CreateTokens(), CreateAudit()).SetPlacement(1, 1, 24, 1);

    private static CardComponent CreateSession()
        => UICard.Create("This session", "What SignInAsync was handed, read back from the session.", UILayout.Stack(12,
            CreateLine("User", nameof(AccountController.UserLine)),
            CreateLine("Roles", nameof(AccountController.RolesLine)),
            CreateLine("Permissions", nameof(AccountController.PermissionsLine)),
            UIPage.Fold("How authorization refusals route", false,
                UIText.Note("Missing authentication sends the viewer to SignInView with returnUrl; a missing role on a route sends to ForbiddenView; a missing permission on a command refuses with a warning toast before any [AuditCommand] filter runs.")
            ),
            UIButtons.Toolbar(
                UIButtons.Ghost("Sign out", DemoIcons.Outline(DemoIcons.Close)).OnClick(nameof(AccountController.SignOutAsync))
            )
        ), DemoIcons.Outline(DemoIcons.User));

    private static CardComponent CreateReports()
        => UICard.Create("Reports", "Every account may view; only reports.export may export; only an admin opens the console.", UILayout.Stack(12,
            UIText.Note().BindDescription<AccountController>(static x => x.ReportLine),
            UILayout.Row(8,
                UIButtons.Primary("View the revenue report").OnClick(nameof(AccountController.ViewReport)),
                UIButtons.Ghost("Export it", DemoIcons.Outline(DemoIcons.Download)).OnClick(nameof(AccountController.ExportReport)),
                UIButtons.Ghost("Open the admin console", DemoIcons.Outline(DemoIcons.Shield)).OnClick(nameof(AccountController.OpenAdmin))
            )
        ), DemoIcons.Outline(DemoIcons.FileText));

    private static CardComponent CreateTokens()
        => UICard.Create("Personal API tokens", "Scoped credentials tied to this account; each issuance and revocation is recorded by [AuditCommand].", UILayout.Stack(12,
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .BindItems<AccountController>(static x => x.ApiTokens)
                .AddTextColumn("Token", nameof(DemoApiTokenRow.Name), UIGridUnit.Star(1.6, min: 180))
                .AddTextColumn("Scope", nameof(DemoApiTokenRow.Scope), UIGridUnit.Star(1.1, min: 130))
                .AddTextColumn("Created", nameof(DemoApiTokenRow.Created), UIGridUnit.Absolute(124))
                .AddTextColumn("Last used", nameof(DemoApiTokenRow.LastUsed), UIGridUnit.Absolute(124))
                .AddColumn("Status", new TextComponent()
                    .BindBadgeTitle<DemoApiTokenRow>(static x => x.Status, UIBindingScope.Relative)
                    .BindBadgeVariant<DemoApiTokenRow>(static x => x.StatusVariant, UIBindingScope.Relative),
                    UIGridUnit.Absolute(112)
                )
                .AddColumn("", new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetSize(UISize.Small)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Close))
                    .SetTooltip("Revoke token")
                    .OnClick(nameof(AccountController.RevokeToken), UIAction.ArgCurrentItemKey("id")),
                    UIGridUnit.Absolute(48), UITextAlignment.End
                )
                .ConfigureDefaultEmptyTemplate(static empty => _ = empty.SetTitle("No active API tokens").SetDescription("Issue a new scoped token below.")),
            UIButtons.Toolbar(
                UIButtons.Outline("Issue token", DemoIcons.Outline(DemoIcons.Add)).SetSize(UISize.Small).OnClick(nameof(AccountController.IssueToken))
            )
        ), DemoIcons.Outline(DemoIcons.Lock));

    private static CardComponent CreateAudit()
        => UICard.Create("Audit trail", "Written by [AuditCommand] on this controller: who ran what, how it ended, how long it took. The filter writes after the command has answered, so a press shows up on the next read; a refused press never reaches it.", UILayout.Stack(12,
            UIText.Paragraph().BindDescription<AccountController>(static x => x.AuditLines),
            UIButtons.Toolbar(UIButtons.Ghost("Refresh", DemoIcons.Outline(DemoIcons.Refresh)).OnClick(nameof(AccountController.RefreshAudit)))
        ), DemoIcons.Outline(DemoIcons.History));

    /// <summary>A caption over the value: the label small and muted, the session's word under it in body type.</summary>
    private static TextComponent CreateLine(string label, string path)
        => new TextComponent()
            .SetTitle(label)
            .SetTitleType(UITextAppearance.Caption)
            .SetTitleColor(UIThemeColor.Muted)
            .SetDescriptionType(UITextAppearance.Body)
            .SetDescriptionColor(UIThemeColor.OnBackground)
            .BindDescription(path);
}
