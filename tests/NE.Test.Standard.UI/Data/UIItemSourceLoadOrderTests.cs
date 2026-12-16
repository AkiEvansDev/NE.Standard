using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Data;
using Xunit;

namespace NE.Test.Standard.UI.Data;

/// <summary>A source whose reads wait to be let through, one gate per read in the order they began.</summary>
internal sealed class GatedListItemSource(int count) : ListItemSource(count)
{
    private readonly TaskCompletionSource _firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _running;

    public TaskCompletionSource FirstRelease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task FirstEntered => _firstEntered.Task;

    public int MostRunningAtOnce { get; private set; }

    protected override async Task<UIItemWindow<SourceMessage>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var running = Interlocked.Increment(ref _running);

        MostRunningAtOnce = Math.Max(MostRunningAtOnce, running);

        if (_firstEntered.TrySetResult())
            await FirstRelease.Task.ConfigureAwait(false);

        try
        {
            return await base.GetWindowAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = Interlocked.Decrement(ref _running);
        }
    }
}

/// <summary>Two reads of one source — a scroll and a reload after a rule changed — take turns, so the second reads the first's window.</summary>
public sealed class UIItemSourceLoadOrderTests
{
    [Fact]
    public async Task ASecondReadWaitsForTheFirstToApply()
    {
        GatedListItemSource source = new(100);

        Task first = source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 10), TestContext.Current.CancellationToken);

        await source.FirstEntered.ConfigureAwait(true);

        Task second = source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m10"), 10, UIItemWindowMode.Extend), TestContext.Current.CancellationToken);

        Assert.False(second.IsCompleted);

        source.FirstRelease.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(1, source.MostRunningAtOnce);
        Assert.Equal(2, source.Requests);
        Assert.Equal(20, source.Items.Count);
        Assert.Equal("m1", source.Items[0].Id);
        Assert.Equal("m20", source.Items[^1].Id);
    }
}
