using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Data;

internal sealed partial class SourceMessage(string id, string text) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Text { get; set; } = text;
}

/// <summary>A source over a fixed list, whose known offsets are enough to exercise every anchor.</summary>
internal class ListItemSource(int count) : UIItemSourceBase<SourceMessage>
{
    private readonly List<SourceMessage> _all = [.. Enumerable.Range(1, count).Select(static i => new SourceMessage($"m{i}", $"Message {i}"))];

    public int Requests { get; private set; }

    /// <summary>The group a window starting past the first item says stands just before it; none by default.</summary>
    public string? WindowGroupBefore { get; init; }

    public new void Append(SourceMessage item)
        => base.Append(item);

    public new void Prepend(SourceMessage item)
        => base.Prepend(item);

    public new bool Insert(SourceMessage item, int sourceIndex)
        => base.Insert(item, sourceIndex);

    public new bool Replace(SourceMessage item)
        => base.Replace(item);

    public new bool Move(SourceMessage item, int oldSourceIndex, int newSourceIndex)
        => base.Move(item, oldSourceIndex, newSourceIndex);

    public new bool Remove(string key)
        => base.Remove(key);

    public new bool Remove(string key, int sourceIndex)
        => base.Remove(key, sourceIndex);

    public new void Invalidate()
        => base.Invalidate();

    /// <summary>Opens the <c>protected internal</c> notifier to a test in another assembly.</summary>
    public void Observe(Action<RecursiveChange> notify)
        => SetNotifier(notify);

    protected override Task<UIItemWindow<SourceMessage>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        Requests++;

        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Start => 0,
            UIItemAnchorKind.End => Math.Max(0, _all.Count - request.Count),
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            UIItemAnchorKind.Before => Math.Max(0, IndexOf(request.Anchor.Key!) - request.Count),
            UIItemAnchorKind.After => IndexOf(request.Anchor.Key!) + 1,
            _ => throw new InvalidOperationException()
        };

        SourceMessage[] items = [.. _all.Skip(start).Take(request.Count)];

        return Task.FromResult(new UIItemWindow<SourceMessage>(items)
        {
            Offset = start,
            TotalCount = _all.Count,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + items.Length < _all.Count,
            GroupBefore = start > 0 ? WindowGroupBefore : null
        });
    }

    protected override Task<bool> TryWriteAsync(SourceMessage item, string itemProperty, object? value, CancellationToken cancellationToken)
    {
        if (!string.Equals(itemProperty, nameof(SourceMessage.Text), StringComparison.Ordinal))
            return Task.FromResult(false);

        item.Text = value as string ?? "";

        return Task.FromResult(true);
    }

    private int IndexOf(string key)
        => _all.FindIndex(message => string.Equals(message.Id, key, StringComparison.Ordinal));
}

