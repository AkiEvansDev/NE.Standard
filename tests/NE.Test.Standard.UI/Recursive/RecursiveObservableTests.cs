using System;
using NE.Standard.UI.Abstractions.Recursive;
using Xunit;

namespace NE.Test.Standard.UI.Recursive;

public sealed class RecursiveObservableTests
{
    [Fact]
    public void PropertyChangeShouldNotifyCanonicalPath()
    {
        RootModel root = new()
        {
            Title = "Changed"
        };

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("Title", change.Path.ToString());
    }

    [Fact]
    public void NestedPropertyChangeShouldNotifyFullPath()
    {
        RootModel root = new();

        root.Child.Leaf.Value = 42;

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("Child.Leaf.Value", change.Path.ToString());
    }

    /// <summary>
    /// Notification and path resolution are generated apart, so a path that notifies but reads back
    /// <see langword="null"/> would push that null to the client as the new value.
    /// </summary>
    [Fact]
    public void InterfaceTypedMemberChangeShouldBeReadableByItsNotifiedPath()
    {
        InterfaceMemberModel root = new();

        ((NestedContractModel)root.Contract).Text = "changed";

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("Contract.Text", change.Path.ToString());
        Assert.True(root.TryGetRecursiveValue(change.Path, out var value));
        Assert.Equal("changed", value);
    }

    [Fact]
    public void InterfaceTypedMemberShouldBeSettableByNestedPath()
    {
        InterfaceMemberModel root = new();

        Assert.True(root.TrySetRecursiveValue("Contract.Text", "written"));
        Assert.Equal("written", ((NestedContractModel)root.Contract).Text);
    }

