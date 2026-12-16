using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Feedback.Spinner;

/// <summary>Live region swap between a <c>SpinnerComponent</c> placeholder and loaded metrics.</summary>
internal sealed partial class FetchRegionGroupContext : DemoGroupContext
{
    private int _fetches;

    [RecursiveMember]
    public partial UIVisibility SpinnerVisibility { get; set; } = UIVisibility.Collapsed;

    [RecursiveMember]
    public partial UIVisibility DataVisibility { get; set; } = UIVisibility.Visible;

    [RecursiveMember]
    public partial string Summary { get; set; } = "148 deploys · 99.94 % success · p95 18 ms";

    public void Begin()
    {
        SpinnerVisibility = UIVisibility.Visible;
        DataVisibility = UIVisibility.Collapsed;
    }

    public void Complete()
    {
        _fetches++;
        SpinnerVisibility = UIVisibility.Collapsed;
        DataVisibility = UIVisibility.Visible;
        Summary = $"Refreshed #{_fetches} at {DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)} · 150 deploys · p95 16 ms";
        LogEvent(Summary);
    }
}

/// <summary>
/// One waiting mark, and every property that can be bound to it.
/// </summary>
internal sealed partial class SpinnerController() : DemoStandardController
{
    [RecursiveMember]
    public partial SpinnerGroupContext SpinnerGroup { get; set; } = new();

    [RecursiveMember]
    public partial FetchRegionGroupContext FetchGroup { get; set; } = new();

    [UICommand]
    public async Task ReloadMetricsAsync(CancellationToken cancellationToken)
    {
        FetchGroup.Begin();
        try
        {
            await Task.Delay(900, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            FetchGroup.Complete();
        }
    }
}
