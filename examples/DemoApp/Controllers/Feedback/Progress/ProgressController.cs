using System;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Feedback.Progress;

/// <summary>Interactive rollout simulator driving linear and circular readings together, including indeterminate <c>null</c>.</summary>
internal sealed partial class RolloutProgressGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial decimal? Percent { get; set; } = 50;

    [RecursiveMember]
    public partial string Stage { get; set; } = "Canary shifting traffic (50 %)";

    public void Advance()
    {
        var next = Percent is decimal current ? Math.Min(100m, current + 25m) : 25m;
        Percent = next;
        Stage = next >= 100 ? "Rollout complete (100 %)" : $"Shifting fleet traffic ({next} %)";
        LogEvent(Stage);
    }

    public void SetIndeterminate()
    {
        Percent = null;
        Stage = "Waiting for health gate (indeterminate)";
        LogEvent(Stage);
    }

    public void Reset()
    {
        Percent = 0;
        Stage = "Queued (0 %)";
        LogEvent(Stage);
    }
}

/// <summary>
/// One reading of how far along something is, and every property that can be bound to it.
/// </summary>
internal sealed partial class ProgressController() : DemoStandardController
{
    [RecursiveMember]
    public partial ProgressGroupContext ProgressGroup { get; set; } = new();

    [RecursiveMember]
    public partial RolloutProgressGroupContext RolloutGroup { get; set; } = new();

    [UICommand]
    public void AdvanceRollout()
        => RolloutGroup.Advance();

    [UICommand]
    public void MakeRolloutIndeterminate()
        => RolloutGroup.SetIndeterminate();

    [UICommand]
    public void ResetRollout()
        => RolloutGroup.Reset();
}
