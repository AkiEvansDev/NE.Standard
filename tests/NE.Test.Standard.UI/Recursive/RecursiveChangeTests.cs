using System;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class RecursiveChangeTests
{
    [Fact]
    public void AddShouldExposeNewItemIds()
    {
        RecursiveChange change = RecursiveChange.Add(RecursivePath.Parse("Items"), index: 2, count: 2, itemIds: ["a", "b"]);

        Assert.Equal(RecursiveChangeKind.Add, change.Kind);
        Assert.Equal("Items", change.Path.ToString());
        Assert.Equal(2, change.Index);
        Assert.Equal(2, change.Count);
        Assert.Equal(-1, change.OldIndex);
        Assert.Equal(["a", "b"], change.ItemIds);
        Assert.Empty(change.OldItemIds);
        Assert.True(change.HasItemIds);
        Assert.False(change.HasOldItemIds);
    }

    [Fact]
    public void RemoveShouldExposeOldItemIds()
    {
        RecursiveChange change = RecursiveChange.Remove(RecursivePath.Parse("Items"), index: 1, count: 2, oldItemIds: ["old-a", "old-b"]);

        Assert.Equal(RecursiveChangeKind.Remove, change.Kind);
        Assert.Equal(1, change.Index);
        Assert.Equal(2, change.Count);
        Assert.Empty(change.ItemIds);
        Assert.Equal(["old-a", "old-b"], change.OldItemIds);
        Assert.False(change.HasItemIds);
        Assert.True(change.HasOldItemIds);
    }

    [Fact]
    public void ReplaceShouldExposeOldAndNewItemIds()
    {
        RecursiveChange change = RecursiveChange.Replace(RecursivePath.Parse("Items"), index: 0, count: 1, oldItemIds: ["old"], itemIds: ["new"]);

        Assert.Equal(RecursiveChangeKind.Replace, change.Kind);
        Assert.Equal(0, change.Index);
        Assert.Equal(0, change.OldIndex);
        Assert.Equal(["new"], change.ItemIds);
        Assert.Equal(["old"], change.OldItemIds);
    }

    [Fact]
    public void MoveShouldExposeMovedItemIds()
    {
        RecursiveChange change = RecursiveChange.Move(RecursivePath.Parse("Items"), oldIndex: 1, newIndex: 3, count: 1, itemIds: ["item"]);

        Assert.Equal(RecursiveChangeKind.Move, change.Kind);
        Assert.Equal(3, change.Index);
        Assert.Equal(1, change.OldIndex);
        Assert.Equal(["item"], change.ItemIds);
        Assert.Empty(change.OldItemIds);
    }

    [Fact]
    public void PrependShouldMaterializeFullPathLazily()
    {
        RecursiveChange change = RecursiveChange
            .Set(RecursivePath.Parse("Title"))
            .Prepend(PathSegment.WithKey("item-1"))
            .Prepend(RecursivePath.Parse("Items"));

        Assert.Equal("Items[\"item-1\"].Title", change.Path.ToString());
    }

    [Fact]
    public void ItemIdArraysShouldBeDefensivelyCopied()
    {
        string[] itemIds = ["a"];
        RecursiveChange change = RecursiveChange.Add(RecursivePath.Parse("Items"), 0, 1, itemIds);

        itemIds[0] = "changed";

        Assert.Equal(["a"], change.ItemIds);
    }

    [Fact]
    public void SetAndResetShouldRejectCollectionMetadata()
    {
        _ = Assert.Throws<ArgumentException>(() => new RecursiveChange(RecursiveChangeKind.Set, RecursivePath.Empty, index: 0));
        _ = Assert.Throws<ArgumentException>(() => new RecursiveChange(RecursiveChangeKind.Reset, RecursivePath.Empty, count: 1));
    }

    [Fact]
    public void CollectionChangesShouldValidateItemIdCounts()
    {
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Add(RecursivePath.Parse("Items"), 0, 2, ["a"]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Remove(RecursivePath.Parse("Items"), 0, 2, ["a"]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Replace(RecursivePath.Parse("Items"), 0, 2, ["old"], ["new-1", "new-2"]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Replace(RecursivePath.Parse("Items"), 0, 2, ["old-1", "old-2"], ["new"]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Move(RecursivePath.Parse("Items"), 0, 1, 2, ["a"]));
    }

    [Fact]
    public void CollectionChangesShouldRejectWhitespaceItemIds()
    {
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Add(RecursivePath.Parse("Items"), 0, 1, [" "]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Remove(RecursivePath.Parse("Items"), 0, 1, [""]));
        _ = Assert.Throws<ArgumentException>(() => RecursiveChange.Replace(RecursivePath.Parse("Items"), 0, 1, ["old"], [" "]));
        _ = Assert.Throws<ArgumentNullException>(() => RecursiveChange.Replace(RecursivePath.Parse("Items"), 0, 1, ["old"], [null!]));
    }

    [Fact]
    public void CollectionChangesShouldValidateIndexesAndCounts()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => RecursiveChange.Add(RecursivePath.Parse("Items"), -1, 1, []));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => RecursiveChange.Remove(RecursivePath.Parse("Items"), 0, 0, []));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => RecursiveChange.Move(RecursivePath.Parse("Items"), -1, 0, 1, []));
    }
}
