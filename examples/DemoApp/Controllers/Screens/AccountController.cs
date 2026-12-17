using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using DemoApp.Security;

namespace DemoApp.Controllers.Screens;

internal sealed partial class DemoApiTokenRow : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; init; } = string.Empty;

    [RecursiveMember]
    public partial string Name { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Scope { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Created { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string LastUsed { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Status { get; set; } = "Active";

    [RecursiveMember]
    public partial UIBadgeVariant StatusVariant { get; set; } = UIBadgeVariant.Success;
}

/// <summary>
/// Any signed-in session may open this page; the commands on it are not all alike. Every command is audited by the filter on
/// the class, and the refusal of one is the framework's, before any filter runs.
/// </summary>
[UIAuthorize]
[AuditCommand]
internal sealed partial class AccountController : UIControllerBase
{
    private int _issuedTokens;

    [RecursiveMember]
    public partial string UserLine { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string RolesLine { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string PermissionsLine { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string AuditLines { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string ReportLine { get; set; } = "No report has been produced in this session.";

    [RecursiveMember(false)]
    public RecursiveCollection<DemoApiTokenRow> ApiTokens { get; } =
    [
        new() { Id = "tok-ci", Name = "orv_ci_deploy_eu", Scope = "deploys.write", Created = "14 Sep 2026", LastUsed = "4 min ago", Status = "Active", StatusVariant = UIBadgeVariant.Success },
        new() { Id = "tok-metrics", Name = "orv_grafana_ro", Scope = "metrics.read", Created = "02 Aug 2026", LastUsed = "Today, 09:12", Status = "Read-only", StatusVariant = UIBadgeVariant.Info },
        new() { Id = "tok-billing", Name = "orv_billing_sync", Scope = "reports.view", Created = "18 Jul 2026", LastUsed = "Yesterday", Status = "Active", StatusVariant = UIBadgeVariant.Success }
    ];

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        IUserSessionContext session = Context.Handle.Session;

        UserLine = session.UserId ?? "(no user id)";
        RolesLine = string.Join(", ", session.Roles);
        PermissionsLine = string.Join(", ", session.Permissions);
        AuditLines = DemoAuditLog.Read();

        return Task.CompletedTask;
    }

    /// <summary>Open to every signed-in session: the permission every account carries.</summary>
    [UICommand]
    [UIAuthorize(Permissions = DemoAccounts.ViewReportsPermission)]
    public void ViewReport()
    {
        ReportLine = $"The monthly revenue report was opened at {DateTime.Now:HH:mm:ss}.";
        AuditLines = DemoAuditLog.Read();
    }

    /// <summary>Refused for the viewer: the runtime says so in a notification, and the audit log never sees the press.</summary>
    [UICommand]
    [UIAuthorize(Permissions = DemoAccounts.ExportReportsPermission)]
    public void ExportReport()
    {
        ReportLine = $"The monthly revenue report was exported at {DateTime.Now:HH:mm:ss}.";
        AuditLines = DemoAuditLog.Read();
    }

    [UICommand]
    public void RefreshAudit()
        => AuditLines = DemoAuditLog.Read();

    [UICommand]
    public void IssueToken()
    {
        _issuedTokens++;
        var suffix = _issuedTokens.ToString(CultureInfo.InvariantCulture);
        ApiTokens.Add(new DemoApiTokenRow
        {
            Id = $"tok-issued-{suffix}",
            Name = $"orv_session_key_{suffix}",
            Scope = "reports.view",
            Created = "Today",
            LastUsed = "Just issued",
            Status = "Active",
            StatusVariant = UIBadgeVariant.Success
        });
    }

    [UICommand]
    public void RevokeToken(string id)
    {
        for (var i = 0; i < ApiTokens.Count; i++)
        {
            if (ApiTokens[i].Id == id)
            {
                ApiTokens.RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>A page a viewer may not open: the refusal is a forbidden page, not a sign-in.</summary>
    [UICommand]
    public UICommandResult OpenAdmin()
    {
        AuditLines = DemoAuditLog.Read();
        return UICommandResult.Ok([new NavigateEffect(new UINavigationRequest { Route = "/screens/admin" })]);
    }

    [UICommand]
    public async Task<UICommandResult> SignOutAsync(CancellationToken cancellationToken)
    {
        await Context.SignOutAsync(cancellationToken).ConfigureAwait(false);

        return UICommandResult.Ok([
            new ShowNotificationEffect("Signed out.", UIColorStyle.Info),
            new NavigateEffect(new UINavigationRequest { Route = "/screens/sign-in" })
        ]);
    }
}
