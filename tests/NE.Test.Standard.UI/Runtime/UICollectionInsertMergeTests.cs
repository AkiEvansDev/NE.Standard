using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A sent set's inserts on one list, an <c>Add</c> each, go as one insert (#180): the page applies it as it applied each, and reads a
/// reset with it as one refill. A later row's insert moves up only past updates inside the rows the run already inserted, and only
/// with its index running on; anything else ends the run where it stands.
/// </summary>
public sealed class UICollectionInsertMergeTests
{
    private static readonly UIComponentAddress Feed = new(new UIComponentId(10));
    private static readonly UIComponentAddress Status = new(new UIComponentId(30));

    [Fact]
    public void AClearAndAnAddPerItemGoAsTheResetAndOneInsert()
    {
        ServerChangeSet changes = Set(Reset(Feed), Insert(Feed, ("a", 0)), Insert(Feed, ("b", 1)), Insert(Feed, ("c", 2)), Value(Status));

        ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

        Assert.Equal(3, merged.Updates.Length);
        Assert.Equal(CollectionUpdateAction.Reset, Collection(merged, 0).Action);
        Assert.Equal(["a@0", "b@1", "c@2"], Items(Collection(merged, 1)));
        _ = Assert.IsType<ServerValueUIUpdate>(merged.Updates[2]);
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void ARowsInsertMovesUpPastTheListsOfTheRowsInsertedBeforeIt()
    {
        // A clear and an Add per row whose rows carry a menu: each row's menu is sent whole right after the row.
        ServerChangeSet changes = Set(
            Reset(Feed),
            Insert(Feed, ("r1", 0)),
            Reset(Menu("r1")),
            Insert(Menu("r1"), ("x", 0), ("y", 1)),
            Value(Status, "r1"),
            Insert(Feed, ("r2", 1)),
            Reset(Menu("r2")),
            Insert(Menu("r2"), ("z", 0)),
            Insert(Feed, ("r3", 2)),
            Reset(Menu("r3"))
        );

        ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

        Assert.Equal(8, merged.Updates.Length);
        Assert.Equal(CollectionUpdateAction.Reset, Collection(merged, 0).Action);
        Assert.Equal(Feed, Collection(merged, 1).Component);
        Assert.Equal(["r1@0", "r2@1", "r3@2"], Items(Collection(merged, 1)));
        Assert.Equal(["x@0", "y@1"], Items(Collection(merged, 3)));
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void AnAddPerItemIntoARowsMenuMergesInsideTheRow()
    {
        ServerChangeSet changes = Set(Insert(Menu("r1"), ("x", 3)), Value(Status, "r1", "x"), Insert(Menu("r1"), ("y", 4)), Insert(Menu("r1"), ("z", 5)));

        ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

        Assert.Equal(2, merged.Updates.Length);
        Assert.Equal(["x@3", "y@4", "z@5"], Items(Collection(merged, 0)));
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void InsertsWithNoIndexMergeInTheirOrder()
    {
        ServerChangeSet changes = Set(Insert(Feed, ("a", null)), Insert(Feed, ("b", null)));

        ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

        Assert.Equal(["a@", "b@"], Items(Collection(merged, 0)));
    }

    [Fact]
    public void AnIndexThatDoesNotRunOnEndsTheRun()
    {
        // Each at the top: merged, the page would read them in the wrong order.
        ServerChangeSet changes = Set(Reset(Feed), Insert(Feed, ("a", 0)), Insert(Feed, ("b", 0)));

        Assert.Same(changes, UICollectionInsertMerge.Merge(changes));
    }

    [Fact]
    public void AnUpdateOutsideTheRunsRowsEndsTheRun()
    {
        // The list's own count, a row not yet inserted, another list's change, the list itself removed from, a template's list sent once.
        ServerUIUpdate[] between =
        [
            Value(Status),
            Value(Status, "r9"),
            Insert(Menu("r9"), ("q", 0)),
            Remove(Feed, "r1"),
            Reset(new UIComponentAddress(new UIComponentId(12)))
        ];

        foreach (ServerUIUpdate update in between)
        {
            ServerChangeSet changes = Set(Insert(Feed, ("r1", 0)), update, Insert(Feed, ("r2", 1)));
            ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

            Assert.Equal(2, merged.Updates.OfType<ServerCollectionChangeUIUpdate>().Count(static change => change.Component == Feed && change.Action == CollectionUpdateAction.Insert));
        }
    }

    [Fact]
    public void AnInsertMergedIntoOneRunEndsAnotherItWouldCross()
    {
        // r2 moves up into the feed's run above the menu of r1; the menu's later insert must not then move above r2 into the menu's run.
        ServerChangeSet changes = Set(
            Insert(Feed, ("r1", 0)),
            Insert(Menu("r1"), ("x", 0)),
            Insert(Feed, ("r2", 1)),
            Insert(Menu("r1"), ("y", 1))
        );

        ServerChangeSet merged = UICollectionInsertMerge.Merge(changes);

        Assert.Equal(3, merged.Updates.Length);
        Assert.Equal(["r1@0", "r2@1"], Items(Collection(merged, 0)));
        Assert.Equal(["x@0"], Items(Collection(merged, 1)));
        Assert.Equal(["y@1"], Items(Collection(merged, 2)));
        AssertSameLists(changes, merged);
    }

    [Fact]
    public void ASetWithNothingToMergeIsTheSameInstanceAndKeepsItsNumbers()
    {
        ServerChangeSet changes = new() { Updates = [Reset(Feed), Insert(Feed, ("a", 0)), Value(Status)], Sequences = [1, 2, 3] };

        Assert.Same(changes, UICollectionInsertMerge.Merge(changes));
    }

    private static UIComponentAddress Menu(string row)
        => new(new UIComponentId(12), [row]);

    private static ServerChangeSet Set(params ServerUIUpdate[] updates)
        => new() { Updates = updates };

    private static ServerCollectionChangeUIUpdate Reset(UIComponentAddress host)
        => new() { Action = CollectionUpdateAction.Reset, Component = host };

    private static ServerCollectionChangeUIUpdate Insert(UIComponentAddress host, params (string Key, int? Index)[] items)
        => new() { Action = CollectionUpdateAction.Insert, Component = host, Items = [.. items.Select(static item => new ServerCollectionItemChange { Key = item.Key, Index = item.Index, Item = item.Key })] };

    private static ServerCollectionChangeUIUpdate Remove(UIComponentAddress host, string key)
        => new() { Action = CollectionUpdateAction.Remove, Component = host, Items = [new ServerCollectionItemChange { Key = key }] };

    private static ServerValueUIUpdate Value(UIComponentAddress component, params object[] rows)
        => new() { Address = new UIPropertyAddress(component.Id, "Text", rows), Value = "v" };

    private static ServerCollectionChangeUIUpdate Collection(ServerChangeSet changes, int index)
        => Assert.IsType<ServerCollectionChangeUIUpdate>(changes.Updates[index]);

    private static string[] Items(ServerCollectionChangeUIUpdate update)
        => [.. update.Items.Select(static item => $"{item.Key}@{item.Index}")];

    /// <summary>Every list as the page holds it once each set is applied an update at a time, a row at its index or last.</summary>
    private static void AssertSameLists(ServerChangeSet expected, ServerChangeSet actual)
    {
        Dictionary<UIComponentAddress, List<string>> want = Apply(expected);
        Dictionary<UIComponentAddress, List<string>> got = Apply(actual);

        Assert.Equal(want.Keys.OrderBy(static key => key.ToString()), got.Keys.OrderBy(static key => key.ToString()));

        foreach ((UIComponentAddress host, List<string> rows) in want)
            Assert.Equal(rows, got[host]);
    }

    private static Dictionary<UIComponentAddress, List<string>> Apply(ServerChangeSet changes)
    {
        Dictionary<UIComponentAddress, List<string>> lists = [];

        foreach (ServerCollectionChangeUIUpdate update in changes.Updates.OfType<ServerCollectionChangeUIUpdate>())
        {
            if (!lists.TryGetValue(update.Component, out List<string>? rows))
                lists[update.Component] = rows = [];

            switch (update.Action)
            {
                case CollectionUpdateAction.Reset:
                    rows.Clear();
                    break;
                case CollectionUpdateAction.Insert:
                    foreach (ServerCollectionItemChange item in update.Items)
                        rows.Insert(item.Index is int at && at <= rows.Count ? at : rows.Count, item.Key!);

                    break;
                case CollectionUpdateAction.Remove:
                    foreach (ServerCollectionItemChange item in update.Items)
                        _ = rows.Remove(item.Key!);

                    break;
                case CollectionUpdateAction.Move:
                case CollectionUpdateAction.Replace:
                default:
                    break;
            }
        }

        return lists;
    }
}