public sealed class UIItemSourceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Task LoadAsync(ListItemSource source, UIItemAnchor anchor, int count)
        => source.LoadWindowAsync(new UIItemWindowRequest(anchor, count), Token);

    [Fact]
    public async Task LoadWindowFillsTheRealizedWindow()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.At(40), 10);

        Assert.Equal(10, source.Items.Count);
        Assert.Equal("m41", source.Items[0].Id);
        Assert.Equal(40, source.Offset);
        Assert.Equal(100, source.TotalCount);
        Assert.True(source.HasMoreBefore);
        Assert.True(source.HasMoreAfter);
    }

    [Fact]
    public async Task EndAnchorReadsTheTail()
    {
        ListItemSource source = new(30);

        await LoadAsync(source, UIItemAnchor.End, 5);

        Assert.Equal(["m26", "m27", "m28", "m29", "m30"], source.Items.Select(static item => item.Id));
        Assert.False(source.HasMoreAfter);
        Assert.True(source.HasMoreBefore);
    }

    [Fact]
    public async Task BeforeAnchorReadsWhatComesEarlier()
    {
        ListItemSource source = new(30);

        await LoadAsync(source, UIItemAnchor.Before("m10"), 3);

        Assert.Equal(["m7", "m8", "m9"], source.Items.Select(static item => item.Id));
    }

    [Fact]
    public async Task LoadingASecondWindowReplacesTheFirst()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.Start, 10);
        await LoadAsync(source, UIItemAnchor.At(50), 10);

        Assert.Equal(10, source.Items.Count);
        Assert.Equal("m51", source.Items[0].Id);
        Assert.Equal(2, source.Requests);
    }

    [Fact]
    public async Task RealizedItemsResolveByKeyPath()
    {
        ListItemSource source = new(20);

        await LoadAsync(source, UIItemAnchor.Start, 5);

        Assert.True(source.TryGetRecursiveValue(RecursivePath.Parse("Items[\"m3\"].Text"), out var value));
        Assert.Equal("Message 3", value);

        Assert.True(source.TryGetRecursiveValue(RecursivePath.Parse("TotalCount"), out var total));
        Assert.Equal(20, total);
    }

    [Fact]
    public async Task LoadingAWindowReportsItAsACollectionChange()
    {
        ListItemSource source = new(20);
        List<RecursiveChange> changes = [];

        source.Observe(changes.Add);

        await LoadAsync(source, UIItemAnchor.Start, 3);

        Assert.Contains(changes, static change => change.Kind == RecursiveChangeKind.Add && change.Path.ToString() == "Items");
        Assert.Contains(changes, static change => change.Path.ToString() == "TotalCount");
    }

    [Fact]
    public async Task AppendGrowsTheWindowAndTheTotal()
    {
        ListItemSource source = new(10);

        await LoadAsync(source, UIItemAnchor.End, 3);
        source.Append(new SourceMessage("m11", "Message 11"));

        Assert.Equal(4, source.Items.Count);
        Assert.Equal("m11", source.Items[^1].Id);
        Assert.Equal(11, source.TotalCount);
        Assert.False(source.HasMoreAfter);
    }

    /// <summary>A message a read brought first, appended as it arrives (#110): replaced where it stands, not added twice.</summary>
    [Fact]
    public async Task AppendOfAnItemTheWindowHoldsReplacesIt()
    {
        ListItemSource source = new(10);

        await LoadAsync(source, UIItemAnchor.End, 3);
        source.Append(new SourceMessage("m9", "Edited"));
        source.Prepend(new SourceMessage("m8", "Edited too"));

        Assert.Equal(["m8", "m9", "m10"], source.Items.Select(static item => item.Id));
        Assert.Equal("Edited", source.Items[1].Text);
        Assert.Equal("Edited too", source.Items[0].Text);
        Assert.Equal(10, source.TotalCount);
        Assert.Equal(7, source.Offset);
    }

    [Fact]
    public async Task PrependJoinsTheWindowAtStartAndOnlyAdvancesOffsetWhenScrolledDown()
    {
        ListItemSource atStart = new(50);

        await LoadAsync(atStart, UIItemAnchor.Start, 5);
        atStart.Prepend(new SourceMessage("m0", "Message 0"));

        Assert.Equal("m0", atStart.Items[0].Id);
        Assert.Equal(0, atStart.Offset);
        Assert.Equal(51, atStart.TotalCount);
        Assert.False(atStart.HasMoreBefore);

        ListItemSource scrolled = new(50);

        await LoadAsync(scrolled, UIItemAnchor.At(10), 5);
        scrolled.Prepend(new SourceMessage("m0", "Message 0"));

        Assert.Equal("m11", scrolled.Items[0].Id);
        Assert.Equal(11, scrolled.Offset);
        Assert.Equal(51, scrolled.TotalCount);
        Assert.True(scrolled.HasMoreBefore);
    }

    [Fact]
    public async Task AppendCountsWithoutJoiningWhenWindowIsScrolledUp()
    {
        ListItemSource scrolled = new(50);

        await LoadAsync(scrolled, UIItemAnchor.Start, 5);
        scrolled.Append(new SourceMessage("m51", "Message 51"));

        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], scrolled.Items.Select(static item => item.Id));
        Assert.Equal(51, scrolled.TotalCount);
        Assert.True(scrolled.HasMoreAfter);
    }

    /// <summary>An item gone from before the window moves its start back by one; one after it or in it leaves the start where it is.</summary>
    [Fact]
    public async Task RemoveByPlaceMovesTheWindowStartOnlyForAnItemBeforeIt()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.At(10), 5);

        Assert.False(source.Remove("m3", 2));
        Assert.Equal(9, source.Offset);
        Assert.Equal(49, source.TotalCount);

        Assert.False(source.Remove("m40", 38));
        Assert.Equal(9, source.Offset);
        Assert.Equal(48, source.TotalCount);

        Assert.True(source.Remove("m11", 9));
        Assert.Equal(9, source.Offset);
        Assert.Equal(47, source.TotalCount);
        Assert.Equal("m12", source.Items[0].Id);
    }

    /// <summary>The last item before the window gone, nothing stands before it any more, and no group either.</summary>
    [Fact]
    public async Task RemoveByPlaceOfTheLastItemBeforeTheWindowLeavesNothingBefore()
    {
        ListItemSource source = new(50) { WindowGroupBefore = "day-1" };

        await LoadAsync(source, UIItemAnchor.At(1), 5);

        Assert.True(source.HasMoreBefore);
        Assert.Equal("day-1", source.GroupBefore);
        Assert.False(source.Remove("m1", 0));
        Assert.Equal(0, source.Offset);
        Assert.False(source.HasMoreBefore);
        Assert.Null(source.GroupBefore);
    }

    /// <summary>The item just before the window gone, its group no longer heads the window; one further back leaves it standing.</summary>
    [Fact]
    public async Task RemoveByPlaceOfTheItemJustBeforeTheWindowForgetsTheGroupBeforeIt()
    {
        ListItemSource source = new(50) { WindowGroupBefore = "day-1" };

        await LoadAsync(source, UIItemAnchor.At(10), 5);

        Assert.False(source.Remove("m3", 2));
        Assert.Equal("day-1", source.GroupBefore);

        Assert.False(source.Remove("m10", 8));
        Assert.Equal(8, source.Offset);
        Assert.True(source.HasMoreBefore);
        Assert.Null(source.GroupBefore);
    }

    /// <summary>The last item after the window gone, nothing stands after it; one with more behind it leaves the window short of the end.</summary>
    [Fact]
    public async Task RemoveByPlaceOfTheLastItemAfterTheWindowLeavesNothingAfter()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.At(40), 5);

        Assert.False(source.Remove("m50", 49));
        Assert.True(source.HasMoreAfter);

        await LoadAsync(source, UIItemAnchor.At(40), 9);

        Assert.True(source.HasMoreAfter);
        Assert.False(source.Remove("m50", 49));
        Assert.Equal(49, source.TotalCount);
        Assert.False(source.HasMoreAfter);
    }

    [Fact]
    public async Task RemoveDropsTheItemAndCountsDownEvenOutsideTheWindow()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.Start, 5);

        Assert.True(source.Remove("m2"));
        Assert.Equal(4, source.Items.Count);
        Assert.Equal(49, source.TotalCount);

        Assert.False(source.Remove("m40"));
        Assert.Equal(4, source.Items.Count);
        Assert.Equal(48, source.TotalCount);
    }

    /// <summary>A held item's new shape takes its place as one replace of that row (#236): not moved to the end, nothing counted.</summary>
    [Fact]
    public async Task ReplacePutsAHeldItemsNewShapeWhereItStands()
    {
        ListItemSource source = new(10);
        List<RecursiveChange> changes = [];

        await LoadAsync(source, UIItemAnchor.End, 3);
        source.Observe(changes.Add);

        Assert.True(source.Replace(new SourceMessage("m9", "Edited")));

        Assert.Equal(["m8", "m9", "m10"], source.Items.Select(static item => item.Id));
        Assert.Equal("Edited", source.Items[1].Text);
        Assert.Equal(10, source.TotalCount);

        RecursiveChange replace = Assert.Single(changes);

        Assert.Equal(RecursiveChangeKind.Replace, replace.Kind);
        Assert.Equal(["m9"], replace.ItemIds);
    }

    /// <summary>An item outside the window has no row to change: nothing is added, counted or sent.</summary>
    [Fact]
    public async Task ReplaceOfAKeyTheWindowDoesNotHoldChangesNothing()
    {
        ListItemSource source = new(10);
        List<RecursiveChange> changes = [];

        await LoadAsync(source, UIItemAnchor.End, 3);
        source.Observe(changes.Add);

        Assert.False(source.Replace(new SourceMessage("m2", "Edited")));

        Assert.Equal(["m8", "m9", "m10"], source.Items.Select(static item => item.Id));
        Assert.Equal(10, source.TotalCount);
        Assert.False(source.HasMoreAfter);
        Assert.Empty(changes);
    }

    /// <summary>An item taken in before the window moves its start on; one inside it or at its start joins it; one after it is only counted.</summary>
    [Fact]
    public async Task InsertByPlacePlacesTheItemAgainstTheWindow()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.At(10), 5);

        Assert.False(source.Insert(new SourceMessage("a", "A"), 3));
        Assert.Equal(11, source.Offset);
        Assert.Equal(51, source.TotalCount);

        Assert.True(source.Insert(new SourceMessage("b", "B"), 13));
        Assert.Equal(["m11", "m12", "b", "m13", "m14", "m15"], source.Items.Select(static item => item.Id));
        Assert.Equal(52, source.TotalCount);

        Assert.True(source.Insert(new SourceMessage("c", "C"), 11));
        Assert.Equal("c", source.Items[0].Id);
        Assert.Equal(11, source.Offset);

        Assert.False(source.Insert(new SourceMessage("d", "D"), 18));
        Assert.Equal(7, source.Items.Count);
        Assert.Equal(54, source.TotalCount);
        Assert.True(source.HasMoreAfter);
    }

    /// <summary>Where the window ends the source, an item taken in at the end joins it; one the window holds is replaced, not counted.</summary>
    [Fact]
    public async Task InsertAtTheEndOfAWindowThatEndsTheSourceJoinsIt()
    {
        ListItemSource source = new(10);

        await LoadAsync(source, UIItemAnchor.End, 3);

        Assert.True(source.Insert(new SourceMessage("m11", "Message 11"), 10));
        Assert.Equal(["m8", "m9", "m10", "m11"], source.Items.Select(static item => item.Id));
        Assert.Equal(11, source.TotalCount);

        Assert.True(source.Insert(new SourceMessage("m9", "Edited"), 0));
        Assert.Equal("Edited", source.Items[1].Text);
        Assert.Equal(11, source.TotalCount);
        Assert.Equal(7, source.Offset);
    }

    /// <summary>A full window taking an item in its middle gives way at its far end, so it never holds more than its limit.</summary>
    [Fact]
    public async Task InsertIntoAFullWindowTrimsItsFarEnd()
    {
        CappedItemSource source = new();

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 8), Token);

        Assert.True(source.Insert(new SourceMessage("x", "X"), 3));

        Assert.Equal(["m1", "m2", "m3", "x", "m4", "m5", "m6", "m7"], source.Items.Select(static item => item.Id));
        Assert.True(source.HasMoreAfter);
        Assert.Equal(41, source.TotalCount);
    }

    /// <summary>A row moved inside the window moves there as one change, so the page keeps the row rather than drawing it anew.</summary>
    [Fact]
    public async Task MoveInsideTheWindowIsOneMove()
    {
        ListItemSource source = new(50);
        List<RecursiveChange> changes = [];

        await LoadAsync(source, UIItemAnchor.At(10), 5);
        source.Observe(changes.Add);

        Assert.True(source.Move(source.Items[0], 10, 13));

        Assert.Equal(["m12", "m13", "m14", "m11", "m15"], source.Items.Select(static item => item.Id));
        Assert.Equal(RecursiveChangeKind.Move, Assert.Single(changes).Kind);
        Assert.Equal(10, source.Offset);
        Assert.Equal(50, source.TotalCount);
    }

    /// <summary>A row moved out of the window goes, one moved in from outside arrives, and the window's start follows what passes it.</summary>
    [Fact]
    public async Task MoveAcrossTheWindowKeepsItsStartAndCountTrue()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.At(10), 5);

        Assert.False(source.Move(source.Items[0], 10, 2));
        Assert.Equal(["m12", "m13", "m14", "m15"], source.Items.Select(static item => item.Id));
        Assert.Equal(11, source.Offset);

        Assert.True(source.Move(new SourceMessage("m1", "Message 1"), 0, 12));
        Assert.Equal(["m12", "m13", "m1", "m14", "m15"], source.Items.Select(static item => item.Id));
        Assert.Equal(10, source.Offset);

        Assert.False(source.Move(new SourceMessage("m40", "Message 40"), 39, 45));
        Assert.Equal(5, source.Items.Count);
        Assert.Equal(10, source.Offset);
        Assert.Equal(50, source.TotalCount);
    }

    [Fact]
    public async Task InvalidateEmptiesTheWindow()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.Start, 5);
        source.Invalidate();

        Assert.Empty(source.Items);
        Assert.Null(source.Offset);
        Assert.Null(source.TotalCount);
    }

    [Fact]
    public async Task WriteReachesARealizedItemAndIsRefusedOutsideTheWindow()
    {
        ListItemSource source = new(50);

        await LoadAsync(source, UIItemAnchor.Start, 5);

        Assert.True(await source.TryWriteAsync("m2", nameof(SourceMessage.Text), "edited", Token));
        Assert.Equal("edited", source.Items[1].Text);

        Assert.False(await source.TryWriteAsync("m40", nameof(SourceMessage.Text), "edited", Token));
        Assert.False(await source.TryWriteAsync("m2", "Nothing", "edited", Token));
    }

    [Fact]
    public async Task ExtendingBackwardsPrependsAndMovesTheOffset()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.At(50), 10);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Before("m51"), 5, UIItemWindowMode.Extend), Token);

        Assert.Equal(15, source.Items.Count);
        Assert.Equal("m46", source.Items[0].Id);
        Assert.Equal("m60", source.Items[^1].Id);
        Assert.Equal(45, source.Offset);
    }

    [Fact]
    public async Task ExtendingForwardsAppends()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.At(10), 5);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m15"), 5, UIItemWindowMode.Extend), Token);

        Assert.Equal(["m11", "m12", "m13", "m14", "m15", "m16", "m17", "m18", "m19", "m20"], source.Items.Select(static item => item.Id));
        Assert.Equal(10, source.Offset);
    }

    [Fact]
    public async Task ExtendingIgnoresItemsTheWindowAlreadyHolds()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.At(10), 5);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At(12), 5, UIItemWindowMode.Extend), Token);

        Assert.Equal(["m11", "m12", "m13", "m14", "m15", "m16", "m17"], source.Items.Select(static item => item.Id));
    }

    /// <summary>
    /// An extend anchored on a row that is no longer the edge it extends — the window was read anew from the start meanwhile — reads
    /// nothing, rather than joining the rows after that row to a window that does not end there.
    /// </summary>
    [Fact]
    public async Task AnExtendFromAnEdgeTheWindowNoLongerHasReadsNothing()
    {
        ListItemSource source = new(100);

        await LoadAsync(source, UIItemAnchor.At(50), 10);
        await LoadAsync(source, UIItemAnchor.Start, 5);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m60"), 5, UIItemWindowMode.Extend), Token);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Before("m51"), 5, UIItemWindowMode.Extend), Token);

        Assert.Equal(2, source.Requests);
        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], source.Items.Select(static item => item.Id));
        Assert.Equal(0, source.Offset);
    }

    /// <summary>An extend trims the side the viewer is moving away from, and reports that it has more again.</summary>
    [Fact]
    public async Task ExtendingTrimsTheFarSideAtTheLimit()
    {
        CappedItemSource source = new();

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 6), Token);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m6"), 4, UIItemWindowMode.Extend), Token);

        Assert.Equal(8, source.Items.Count);
        Assert.Equal("m3", source.Items[0].Id);
        Assert.Equal("m10", source.Items[^1].Id);
        Assert.Equal(2, source.Offset);
        Assert.True(source.HasMoreBefore);
    }

    /// <summary>What a trim takes off the window is reported as a trim: the rows leave the page, not the source.</summary>
    [Fact]
    public async Task ATrimIsReportedAsATrimAndARemovalIsNot()
    {
        CappedItemSource source = new();
        List<RecursiveChange> changes = [];

        source.Observe(changes.Add);

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 6), Token);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m6"), 4, UIItemWindowMode.Extend), Token);
        _ = source.Remove("m5");

        RecursiveChange[] removes = [.. changes.Where(static change => change.Kind == RecursiveChangeKind.Remove)];

        Assert.Equal(2, removes.Length);
        Assert.True(removes[0].Trimmed);
        Assert.Equal(["m1", "m2"], removes[0].OldItemIds);
        Assert.False(removes[1].Trimmed);
    }

    /// <summary>The count comes from the client; a source is never asked for more than its window may hold.</summary>
    [Fact]
    public async Task AReadAsksForNoMoreThanTheWindowMayHold()
    {
        CappedItemSource source = new();

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 500), Token);

        Assert.Equal(8, source.Items.Count);
        Assert.True(source.HasMoreAfter);
    }

    [Fact]
    public async Task ExtendingBackwardsTrimsTheEnd()
    {
        CappedItemSource source = new();

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At(20), 6), Token);
        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Before("m21"), 4, UIItemWindowMode.Extend), Token);

        Assert.Equal(["m17", "m18", "m19", "m20", "m21", "m22", "m23", "m24"], source.Items.Select(static item => item.Id));
        Assert.Equal(16, source.Offset);
        Assert.True(source.HasMoreAfter);
    }

    [Fact]
    public async Task HostMaxWindowSizeCapsReadsAndTrimsAnAlreadyRealizedWindow()
    {
        ListItemSource source = new(40);

        await LoadAsync(source, UIItemAnchor.Start, 10);
        Assert.Equal(10, source.Items.Count);

        source.ApplyHostMaxWindowSize(6);
        Assert.Equal(["m1", "m2", "m3", "m4", "m5", "m6"], source.Items.Select(static item => item.Id));
        Assert.True(source.HasMoreAfter);

        await source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.After("m6"), 4, UIItemWindowMode.Extend), Token);
        Assert.Equal(["m5", "m6", "m7", "m8", "m9", "m10"], source.Items.Select(static item => item.Id));
        Assert.Equal(4, source.Offset);

        source.ApplyHostMaxWindowSize(null);
        await LoadAsync(source, UIItemAnchor.Start, 12);
        Assert.Equal(12, source.Items.Count);
    }

    [Fact]
    public async Task AWindowLargerThanTheRequestIsRefused()
    {
        OverlongSource source = new();

        _ = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 1), Token)
        );
    }

    [Fact]
    public async Task AWindowWithARepeatedItemIdIsRefused()
    {
        DuplicateKeySource source = new();

        _ = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 4), Token)
        );
    }

    private static readonly object[] MixedNumericFilterArray = [1, 0.5m];
    private static readonly double[] DoubleFilterArray = [1.0, 0.5];

    [Fact]
    public void FilterTermMaintainsEqualsAndGetHashCodeAcrossFractionalNumbersJsonArraysAndObjects()
    {
        using JsonDocument fractionDoc = JsonDocument.Parse("0.5");
        using JsonDocument arrayDoc = JsonDocument.Parse("[1, 0.5]");
        using JsonDocument objectDocA = JsonDocument.Parse("{\"a\":1,\"b\":0.5}");
        using JsonDocument objectDocB = JsonDocument.Parse("{\"b\":0.5,\"a\":1}");
        using JsonDocument emptyObjectDoc = JsonDocument.Parse("{}");

        UIItemFilterTerm fromDecimal = new("Ratio", UIComparisonOperator.Equal, 0.5m);
        UIItemFilterTerm fromDouble = new("Ratio", UIComparisonOperator.Equal, 0.5d);
        UIItemFilterTerm fromJsonNumber = new("Ratio", UIComparisonOperator.Equal, fractionDoc.RootElement);

        Assert.Equal(fromDecimal, fromDouble);
        Assert.Equal(fromDecimal, fromJsonNumber);
        Assert.Equal(fromDecimal.GetHashCode(), fromDouble.GetHashCode());
        Assert.Equal(fromDecimal.GetHashCode(), fromJsonNumber.GetHashCode());

        UIItemFilterTerm fromNegativeZero = new("Ratio", UIComparisonOperator.Equal, -0.0d);
        UIItemFilterTerm fromZeroDecimal = new("Ratio", UIComparisonOperator.Equal, 0m);
        Assert.Equal(fromNegativeZero, fromZeroDecimal);
        Assert.Equal(fromNegativeZero.GetHashCode(), fromZeroDecimal.GetHashCode());

        UIItemFilterTerm fromJsonArray = new("List", UIComparisonOperator.In, arrayDoc.RootElement);
        UIItemFilterTerm fromClrMixed = new("List", UIComparisonOperator.In, MixedNumericFilterArray);
        UIItemFilterTerm fromClrDoubles = new("List", UIComparisonOperator.In, DoubleFilterArray);
        Assert.Equal(fromJsonArray, fromClrMixed);
        Assert.Equal(fromJsonArray, fromClrDoubles);
        Assert.Equal(fromJsonArray.GetHashCode(), fromClrMixed.GetHashCode());
        Assert.Equal(fromJsonArray.GetHashCode(), fromClrDoubles.GetHashCode());

        UIItemFilterTerm jsonObjFirst = new("Meta", UIComparisonOperator.Equal, objectDocA.RootElement);
        UIItemFilterTerm jsonObjSecond = new("Meta", UIComparisonOperator.Equal, objectDocB.RootElement);
        Assert.Equal(jsonObjFirst, jsonObjSecond);
        Assert.Equal(jsonObjFirst.GetHashCode(), jsonObjSecond.GetHashCode());

        UIItemFilterTerm emptyJsonObject = new("Meta", UIComparisonOperator.Equal, emptyObjectDoc.RootElement);
        UIItemFilterTerm bracesText = new("Meta", UIComparisonOperator.Equal, "{}");
        Assert.NotEqual(emptyJsonObject, bracesText);
    }

    [Fact]
    public void ItemContextReadsTypedFrozenAndConcurrentDictionariesByKey()
    {
        TypedDictionaryCarrier carrier = new()
        {
            FrozenScores = new Dictionary<string, int> { ["alpha"] = 42 }.ToFrozenDictionary(),
            LiveNames = new ConcurrentDictionary<string, string> { ["beta"] = "ok" }
        };

        ItemContext context = new(carrier);
        Assert.True(context.TryResolveBindingTemplate("FrozenScores[]", [CompiledUIBindingParameter.Fixed("alpha")], [], out var score));
        Assert.Equal(42, score);
        Assert.False(context.TryResolveBindingTemplate("FrozenScores[]", [CompiledUIBindingParameter.Fixed("missing")], [], out _));

        Assert.True(context.TryResolveBindingTemplate("LiveNames[]", [CompiledUIBindingParameter.Fixed("beta")], [], out var liveName));
        Assert.Equal("ok", liveName);
    }

    private sealed class TypedDictionaryCarrier
    {
        public required FrozenDictionary<string, int> FrozenScores { get; init; }

        public required ConcurrentDictionary<string, string> LiveNames { get; init; }
    }

    /// <summary>A source whose window is capped low enough to see a trim in a test.</summary>
    private sealed class CappedItemSource : ListItemSource
    {
        public CappedItemSource() : base(40) { }

        protected override int MaxWindowSize => 8;
    }

    private sealed class OverlongSource : UIItemSourceBase<SourceMessage>
    {
        protected override Task<UIItemWindow<SourceMessage>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new UIItemWindow<SourceMessage>([new SourceMessage("a", "a"), new SourceMessage("b", "b")]));
    }

    private sealed class DuplicateKeySource : UIItemSourceBase<SourceMessage>
    {
        protected override Task<UIItemWindow<SourceMessage>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new UIItemWindow<SourceMessage>([new SourceMessage("a", "a"), new SourceMessage("a", "b")]));
    }
}
