using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class RecursiveCollectionTests
{
    [Fact]
    public void AddShouldNotifyAddWithItemIdsAndCountChange()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("a", "A"));

        Assert.Equal(2, root.Notifications.Count);

        RecursiveChange add = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Add, add.Kind);
        Assert.Equal("KeyedItems", add.Path.ToString());
        Assert.Equal(0, add.Index);
        Assert.Equal(1, add.Count);
        Assert.Equal(["a"], add.ItemIds);
        Assert.Empty(add.OldItemIds);

        RecursiveChange count = root.Notifications[1];

        Assert.Equal(RecursiveChangeKind.Set, count.Kind);
        Assert.Equal("KeyedItems.Count", count.Path.ToString());
    }

    [Fact]
    public void RemoveShouldNotifyRemoveWithOldItemIdsAndCountChange()
    {
        RootModel root = new();
        KeyedNodeItem item = new("a", "A");

        root.KeyedItems.Add(item);
        root.ClearNotifications();

        Assert.True(root.KeyedItems.Remove(item));

        Assert.Equal(2, root.Notifications.Count);

        RecursiveChange remove = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Remove, remove.Kind);
        Assert.Equal("KeyedItems", remove.Path.ToString());
        Assert.Equal(0, remove.Index);
        Assert.Equal(1, remove.Count);
        Assert.Empty(remove.ItemIds);
        Assert.Equal(["a"], remove.OldItemIds);

        RecursiveChange count = root.Notifications[1];

        Assert.Equal("KeyedItems.Count", count.Path.ToString());
    }

    [Fact]
    public void ReplaceShouldNotifyReplaceWithOldAndNewItemIds()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("old", "Old"));
        root.ClearNotifications();

        root.KeyedItems[0] = new KeyedNodeItem("new", "New");

        RecursiveChange replace = Assert.Single(root.Notifications);

        Assert.Equal(RecursiveChangeKind.Replace, replace.Kind);
        Assert.Equal("KeyedItems", replace.Path.ToString());
        Assert.Equal(0, replace.Index);
        Assert.Equal(0, replace.OldIndex);
        Assert.Equal(1, replace.Count);
        Assert.Equal(["new"], replace.ItemIds);
        Assert.Equal(["old"], replace.OldItemIds);
    }

    [Fact]
    public void MoveShouldNotifyMoveWithItemIds()
    {
        RootModel root = new();

        root.KeyedItems.AddRange(
        [
            new KeyedNodeItem("a", "A"),
            new KeyedNodeItem("b", "B"),
            new KeyedNodeItem("c", "C")
        ]);

        root.ClearNotifications();

        root.KeyedItems.Move(0, 2);

        RecursiveChange move = Assert.Single(root.Notifications);

        Assert.Equal(RecursiveChangeKind.Move, move.Kind);
        Assert.Equal("KeyedItems", move.Path.ToString());
        Assert.Equal(2, move.Index);
        Assert.Equal(0, move.OldIndex);
        Assert.Equal(1, move.Count);
        Assert.Equal(["a"], move.ItemIds);
        Assert.Empty(move.OldItemIds);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    [InlineData(3, 3)]
    public void MoveShouldRejectInvalidIndexes(int oldIndex, int newIndex)
    {
        RootModel root = new();

        root.KeyedItems.AddRange(
        [
            new KeyedNodeItem("a", "A"),
            new KeyedNodeItem("b", "B"),
            new KeyedNodeItem("c", "C")
        ]);

        root.ClearNotifications();

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => root.KeyedItems.Move(oldIndex, newIndex));
        Assert.Empty(root.Notifications);
    }

    [Fact]
    public void PlainCollectionShouldNotifyWithoutItemIds()
    {
        RootModel root = new();

        root.PlainItems.Add(new PlainLeafItem("A"));

        RecursiveChange add = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Add, add.Kind);
        Assert.Equal("PlainItems", add.Path.ToString());
        Assert.Empty(add.ItemIds);
        Assert.Empty(add.OldItemIds);
    }

    [Fact]
    public void KeyLookupShouldRemainValidAfterInsertRemoveAndMove()
    {
        RootModel root = new();

        KeyedNodeItem first = new("first", "A");
        KeyedNodeItem second = new("second", "B");
        KeyedNodeItem third = new("third", "C");

        root.KeyedItems.AddRange([first, second, third]);

        root.KeyedItems.Move(0, 2);
        _ = root.KeyedItems.Remove(second);
        root.KeyedItems.Insert(0, new KeyedNodeItem("inserted", "I"));

        Assert.Equal("A", root.GetRecursiveValue("KeyedItems[first].Title"));
        Assert.Equal("C", root.GetRecursiveValue("KeyedItems[third].Title"));
        Assert.Equal("I", root.GetRecursiveValue("KeyedItems[inserted].Title"));
        Assert.False(root.TryGetRecursiveValue("KeyedItems[second].Title", out _));
    }

    /// <summary>Read without its item type, a collection answers an item's place from its own index, and -1 for anything it does not hold.</summary>
    [Fact]
    public void AnUntypedIndexOfAnswersFromTheCollectionsIndex()
    {
        RootModel root = new();
        KeyedNodeItem first = new("first", "A");
        KeyedNodeItem second = new("second", "B");

        root.KeyedItems.AddRange([first, second]);
        root.KeyedItems.Insert(0, new KeyedNodeItem("inserted", "I"));
        root.KeyedItems.Move(2, 0);

        IRecursiveCollection untyped = root.KeyedItems;

        Assert.Equal(0, untyped.IndexOf(second));
        Assert.Equal(2, untyped.IndexOf(first));
        Assert.Equal(-1, untyped.IndexOf(new KeyedNodeItem("first", "A")));
        Assert.Equal(-1, untyped.IndexOf("first"));
    }

    /// <summary>A move forwards and one backwards leave every item's index where the list holds it, before, between and past the two places.</summary>
    [Fact]
    public void IndexOfStaysTrueAfterAMoveEitherWay()
    {
        RootModel root = new();
        KeyedNodeItem[] items = [.. Enumerable.Range(0, 6).Select(static i => new KeyedNodeItem($"k{i}", $"K{i}"))];

        root.KeyedItems.AddRange(items);

        root.KeyedItems.Move(1, 4);
        AssertIndicesMatchTheList(root.KeyedItems);

        root.KeyedItems.Move(4, 0);
        AssertIndicesMatchTheList(root.KeyedItems);

        Assert.Equal(["k1", "k0", "k2", "k3", "k4", "k5"], root.KeyedItems.Select(static item => item.Id));
    }

    /// <summary>A key reaches its item, typed, through the collection's own index (#237); a key it does not hold finds nothing.</summary>
    [Fact]
    public void TryGetFindsAnItemByItsKey()
    {
        RootModel root = new();
        KeyedNodeItem second = new("second", "B");

        root.KeyedItems.AddRange([new KeyedNodeItem("first", "A"), second]);
        root.KeyedItems.Move(1, 0);

        Assert.True(root.KeyedItems.TryGet("second", out KeyedNodeItem? found));
        Assert.Same(second, found);
        Assert.False(root.KeyedItems.TryGet("third", out KeyedNodeItem? missing));
        Assert.Null(missing);
    }

    /// <summary>A removal by key takes the item out as a removal by item does; a key the collection does not hold changes nothing.</summary>
    [Fact]
    public void RemoveByKeyNotifiesTheRemovalAndRefusesAKeyNotHeld()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("b", "B"), new KeyedNodeItem("c", "C")]);
        root.ClearNotifications();

        Assert.True(root.KeyedItems.Remove("b"));

        RecursiveChange remove = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Remove, remove.Kind);
        Assert.Equal(1, remove.Index);
        Assert.Equal(["b"], remove.OldItemIds);
        Assert.Equal(["a", "c"], root.KeyedItems.Select(static item => item.Id));
        AssertIndicesMatchTheList(root.KeyedItems);

        root.ClearNotifications();

        Assert.False(root.KeyedItems.Remove("b"));
        Assert.Empty(root.Notifications);
    }

    /// <summary>A move by key lands where it is asked, clamped to the collection; one to where it stands, or of a key not held, sends nothing.</summary>
    [Fact]
    public void MoveByKeyClampsTheIndexAndSkipsANoMove()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("b", "B"), new KeyedNodeItem("c", "C")]);
        root.ClearNotifications();

        Assert.True(root.KeyedItems.Move("a", 10));
        Assert.Equal(["b", "c", "a"], root.KeyedItems.Select(static item => item.Id));

        RecursiveChange move = Assert.Single(root.Notifications);

        Assert.Equal(RecursiveChangeKind.Move, move.Kind);
        Assert.Equal(0, move.OldIndex);
        Assert.Equal(2, move.Index);

        Assert.True(root.KeyedItems.Move("c", -3));
        Assert.Equal(["c", "b", "a"], root.KeyedItems.Select(static item => item.Id));
        AssertIndicesMatchTheList(root.KeyedItems);

        root.ClearNotifications();

        Assert.True(root.KeyedItems.Move("b", 1));
        Assert.False(root.KeyedItems.Move("missing", 0));
        Assert.Empty(root.Notifications);
    }

    /// <summary>A collection of items with no key has nothing a key could name: asking it by key is refused, not answered "not there".</summary>
    [Fact]
    public void AKeyedCallOnACollectionWithoutKeysIsRefused()
    {
        RootModel root = new();

        root.PlainItems.Add(new PlainLeafItem("A"));

        _ = Assert.Throws<InvalidOperationException>(() => root.PlainItems.TryGet("A", out _));
        _ = Assert.Throws<InvalidOperationException>(() => root.PlainItems.Remove("A"));
        _ = Assert.Throws<InvalidOperationException>(() => root.PlainItems.Move("A", 0));
    }

    private static void AssertIndicesMatchTheList(RecursiveCollection<KeyedNodeItem> collection)
    {
        KeyedNodeItem[] snapshot = [.. collection];

        for (var i = 0; i < snapshot.Length; i++)
            Assert.Equal(i, collection.IndexOf(snapshot[i]));
    }

    [Fact]
    public void AnItemIsReadOneSegmentBelowItsCollection()
    {
        RootModel root = new();
        KeyedNodeItem first = new("first", "A");

        root.KeyedItems.AddRange([first, new KeyedNodeItem("second", "B")]);

        Assert.True(root.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("first"), out var byKey));
        Assert.Same(first, byKey);
        Assert.True(root.KeyedItems.TryGetRecursiveValue(PathSegment.AtIndex(1), out var byIndex));
        Assert.Equal("B", Assert.IsType<KeyedNodeItem>(byIndex).Title);
        Assert.False(root.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("missing"), out _));
    }

    [Fact]
    public void ItemsAddedAsARangeStillNotifyAndClearedOnesStopNotifying()
    {
        RootModel root = new();
        KeyedNodeItem first = new("first", "A");
        KeyedNodeItem second = new("second", "B");

        root.KeyedItems.AddRange([first, second]);
        second.Title = "changed";

        Assert.Contains(root.Notifications, change => change.Path.ToString().EndsWith("].Title", StringComparison.Ordinal));

        root.KeyedItems.Clear();
        root.Notifications.Clear();
        second.Title = "again";

        Assert.DoesNotContain(root.Notifications, change => change.Path.ToString().EndsWith("Title", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateInstancesShouldThrow()
    {
        RootModel root = new();
        KeyedNodeItem item = new("item", "A");

        root.KeyedItems.Add(item);

        _ = Assert.Throws<InvalidOperationException>(() => root.KeyedItems.Add(item));
        _ = Assert.Throws<InvalidOperationException>(() => root.KeyedItems.Insert(0, item));

        RootModel otherRoot = new();

        _ = Assert.Throws<InvalidOperationException>(() => otherRoot.KeyedItems.Add(item));
    }

    [Fact]
    public void DuplicateIdsShouldThrow()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("same", "A"));

        _ = Assert.Throws<InvalidOperationException>(() =>
            root.KeyedItems.Add(new KeyedNodeItem("same", "B")));

        _ = Assert.Throws<InvalidOperationException>(() =>
            root.KeyedItems.AddRange(
            [
                new KeyedNodeItem("range-same", "A"),
                new KeyedNodeItem("range-same", "B")
            ]));
    }

    [Fact]
    public void RemoveRangeShouldDetachRemovedItemsAndNotifyOldItemIds()
    {
        RootModel root = new();

        KeyedNodeItem first = new("first", "A");
        KeyedNodeItem second = new("second", "B");
        KeyedNodeItem third = new("third", "C");

        root.KeyedItems.AddRange([first, second, third]);
        root.ClearNotifications();

        root.KeyedItems.RemoveRange(0, 2);

        Assert.Equal(2, root.Notifications.Count);

        RecursiveChange remove = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Remove, remove.Kind);
        Assert.Equal(["first", "second"], remove.OldItemIds);

        root.ClearNotifications();

        first.Title = "Detached";
        second.Title = "Detached";

        Assert.Empty(root.Notifications);
        Assert.False(root.TryGetRecursiveValue("KeyedItems[first].Title", out _));
        Assert.False(root.TryGetRecursiveValue("KeyedItems[second].Title", out _));
        Assert.Equal("C", root.GetRecursiveValue("KeyedItems[third].Title"));
    }

    [Fact]
    public void ClearShouldDetachAllItemsAndNotifyReset()
    {
        RootModel root = new();

        KeyedNodeItem first = new("first", "A");
        KeyedNodeItem second = new("second", "B");

        root.KeyedItems.AddRange([first, second]);
        root.ClearNotifications();

        root.KeyedItems.Clear();

        Assert.Equal(2, root.Notifications.Count);

        RecursiveChange reset = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Reset, reset.Kind);
        Assert.Equal("KeyedItems", reset.Path.ToString());

        root.ClearNotifications();

        first.Title = "Detached";
        second.Title = "Detached";

        Assert.Empty(root.Notifications);
    }

    [Fact]
    public void AnItemOwnedElsewhereIsRefusedBeforeTheCollectionChanges()
    {
        RootModel source = new();
        RootModel target = new();
        KeyedNodeItem card = new("card", "Card");
        KeyedNodeItem kept = new("kept", "Kept");

        source.KeyedItems.Add(card);
        target.KeyedItems.Add(kept);
        target.ClearNotifications();

        _ = Assert.Throws<InvalidOperationException>(() => target.KeyedItems.Add(card));
        _ = Assert.Throws<InvalidOperationException>(() => target.KeyedItems.Insert(0, card));
        _ = Assert.Throws<InvalidOperationException>(() => target.KeyedItems.AddRange([new KeyedNodeItem("fresh", "Fresh"), card]));
        _ = Assert.Throws<InvalidOperationException>(() => target.KeyedItems.InsertRange(0, [card]));
        _ = Assert.Throws<InvalidOperationException>(() => target.KeyedItems[0] = card);

        Assert.Equal(["kept"], target.KeyedItems.Select(item => item.Id));
        Assert.False(target.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("card"), out _));
        Assert.Empty(target.Notifications);

        // The refused item still reports to the collection it belongs to, and the one it did not replace still reports to its own.
        source.ClearNotifications();
        card.Title = "Moved";
        kept.Title = "Still here";

        Assert.Contains(source.Notifications, change => change.Path.ToString() == "KeyedItems[\"card\"].Title");
        Assert.Contains(target.Notifications, change => change.Path.ToString() == "KeyedItems[\"kept\"].Title");
    }

    [Fact]
    public void AnItemMovesOnceItsFirstCollectionLetsGo()
    {
        RootModel source = new();
        RootModel target = new();
        KeyedNodeItem card = new("card", "Card");

        source.KeyedItems.Add(card);

        Assert.True(source.KeyedItems.Remove(card));

        target.KeyedItems.Add(card);
        target.ClearNotifications();
        card.Title = "Moved";

        Assert.Contains(target.Notifications, change => change.Path.ToString() == "KeyedItems[\"card\"].Title");
    }

    [Fact]
    public void InsertRangeNotifiesOneAddAtItsIndexAndKeepsKeysValid()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("d", "D")]);
        root.ClearNotifications();

        root.KeyedItems.InsertRange(1, [new KeyedNodeItem("b", "B"), new KeyedNodeItem("c", "C")]);

        Assert.Equal(["a", "b", "c", "d"], [.. root.KeyedItems.Select(item => item.Id)]);
        Assert.Equal(2, root.Notifications.Count);

        RecursiveChange add = root.Notifications[0];

        Assert.Equal(RecursiveChangeKind.Add, add.Kind);
        Assert.Equal(1, add.Index);
        Assert.Equal(2, add.Count);
        Assert.Equal(["b", "c"], add.ItemIds);
        Assert.Equal("KeyedItems.Count", root.Notifications[1].Path.ToString());

        Assert.Equal(3, root.KeyedItems.IndexOf(root.KeyedItems[3]));
        Assert.True(root.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("d"), out var last));
        Assert.Equal("D", ((KeyedNodeItem)last!).Title);

        root.ClearNotifications();
        root.KeyedItems[2].Title = "C2";

        Assert.Equal("KeyedItems[\"c\"].Title", Assert.Single(root.Notifications).Path.ToString());
    }

    [Fact]
    public void AKeyedSetReplacesTheItemItNames()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("b", "B")]);

        KeyedNodeItem replacement = new("b", "B2");

        Assert.True(root.TrySetRecursiveValue("KeyedItems[b]", replacement));
        Assert.Same(replacement, root.KeyedItems[1]);
        Assert.False(root.TrySetRecursiveValue("KeyedItems[missing]", new KeyedNodeItem("missing", "M")));
        Assert.False(root.TrySetRecursiveValue("KeyedItems[5]", new KeyedNodeItem("c", "C")));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => root.KeyedItems[5] = new KeyedNodeItem("c", "C"));
    }

    /// <summary>
    /// A keyed set racing removals from the front lands on its own row, never on the row that shifted into the index it was
    /// found at: that one carries another id, and the set would throw.
    /// </summary>
    [Fact]
    public async Task AKeyedSetRacingARemovalNeverLandsOnAnotherRow()
    {
        RecursivePath target = RecursivePath.Parse("[k63]");

        for (var round = 0; round < 200; round++)
        {
            RecursiveCollection<KeyedLeafItem> items = [];

            for (var i = 0; i < 64; i++)
                items.Add(new KeyedLeafItem($"k{i}", "T"));

            Task remover = Task.Run(() =>
            {
                while (items.Count > 1)
                    items.RemoveAt(0);
            }, TestContext.Current.CancellationToken);

            while (!remover.IsCompleted)
                _ = items.TrySetRecursiveValue(target, new KeyedLeafItem("k63", "T"));

            await remover.ConfigureAwait(true);

            Assert.Equal("k63", Assert.Single(items).Id);
        }
    }

    [Fact]
    public void InsertRangeRefusesAnIndexPastTheEnd()
    {
        RootModel root = new();

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => root.KeyedItems.InsertRange(1, [new KeyedNodeItem("a", "A")]));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => root.KeyedItems.InsertRange(-1, [new KeyedNodeItem("a", "A")]));
        Assert.Empty(root.KeyedItems);
    }

    /// <summary>
    /// Every match goes in one pass: one remove per run of neighbouring matches, each at its place once the runs before it are gone,
    /// and one count change; the collection still finds the rest by key and by index.
    /// </summary>
    [Fact]
    public void RemoveAllEmitsOneRemovePerRunAndOneCountChange()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([.. "abcdefgh".Select(static c => new KeyedNodeItem(c.ToString(), c.ToString()))]);
        root.ClearNotifications();

        var removed = root.KeyedItems.RemoveAll(static item => item.Id is "b" or "c" or "f" or "h");

        Assert.Equal(4, removed);
        Assert.Equal(["a", "d", "e", "g"], root.KeyedItems.Select(static item => item.Id));
        Assert.Equal(4, root.Notifications.Count);

        RecursiveChange[] removes = [.. root.Notifications.Take(3)];

        Assert.All(removes, static change => Assert.Equal(RecursiveChangeKind.Remove, change.Kind));
        Assert.Equal([(1, 2), (3, 1), (4, 1)], removes.Select(static change => (change.Index, change.Count)));
        Assert.Equal(["b", "c", "f", "h"], removes.SelectMany(static change => change.OldItemIds));
        Assert.Equal("KeyedItems.Count", root.Notifications[3].Path.ToString());

        for (var i = 0; i < root.KeyedItems.Count; i++)
            Assert.Equal(i, root.KeyedItems.IndexOf(root.KeyedItems[i]));

        Assert.True(root.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("g"), out var found));
        Assert.Same(root.KeyedItems[3], found);
        Assert.False(root.KeyedItems.TryGetRecursiveValue(PathSegment.WithKey("f"), out _));
    }

    [Fact]
    public void RemoveAllOfNothingChangesNothing()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("a", "A"));
        root.ClearNotifications();

        Assert.Equal(0, root.KeyedItems.RemoveAll(static _ => false));
        Assert.Empty(root.Notifications);
    }

    /// <summary>A predicate that throws part way leaves every item where it was.</summary>
    [Fact]
    public void RemoveAllWhosePredicateThrowsLeavesTheCollectionAsItWas()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("b", "B")]);
        root.ClearNotifications();

        _ = Assert.Throws<InvalidOperationException>(() => root.KeyedItems.RemoveAll(static item => item.Id == "b" ? throw new InvalidOperationException() : true));

        Assert.Equal(["a", "b"], root.KeyedItems.Select(static item => item.Id));
        Assert.Empty(root.Notifications);
    }

    /// <summary>A removed item leaves its owner: it can go into another collection, and its changes no longer reach this one.</summary>
    [Fact]
    public void RemoveAllLetsGoOfTheRemovedItems()
    {
        RootModel root = new();
        KeyedNodeItem item = new("a", "A");

        root.KeyedItems.Add(item);
        _ = root.KeyedItems.RemoveAll(static _ => true);
        root.ClearNotifications();

        item.Title = "Changed";

        Assert.Empty(root.Notifications);

        RootModel other = new();

        other.KeyedItems.Add(item);
        Assert.Same(item, Assert.Single(other.KeyedItems));
    }

    /// <summary>A trim is a remove that says so; a range removed plainly does not.</summary>
    [Fact]
    public void TrimRangeEmitsARemoveMarkedTrimmed()
    {
        RootModel root = new();

        root.KeyedItems.AddRange([new KeyedNodeItem("a", "A"), new KeyedNodeItem("b", "B"), new KeyedNodeItem("c", "C")]);
        root.ClearNotifications();

        root.KeyedItems.TrimRange(0, 2);
        root.KeyedItems.RemoveRange(0, 1);

        RecursiveChange trim = root.Notifications[0];
        RecursiveChange remove = root.Notifications[2];

        Assert.Equal(RecursiveChangeKind.Remove, trim.Kind);
        Assert.True(trim.Trimmed);
        Assert.Equal(["a", "b"], trim.OldItemIds);
        Assert.Equal(RecursiveChangeKind.Remove, remove.Kind);
        Assert.False(remove.Trimmed);
        Assert.Empty(root.KeyedItems);
    }
}
