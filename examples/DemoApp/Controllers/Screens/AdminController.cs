using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DemoApp.Security;

namespace DemoApp.Controllers.Screens;

internal sealed partial class DemoAdminNodeRow : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; init; } = string.Empty;

    [RecursiveMember]
    public partial string Host { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Region { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Plan { get; set; } = string.Empty;

    [RecursiveMember]
    public partial decimal CpuPercent { get; set; }

    [RecursiveMember]
    public partial string Latency { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string State { get; set; } = "Healthy";

    [RecursiveMember]
    public partial UIBadgeVariant StateVariant { get; set; } = UIBadgeVariant.Success;
}

internal sealed class DemoAdminFleetSource : UIItemSourceBase<DemoAdminNodeRow>
{
    private readonly List<DemoAdminNodeRow> _nodes = CreateInitialNodes();

    public IReadOnlyList<DemoAdminNodeRow> AllNodes => _nodes;

    public void Reset()
    {
        _nodes.Clear();
        _nodes.AddRange(CreateInitialNodes());
    }

    protected override Task<UIItemWindow<DemoAdminNodeRow>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var total = _nodes.Count;
        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.End => total - request.Count,
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            _ => 0
        };
        start = Math.Clamp(start, 0, Math.Max(0, total - 1));
        var count = Math.Max(0, Math.Min(request.Count, total - start));
        DemoAdminNodeRow[] slice = [.. _nodes.Skip(start).Take(count)];

        return Task.FromResult(new UIItemWindow<DemoAdminNodeRow>(slice)
        {
            Offset = start,
            TotalCount = total,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + count < total
        });
    }

    private static List<DemoAdminNodeRow> CreateInitialNodes()
        =>
        [
            new() { Id = "api-eu-west-1", Host = "api-eu-west-1", Region = "eu-west", Plan = "Pro · 4 vCPU", CpuPercent = 42, Latency = "14 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "api-eu-west-2", Host = "api-eu-west-2", Region = "eu-west", Plan = "Pro · 4 vCPU", CpuPercent = 38, Latency = "16 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "db-us-east-2", Host = "db-us-east-2", Region = "us-east", Plan = "Dedicated · 16 vCPU", CpuPercent = 78, Latency = "48 ms", State = "Elevated", StateVariant = UIBadgeVariant.Warning },
            new() { Id = "cache-eu-north-1", Host = "cache-eu-north-1", Region = "eu-north", Plan = "Standard · 2 vCPU", CpuPercent = 24, Latency = "8 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "worker-ap-south-1", Host = "worker-ap-south-1", Region = "ap-south", Plan = "Pro · 4 vCPU", CpuPercent = 64, Latency = "31 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "queue-eu-central-1", Host = "queue-eu-central-1", Region = "eu-central", Plan = "Standard · 2 vCPU", CpuPercent = 52, Latency = "12 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "storage-eu-west-1", Host = "storage-eu-west-1", Region = "eu-west", Plan = "Dedicated · 16 vCPU", CpuPercent = 30, Latency = "22 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success },
            new() { Id = "billing-eu-west-1", Host = "billing-eu-west-1", Region = "eu-west", Plan = "Pro · 4 vCPU", CpuPercent = 46, Latency = "18 ms", State = "Healthy", StateVariant = UIBadgeVariant.Success }
        ];
}

/// <summary>
/// A page for the admin role alone: a viewer who reaches for it is sent to the forbidden page with the route named, and an
/// anonymous session to the sign-in page. The commands are audited like the account's.
/// </summary>
[UIAuthorize(DemoAccounts.AdminRole)]
[AuditCommand]
internal sealed partial class AdminController : UIControllerBase
{
    public const string FleetTableId = "admin-fleet-table";
    public const int FleetPageSize = 4;

    [RecursiveMember]
    public partial string KeyLine { get; set; } = "The signing key was issued when Orvane Cloud was set up.";

