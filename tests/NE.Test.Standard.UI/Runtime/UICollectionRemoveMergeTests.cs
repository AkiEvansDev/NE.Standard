using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A sent set's removes on one list back to back, a <c>Remove</c> each, go as one remove: each row named by its key, at its place in
/// the list as it stood before the first. Only rows standing next to the ones the run took join it, on the same host, trimmed alike;
/// anything between ends the run where it stands.
/// </summary>
public sealed class UICollectionRemoveMergeTests
{
    private static readonly UIComponentAddress Feed = new(new UIComponentId(10));
    private static readonly UIComponentAddress Status = new(new UIComponentId(30));

    [Fact]
    public void ARemovePerRowGoingForwardGoesAsOneRemoveOfTheRange()
    {
        // Each row taken where the one before it stood: the rows that stood at 5, 6 and 7.
        ServerChangeSet changes = Set(Remove(Feed, ("f", 5)), Remove(Feed, ("g", 5)), Remove(Feed, ("h", 5)), Value(Status));

        ServerChangeSet merged = UICollectionRemoveMerge.Merge(changes);

        Assert.Equal(2, merged.Updates.Length);
        Assert.Equal(["f@5", "g@6", "h@7"], Items(Collection(merged, 0)));
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void ARemovePerRowGoingBackwardGoesAsOneRemoveOfTheRange()
    {
        ServerChangeSet changes = Set(Remove(Feed, ("h", 7)), Remove(Feed, ("g", 6)), Remove(Feed, ("f", 5)));

        ServerChangeSet merged = UICollectionRemoveMerge.Merge(changes);

        Assert.Equal(["f@5", "g@6", "h@7"], Items(Collection(merged, 0)));
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void ATrimAndARemoveAreNeverJoined()
    {
        ServerChangeSet changes = Set(Remove(Feed, ("a", 0)), Remove(Feed, trimmed: true, ("b", 0)), Remove(Feed, trimmed: true, ("c", 0)));

        ServerChangeSet merged = UICollectionRemoveMerge.Merge(changes);

        Assert.Equal(2, merged.Updates.Length);
        Assert.False(Collection(merged, 0).Trimmed);
        Assert.Equal(["a@0"], Items(Collection(merged, 0)));
        Assert.True(Collection(merged, 1).Trimmed);
        Assert.Equal(["b@0", "c@1"], Items(Collection(merged, 1)));
    }

    [Fact]
    public void RowsNotStandingNextToTheRunEndIt()
    {
        // The second removal stands two rows past where the run took its row; the third is another list's.
        ServerChangeSet changes = Set(Remove(Feed, ("a", 3)), Remove(Feed, ("c", 5)), Remove(Menu("r1"), ("x", 3)));

        Assert.Same(changes, UICollectionRemoveMerge.Merge(changes));
    }

    [Fact]
    public void AnUpdateBetweenEndsTheRun()
    {
        ServerChangeSet changes = Set(Remove(Feed, ("a", 3)), Value(Status), Remove(Feed, ("b", 3)));

        Assert.Same(changes, UICollectionRemoveMerge.Merge(changes));
    }

    [Fact]
    public void ASetWithNothingToMergeIsTheSameInstanceAndKeepsItsNumbers()
    {
        ServerChangeSet changes = new() { Updates = [Remove(Feed, ("a", 0)), Value(Status)], Sequences = [1, 2] };

        Assert.Same(changes, UICollectionRemoveMerge.Merge(changes));
    }

    /// <summary>A trim says so on the wire as <c>"trimmed": true</c>, which the page reads; a remove says nothing.</summary>
    [Fact]
    public void ATrimIsWrittenAsTrimmedAndARemoveIsNot()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);

        using JsonDocument trim = JsonDocument.Parse(JsonSerializer.Serialize<ServerUIUpdate>(Remove(Feed, trimmed: true, ("a", 0)), options));
        using JsonDocument remove = JsonDocument.Parse(JsonSerializer.Serialize<ServerUIUpdate>(Remove(Feed, ("a", 0)), options));

        Assert.True(trim.RootElement.GetProperty("trimmed").GetBoolean());
        Assert.False(remove.RootElement.TryGetProperty("trimmed", out _));
    }

    private static UIComponentAddress Menu(string row)
        => new(new UIComponentId(12), [row]);

    private static ServerChangeSet Set(params ServerUIUpdate[] updates)
        => new() { Updates = updates };

    private static ServerCollectionChangeUIUpdate Remove(UIComponentAddress host, params (string Key, int Index)[] items)
        => Remove(host, trimmed: false, items);

    private static ServerCollectionChangeUIUpdate Remove(UIComponentAddress host, bool trimmed, params (string Key, int Index)[] items)
        => new() { Action = CollectionUpdateAction.Remove, Component = host, Items = [.. items.Select(static item => new ServerCollectionItemChange { Key = item.Key, Index = item.Index })], Trimmed = trimmed };

    private static ServerValueUIUpdate Value(UIComponentAddress component)
        => new() { Address = new UIPropertyAddress(component.Id, "Text"), Value = "v" };

    private static ServerCollectionChangeUIUpdate Collection(ServerChangeSet changes, int index)
        => Assert.IsType<ServerCollectionChangeUIUpdate>(changes.Updates[index]);

    private static string[] Items(ServerCollectionChangeUIUpdate update)
        => [.. update.Items.Select(static item => $"{item.Key}@{item.Index}")];

    /// <summary>
    /// The feed as the page holds it once each set is applied an update at a time, by index — the stricter reading: a page removing by
    /// key holds the same.
    /// </summary>
    private static void AssertSameLists(ServerChangeSet expected, ServerChangeSet actual)
        => Assert.Equal(Apply(expected), Apply(actual));

    private static List<string> Apply(ServerChangeSet changes)
    {
        List<string> rows = [.. Enumerable.Range(0, 10).Select(static i => ((char)('a' + i)).ToString())];

        foreach (ServerCollectionChangeUIUpdate update in changes.Updates.OfType<ServerCollectionChangeUIUpdate>())
        {
            // A remove's places are the list's before it, so the rows go from the last place up.
            foreach (ServerCollectionItemChange item in update.Items.OrderByDescending(static item => item.Index))
            {
                Assert.Equal(item.Key, rows[item.Index!.Value]);
                rows.RemoveAt(item.Index.Value);
            }
        }

        return rows;
    }
}
