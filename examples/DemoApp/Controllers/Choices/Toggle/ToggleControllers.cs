using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs;

namespace DemoApp.Controllers.Choices.Toggle;

/// <summary>Live tri-state parent checkbox (<see langword="null"/> when mixed) synced two-way with three child permissions.</summary>
internal sealed partial class PermissionsToggleGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial bool? AllSelected { get; set; }

    [RecursiveMember]
    public partial bool? ReadLogs { get; set; } = true;

    [RecursiveMember]
    public partial bool? DeployStaging { get; set; } = true;

    [RecursiveMember]
    public partial bool? RotateKeys { get; set; } = false;

    [RecursiveMember]
    public partial string Summary { get; set; } = "2 of 3 permissions granted (parent is indeterminate)";

    public void ApplyParent()
    {
        var grant = AllSelected == true;
        ReadLogs = grant;
        DeployStaging = grant;
        RotateKeys = grant;
        AllSelected = grant;
        Describe();
    }

    public void SyncFromChildren()
    {
        var count = (ReadLogs == true ? 1 : 0) + (DeployStaging == true ? 1 : 0) + (RotateKeys == true ? 1 : 0);
        AllSelected = count switch
        {
            0 => false,
            3 => true,
            _ => null
        };
        Describe();
    }

    private void Describe()
    {
        var count = (ReadLogs == true ? 1 : 0) + (DeployStaging == true ? 1 : 0) + (RotateKeys == true ? 1 : 0);
        Summary = count switch
        {
            0 => "0 of 3 permissions granted (all off)",
            3 => "3 of 3 permissions granted (all on)",
            _ => $"{count} of 3 permissions granted (parent is indeterminate)"
        };
        LogEvent(Summary);
    }
}

/// <summary>Master failover switch controlling dependent DNS and replica promotion switches.</summary>
internal sealed partial class FailoverSwitchGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial bool? MasterEnabled { get; set; } = true;

    [RecursiveMember]
    public partial bool DependentAllowed { get; set; } = true;

    [RecursiveMember]
    public partial bool? PromoteReplica { get; set; } = true;

    [RecursiveMember]
    public partial bool? DrainEdge { get; set; } = false;

    [RecursiveMember]
    public partial string PolicySummary { get; set; } = "Active: automatic failover · replica promotion on";

    public void Refresh()
    {
        var on = MasterEnabled == true;
        DependentAllowed = on;
        PolicySummary = !on
            ? "Paused: manual failover only (dependent switches locked)"
            : $"Active: replica promotion {(PromoteReplica == true ? "on" : "off")} · edge drain {(DrainEdge == true ? "on" : "off")}";
        LogEvent(PolicySummary);
    }
}

/// <summary>
/// The controller both toggle pages run on; a checkbox and a switch are the same component drawn differently.
/// </summary>
/// <remarks>The label sample is passed in, being the one thing the two pages do not share.</remarks>
internal abstract partial class ToggleController(string sampleTitle, string sampleDescription) : DemoStandardController
{
    [RecursiveMember]
    public partial ToggleValueGroupContext ValueGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextLabelGroupContext LabelGroup { get; set; } = new(sampleTitle, sampleDescription);

    [RecursiveMember]
    public partial BorderGroupContext BorderGroup { get; set; } = new();
}

internal sealed partial class CheckboxController() : ToggleController("Take automatic backups", "Every server is snapshotted each night.")
{
    [RecursiveMember]
    public partial PermissionsToggleGroupContext PermissionsGroup { get; set; } = new();

    [UICommand]
    public void ToggleAllPermissions()
        => PermissionsGroup.ApplyParent();

    [UICommand]
    public void UpdateChildPermission()
        => PermissionsGroup.SyncFromChildren();
}

internal sealed partial class SwitchController() : ToggleController("Restart a stuck server", "One that stops answering restarts.")
{
    [RecursiveMember]
    public partial FailoverSwitchGroupContext FailoverGroup { get; set; } = new();

    [UICommand]
    public void UpdateFailoverPolicy()
        => FailoverGroup.Refresh();
}