    [Fact]
    public void CollectionItemChangeShouldNotifyKeyPathWhenItemSupportsKeys()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("item-1", "A"));
        root.ClearNotifications();

        root.KeyedItems[0].Title = "B";

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("KeyedItems[\"item-1\"].Title", change.Path.ToString());
    }

    [Fact]
    public void CollectionItemChangeShouldNotifyIndexPathWhenItemDoesNotSupportKeys()
    {
        RootModel root = new();

        root.PlainItems.Add(new PlainLeafItem("A"));
        root.ClearNotifications();

        root.PlainItems[0].Title = "B";

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("PlainItems[0].Title", change.Path.ToString());
    }

    [Fact]
    public void DeepNestedCollectionItemChangeShouldNotifyFullKeyPath()
    {
        RootModel root = new();

        KeyedNodeItem item = new("item-1", "A");
        item.Children.Add(new KeyedLeafItem("child-1", "Child"));

        root.KeyedItems.Add(item);
        root.ClearNotifications();

        item.Children[0].Title = "Changed";

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("KeyedItems[\"item-1\"].Children[\"child-1\"].Title", change.Path.ToString());
    }

    [Fact]
    public void GetRecursiveValueShouldResolvePropertiesIndexesAndKeys()
    {
        RootModel root = new();

        KeyedNodeItem keyed = new("item.with.dots", "Keyed");
        keyed.Children.Add(new KeyedLeafItem("child.with.dots", "Child"));

        root.KeyedItems.Add(keyed);
        root.PlainItems.Add(new PlainLeafItem("Plain"));

        Assert.Equal("Root", root.GetRecursiveValue("Title"));
        Assert.Equal("Keyed", root.GetRecursiveValue("KeyedItems[\"item.with.dots\"].Title"));
        Assert.Equal("Child", root.GetRecursiveValue("KeyedItems[\"item.with.dots\"].Children[\"child.with.dots\"].Title"));
        Assert.Equal("Plain", root.GetRecursiveValue("PlainItems[0].Title"));
    }

    [Fact]
    public void SetRecursiveValueShouldSetNestedValueAndNotifyCanonicalPath()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("item-1", "A"));
        root.ClearNotifications();

        root.SetRecursiveValue("KeyedItems[item-1].Title", "B");

        Assert.Equal("B", root.KeyedItems[0].Title);

        RecursiveChange change = Assert.Single(root.Notifications);

        Assert.Equal("KeyedItems[\"item-1\"].Title", change.Path.ToString());
    }

    [Fact]
    public void TryGetAndTrySetShouldReturnFalseForInvalidPaths()
    {
        RootModel root = new();

        root.KeyedItems.Add(new KeyedNodeItem("item-1", "A"));

        Assert.False(root.TryGetRecursiveValue("KeyedItems[missing].Title", out var missingValue));
        Assert.Null(missingValue);

        Assert.False(root.TryGetRecursiveValue("KeyedItems[10].Title", out var outOfRangeValue));
        Assert.Null(outOfRangeValue);

        Assert.False(root.TrySetRecursiveValue("KeyedItems[item-1].Title", 123));
        Assert.Equal("A", root.KeyedItems[0].Title);

        Assert.False(root.TrySetRecursiveValue("KeyedItems[item-1].Unknown", "B"));
    }

    [Fact]
    public void ReplacingRecursivePropertyShouldDetachOldSubtreeAndAttachNewSubtree()
    {
        RootModel root = new();

        ChildModel oldChild = root.Child;
        oldChild.KeyedItems.Add(new KeyedLeafItem("old-item", "Old"));

        ChildModel newChild = new();
        newChild.KeyedItems.Add(new KeyedLeafItem("new-item", "New"));

        root.Child = newChild;
        root.ClearNotifications();

        oldChild.Name = "Detached";
        oldChild.Leaf.Value = 100;
        oldChild.KeyedItems[0].Title = "DetachedItem";

        Assert.Empty(root.Notifications);

        newChild.Name = "Attached";
        newChild.Leaf.Value = 200;
        newChild.KeyedItems[0].Title = "AttachedItem";

        Assert.Equal(3, root.Notifications.Count);
        Assert.Equal("Child.Name", root.Notifications[0].Path.ToString());
        Assert.Equal("Child.Leaf.Value", root.Notifications[1].Path.ToString());
        Assert.Equal("Child.KeyedItems[\"new-item\"].Title", root.Notifications[2].Path.ToString());
    }

    [Fact]
    public void ReplacingCollectionItemShouldDetachOldSubtreeAndAttachNewSubtree()
    {
        RootModel root = new();

        KeyedNodeItem oldItem = new("old", "Old");
        oldItem.Children.Add(new KeyedLeafItem("old-child", "OldChild"));

        root.KeyedItems.Add(oldItem);

        KeyedNodeItem newItem = new("new", "New");
        newItem.Children.Add(new KeyedLeafItem("new-child", "NewChild"));

        root.KeyedItems[0] = newItem;
        root.ClearNotifications();

        oldItem.Title = "Detached";
        oldItem.Children[0].Title = "DetachedChild";

        Assert.Empty(root.Notifications);
        Assert.False(root.TryGetRecursiveValue("KeyedItems[old].Title", out _));

        newItem.Title = "Attached";
        newItem.Children[0].Title = "AttachedChild";

        Assert.Equal(2, root.Notifications.Count);
        Assert.Equal("KeyedItems[\"new\"].Title", root.Notifications[0].Path.ToString());
        Assert.Equal("KeyedItems[\"new\"].Children[\"new-child\"].Title", root.Notifications[1].Path.ToString());
    }

    [Fact]
    public void InheritanceShouldResolveBaseAndDerivedGeneratedMembers()
    {
        DerivedRecursiveModel model = new();

        Assert.Equal("base", model.GetRecursiveValue("BaseValue"));
        Assert.Equal("derived", model.GetRecursiveValue("DerivedValue"));

        Assert.True(model.TrySetRecursiveValue("BaseValue", "base-2"));
        Assert.True(model.TrySetRecursiveValue("DerivedValue", "derived-2"));

        Assert.Equal("base-2", model.BaseValue);
        Assert.Equal("derived-2", model.DerivedValue);
    }

    [Fact]
    public void InheritanceShouldNotifyBaseAndDerivedGeneratedMembers()
    {
        DerivedRecursiveModel model = new()
        {
            BaseValue = "base-2",
            DerivedValue = "derived-2"
        };
        model.BaseChild.Value = 10;
        model.DerivedChild.Value = 20;

        Assert.Equal(4, model.Notifications.Count);
        Assert.Equal("BaseValue", model.Notifications[0].Path.ToString());
        Assert.Equal("DerivedValue", model.Notifications[1].Path.ToString());
        Assert.Equal("BaseChild.Value", model.Notifications[2].Path.ToString());
        Assert.Equal("DerivedChild.Value", model.Notifications[3].Path.ToString());
    }

    [Fact]
    public void SharedRecursiveChildShouldThrow()
    {
        RootModel first = new();
        RootModel second = new();

        ChildModel child = new();

        first.Child = child;

        _ = Assert.Throws<InvalidOperationException>(() => second.Child = child);
    }

    [Fact]
    public void ARefusedSharedNodeNamesWhereItStandsAndWhereItWasPut()
    {
        RootModel root = new();
        KeyedNodeItem node = new("n1", "Node");
        KeyedLeafItem leaf = new("low", "Low");

        root.KeyedItems.Add(node);
        root.Child.KeyedItems.Add(leaf);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => node.Children.Add(leaf));

        Assert.Contains("stands at 'Child.KeyedItems[\"low\"]' on RootModel", refused.Message, StringComparison.Ordinal);
        Assert.Contains("put at 'KeyedItems[\"n1\"].Children[\"low\"]' on RootModel", refused.Message, StringComparison.Ordinal);
        Assert.Contains("(SetOptions)", refused.Message, StringComparison.Ordinal);

        RootModel other = new();

        refused = Assert.Throws<InvalidOperationException>(() => other.Child = root.Child);

        Assert.Contains("stands at 'Child' on RootModel and is being put at 'Child' on RootModel", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedSharedNodeWritesItsKeyAsAPathEscapesIt()
    {
        RootModel root = new();
        KeyedNodeItem node = new("n1", "Node");
        KeyedLeafItem leaf = new("say \"hi\"", "Quoted");

        root.KeyedItems.Add(node);
        root.Child.KeyedItems.Add(leaf);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => node.Children.Add(leaf));

        Assert.Contains("stands at 'Child.KeyedItems[\"say \\\"hi\\\"\"]' on RootModel", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedChildLeavesThePropertyAndItsOldChildAsTheyWere()
    {
        RootModel first = new();
        RootModel second = new();
        ChildModel shared = first.Child;
        ChildModel kept = second.Child;

        second.ClearNotifications();

        _ = Assert.Throws<InvalidOperationException>(() => second.Child = shared);

        Assert.Same(kept, second.Child);
        Assert.Empty(second.Notifications);

        kept.Name = "Still attached";

        Assert.Equal("Child.Name", Assert.Single(second.Notifications).Path.ToString());
    }

    [Fact]
    public void AChildHeldInTwoPlacesUnderOneOwnerIsRefused()
    {
        DerivedRecursiveModel model = new();
        LeafModel leaf = model.BaseChild;

        _ = Assert.Throws<InvalidOperationException>(() => model.DerivedChild = leaf);

        model.Notifications.Clear();
        leaf.Value = 5;

        Assert.Equal("BaseChild.Value", Assert.Single(model.Notifications).Path.ToString());
    }

    [Fact]
    public void AChildMovesToAnotherPlaceOnceItsFirstLetsGo()
    {
        DerivedRecursiveModel model = new();
        LeafModel leaf = model.BaseChild;

        model.BaseChild = new LeafModel();
        model.DerivedChild = leaf;
        model.Notifications.Clear();
        leaf.Value = 7;

        Assert.Equal("DerivedChild.Value", Assert.Single(model.Notifications).Path.ToString());
    }

    [Fact]
    public void PrimaryAndExplicitConstructorModelsForwardInitialChildrenAndRefuseSharing()
    {
        LeafModel child = new();
        PlainLeafItem first = new("first");
        PrimaryConstructorRecursiveModel primary = new(child, first);

        child.Value = 4;
        first.Title = "updated";

        Assert.Equal(["Child.Value", "Items[0].Title"], primary.Notifications.ConvertAll(static change => change.Path.ToString()));

        RootModel other = new();
        _ = Assert.Throws<InvalidOperationException>(() => other.Child.Leaf = child);
        _ = Assert.Throws<InvalidOperationException>(() => other.PlainItems.Add(first));

        LeafModel deferred = new();
        ExplicitConstructorRecursiveModel explicitModel = new(deferred);

        explicitModel.Initialized.Value = 6;
        Assert.Equal("Initialized.Value", Assert.Single(explicitModel.Notifications).Path.ToString());

        explicitModel.Notifications.Clear();
        Assert.True(explicitModel.TryGetRecursiveValue("Deferred.Value", out var readValue));
        Assert.Equal(1, readValue);

        deferred.Value = 8;
        Assert.Equal("Deferred.Value", Assert.Single(explicitModel.Notifications).Path.ToString());
        _ = Assert.Throws<InvalidOperationException>(() => other.Child.Leaf = deferred);
    }

    [Fact]
    public void ComputedRecursiveMemberSkipsBaseConstructorReadAndAttachesOnPathAccess()
    {
        LeafModel leaf = new();
        ComputedRecursiveModel computed = new(leaf);

        Assert.True(computed.TrySetRecursiveValue("Computed.Value", 4));
        Assert.Equal("Computed.Value", Assert.Single(computed.Notifications).Path.ToString());

        computed.Notifications.Clear();
        leaf.Value = 8;

        Assert.Equal("Computed.Value", Assert.Single(computed.Notifications).Path.ToString());

        RootModel other = new();
        _ = Assert.Throws<InvalidOperationException>(() => other.Child.Leaf = leaf);
    }

    [Fact]
    public void OpenGenericMemberAcceptsNullOnlyWhenClosedTypeAllowsNull()
    {
        UnconstrainedWrapperModel<string?> textWrapper = new() { Value = "present" };
        Assert.True(textWrapper.TrySetRecursiveValue("Value", null));
        Assert.Null(textWrapper.Value);

        UnconstrainedWrapperModel<int?> nullableNumberWrapper = new() { Value = 8 };
        Assert.True(nullableNumberWrapper.TrySetRecursiveValue("Value", null));
        Assert.Null(nullableNumberWrapper.Value);

        UnconstrainedWrapperModel<int> numberWrapper = new() { Value = 8 };
        Assert.False(numberWrapper.TrySetRecursiveValue("Value", null));
        Assert.Equal(8, numberWrapper.Value);

        AnnotatedNullableWrapperModel<int> annotatedInt = new() { Value = 42 };
        Assert.False(annotatedInt.TrySetRecursiveValue("Value", null));
        Assert.Equal(42, annotatedInt.Value);

        AnnotatedNullableWrapperModel<string> annotatedString = new() { Value = "hello" };
        Assert.True(annotatedString.TrySetRecursiveValue("Value", null));
        Assert.Null(annotatedString.Value);

        ParameterNameCollisionModel collision = new();
        Assert.True(collision.TrySetRecursiveValue("offset", 20));
        Assert.True(collision.TrySetRecursiveValue("value", "ok"));
        Assert.True(collision.TrySetRecursiveValue("event", 6));
        Assert.Equal(20, collision.offset);
        Assert.Equal("ok", collision.value);
        Assert.Equal(6, collision.@event);
        Assert.Equal(20, collision.GetRecursiveValue("offset"));
        Assert.Equal("ok", collision.GetRecursiveValue("value"));
        Assert.Equal(6, collision.GetRecursiveValue("event"));
    }

    [Fact]
    public void RepeatedCollectionCountNotificationsReuseCachedForwardedChangeWhileUniqueWritesPropagateExactPaths()
    {
        RootModel root = new();
        root.Child.Leaf.Value = 2;
        root.Child.Leaf.Value = 4;

        Assert.Equal(2, root.Notifications.Count);
        Assert.NotSame(root.Notifications[0], root.Notifications[1]);
        Assert.Equal("Child.Leaf.Value", root.Notifications[0].Path.ToString());
        Assert.Equal("Child.Leaf.Value", root.Notifications[1].Path.ToString());

        root.ClearNotifications();
        root.Child.KeyedItems.Add(new KeyedLeafItem("k1", "One"));
        root.Child.KeyedItems.Add(new KeyedLeafItem("k2", "Two"));
        root.Child.KeyedItems.Add(new KeyedLeafItem("k3", "Three"));
        root.Child.KeyedItems.Add(new KeyedLeafItem("k4", "Four"));

        RecursiveChange[] countChanges = [.. root.Notifications.FindAll(static c => c.Path.ToString() == "Child.KeyedItems.Count")];
        Assert.Equal(4, countChanges.Length);
        Assert.Same(countChanges[2], countChanges[3]);
    }

    [Fact]
    public void SelfAndAncestorCyclesAreRefusedBeforeMutatingOwners()
    {
        LinkedNodeModel first = new("a");
        LinkedNodeModel second = new("b");
        LinkedNodeModel third = new("c");

        _ = Assert.Throws<InvalidOperationException>(() => first.Next = first);
        Assert.Null(first.Next);

        first.Next = second;
        second.Next = third;

        _ = Assert.Throws<InvalidOperationException>(() => second.Next = first);
        Assert.Same(third, second.Next);

        _ = Assert.Throws<InvalidOperationException>(() => third.Next = first);
        Assert.Null(third.Next);
    }

    [Fact]
    public void MultiItemCollectionBatchesRejectChildlessLeafSharedWithFollowingItemAtomically()
    {
        RecursiveCollection<ManualChildItem> items = [new ManualChildItem("seed")];
        ManualChildItem sharedLeaf = new("leaf");
        ManualChildItem holder = new("holder", sharedLeaf);

        _ = Assert.Throws<InvalidOperationException>(() => items.AddRange([sharedLeaf, holder]));
        Assert.Equal("seed", Assert.Single(items).Id);

        _ = Assert.Throws<InvalidOperationException>(() => items.ReplaceAll([sharedLeaf, holder]));
        Assert.Equal("seed", Assert.Single(items).Id);

        _ = Assert.Throws<InvalidOperationException>(() => items.Sync([sharedLeaf, holder]));
        Assert.Equal("seed", Assert.Single(items).Id);

        _ = Assert.Throws<InvalidOperationException>(() => items.Sync(["leaf", "holder"], static key => key, key => key == "leaf" ? sharedLeaf : holder));
        Assert.Equal("seed", Assert.Single(items).Id);
    }
}