    [RecursiveMember]
    public partial string AuditLines { get; set; } = string.Empty;

    [RecursiveMember(false)]
    public DemoAdminFleetSource Fleet { get; } = new();

    [RecursiveMember]
    public partial IReadOnlyList<string>? SelectedNodes { get; set; } = ["db-us-east-2"];

    [RecursiveMember(false)]
    public RecursiveCollection<ButtonItem> FleetCommands { get; } =
    [
        new() { Id = "drain", Title = "Drain selected", Icon = DemoIcons.Outline(DemoIcons.Alert), Size = UISize.Small, Variant = UIButtonVariant.Ghost, IsContent = true },
        new() { Id = "rebalance", Title = "Rebalance load", Icon = DemoIcons.Outline(DemoIcons.Refresh), Size = UISize.Small, Variant = UIButtonVariant.Ghost, IsContent = true },
        new() { Id = "reset", Title = "Reset fleet", Icon = DemoIcons.Outline(DemoIcons.Undo), Group = "reset", Size = UISize.Small, Variant = UIButtonVariant.Ghost, IsContent = true }
    ];

    [RecursiveMember]
    public partial string FleetNote { get; set; } = "8 regional nodes across 5 regions · 1 selected.";

    [RecursiveMember]
    public partial decimal CanaryProgress { get; set; } = 68;

    protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        AuditLines = DemoAuditLog.Read();
        await Fleet.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, FleetPageSize), cancellationToken).ConfigureAwait(false);
    }

    [UICommand]
    public async Task RotateKeyAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(400, cancellationToken).ConfigureAwait(false);

        KeyLine = $"The signing key was rotated at {DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}; sessions signed with the old one end at their next request.";
        AuditLines = DemoAuditLog.Read();
    }

    /// <summary>A command that fails: the filter records the failure, and the runtime says the command failed.</summary>
    [UICommand]
    public UICommandResult PurgeAudit()
    {
        AuditLines = DemoAuditLog.Read();
        return UICommandResult.Fail("The audit trail cannot be purged from the console.", [new ShowNotificationEffect("Refused by the command itself, not by the authorization check.", UIColorStyle.Warning)]);
    }

    [UICommand]
    public void RefreshAudit()
        => AuditLines = DemoAuditLog.Read();

    [UICommand]
    public async Task RunFleetCommandAsync(string id, CancellationToken cancellationToken)
    {
        HashSet<string> targets = [.. SelectedNodes ?? []];

        if (id == "reset")
        {
            Fleet.Reset();
            SelectedNodes = ["db-us-east-2"];
            FleetNote = "Fleet restored to baseline across all 8 nodes.";
            await Fleet.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, FleetPageSize), cancellationToken).ConfigureAwait(false);
            return;
        }

        if (targets.Count == 0)
        {
            FleetNote = "Tick at least one node in the table first.";
            return;
        }

        foreach (DemoAdminNodeRow node in Fleet.AllNodes)
        {
            if (!targets.Contains(node.Id))
                continue;

            if (id == "drain")
            {
                node.State = "Draining";
                node.StateVariant = UIBadgeVariant.Info;
                node.CpuPercent = 8;
            }
            else if (id == "rebalance")
            {
                node.State = "Healthy";
                node.StateVariant = UIBadgeVariant.Success;
                node.CpuPercent = 36;
            }
        }

        FleetNote = $"{(id == "drain" ? "Drained" : "Rebalanced")} {targets.Count.ToString(CultureInfo.InvariantCulture)} node(s) at {DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}.";
    }

    [UICommand]
    public void AdvanceCanary()
        => CanaryProgress = CanaryProgress >= 100 ? 20 : Math.Min(100, CanaryProgress + 20);

    [UICommand]
    public UICommandResult BackToAccount()
    {
        AuditLines = DemoAuditLog.Read();
        return UICommandResult.Ok([new NavigateEffect(new UINavigationRequest { Route = "/screens/account" })]);
    }
}
