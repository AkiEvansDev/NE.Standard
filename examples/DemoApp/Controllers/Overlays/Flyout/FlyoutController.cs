using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Overlays.Flyout;

/// <summary>Live filter state and lazy-loaded replica health inside anchored flyout examples.</summary>
internal sealed partial class FilterPanelGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial bool IsOpen { get; set; }

    [RecursiveMember]
    public partial bool ProductionOnly { get; set; } = true;

    [RecursiveMember]
    public partial bool FailuresOnly { get; set; }

    [RecursiveMember]
    public partial string AppliedSummary { get; set; } = "Active: production only";

    public void Apply()
    {
        IsOpen = false;
        AppliedSummary = (ProductionOnly, FailuresOnly) switch
        {
            (true, true) => "Active: production · failures only",
            (true, false) => "Active: production only",
            (false, true) => "Active: all environments · failures only",
            (false, false) => "Active: all environments · all deploys"
        };
        LogEvent(AppliedSummary);
    }
}

/// <summary>Lazy inspection flyout populated via <c>OnOpen</c> while showing surface loading.</summary>
internal sealed partial class LazyFlyoutGroupContext : DemoGroupContext
{
    private int _reads;

    [RecursiveMember]
    public partial string ProbeLine { get; set; } = "Open the panel to sample live replica latency.";

    public void RecordSample()
    {
        _reads++;
        var p95 = 12 + (_reads * 4 % 18);
        ProbeLine = $"Sample #{_reads} at {DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)} — 8/8 replicas healthy · p95 {p95} ms.";
        LogEvent($"OnOpen sampled replica health (#{_reads})");
    }
}

/// <summary>
/// One hanging panel, and every property that can be bound to it.
/// </summary>
internal sealed partial class FlyoutController() : DemoStandardController
{
    [RecursiveMember]
    public partial FlyoutGroupContext FlyoutGroup { get; set; } = new();

    [RecursiveMember]
    public partial FilterPanelGroupContext FilterPanelGroup { get; set; } = new();

    [RecursiveMember]
    public partial LazyFlyoutGroupContext LazyGroup { get; set; } = new();

    [UICommand]
    public void ApplyFilterPanel()
        => FilterPanelGroup.Apply();

    [UICommand]
    public async Task LoadReplicaHealthAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(550, cancellationToken).ConfigureAwait(false);
        LazyGroup.RecordSample();
    }

    [UICommand]
    public void CloseReplicaHealth()
        => LazyGroup.LogEvent("OnClose: inspection panel dismissed");
}
