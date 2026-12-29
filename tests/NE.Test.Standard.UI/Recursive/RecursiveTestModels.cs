using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Test.Standard.UI.Recursive;

internal sealed partial class LeafModel : RecursiveObservable
{
    [RecursiveMember]
    public partial int Value { get; set; } = 1;
}

internal sealed partial class KeyedLeafItem(string id, string title) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Title { get; set; } = title;
}

internal sealed partial class PlainLeafItem(string title) : RecursiveObservable
{
    [RecursiveMember]
    public partial string Title { get; set; } = title;
}

internal sealed partial class ChildModel : RecursiveObservable
{
    [RecursiveMember]
    public partial string Name { get; set; } = "Child";

    [RecursiveMember]
    public partial LeafModel Leaf { get; set; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<KeyedLeafItem> KeyedItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<PlainLeafItem> PlainItems { get; } = [];
}

internal sealed partial class KeyedNodeItem(string id, string title) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Title { get; set; } = title;

    [RecursiveMember]
    public partial ChildModel Child { get; set; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<KeyedLeafItem> Children { get; } = [];
}

internal sealed partial class RootModel : RecursiveObservable
{
    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember]
    public partial string Title { get; set; } = "Root";

    [RecursiveMember]
    public partial ChildModel Child { get; set; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<KeyedNodeItem> KeyedItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<PlainLeafItem> PlainItems { get; } = [];

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);

    public void ClearNotifications()
        => Notifications.Clear();
}

/// <summary>An interface-typed recursive member: the declared type is not a <see cref="RecursiveObservable"/>, every value is.</summary>
internal interface INestedContract
{
    string Text { get; }
}

internal sealed partial class NestedContractModel : RecursiveObservable, INestedContract
{
    [RecursiveMember]
    public partial string Text { get; set; } = "nested";
}

internal sealed partial class InterfaceMemberModel : RecursiveObservable
{
    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember]
    public partial INestedContract Contract { get; set; } = new NestedContractModel();

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);
}

internal partial class BaseRecursiveModel : RecursiveObservable
{
    [RecursiveMember]
    public partial string BaseValue { get; set; } = "base";

    [RecursiveMember]
    public partial LeafModel BaseChild { get; set; } = new();
}

internal sealed partial class DerivedRecursiveModel : BaseRecursiveModel
{
    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember]
    public partial string DerivedValue { get; set; } = "derived";

    [RecursiveMember]
    public partial LeafModel DerivedChild { get; set; } = new();

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);
}

internal sealed partial class PrimaryConstructorRecursiveModel(LeafModel child, PlainLeafItem first) : RecursiveObservable
{
    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember]
    public partial LeafModel Child { get; set; } = child;

    [RecursiveMember(false)]
    public RecursiveCollection<PlainLeafItem> Items { get; } = [first];

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);
}

internal sealed partial class ExplicitConstructorRecursiveModel : RecursiveObservable
{
    [SuppressMessage("Style", "IDE0290:Use primary constructor", Justification = "Tests explicit non-primary constructor initialization order.")]
    public ExplicitConstructorRecursiveModel(LeafModel deferred)
    {
        Deferred = deferred;
    }

    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember]
    public partial LeafModel Initialized { get; set; } = new();

    [RecursiveMember(false)]
    public LeafModel Deferred { get; }

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);
}

internal sealed partial class ComputedRecursiveModel : RecursiveObservable
{
    private readonly LeafHolder _holder;

    [SuppressMessage("Style", "IDE0290:Use primary constructor", Justification = "Tests explicit non-primary constructor initialization order.")]
    public ComputedRecursiveModel(LeafModel leaf)
    {
        _holder = new LeafHolder(leaf);
    }

    public List<RecursiveChange> Notifications { get; } = [];

    [RecursiveMember(false)]
    public LeafModel Computed => _holder.Leaf;

    protected override void OnNotify(RecursiveChange change)
        => Notifications.Add(change);

    private sealed record LeafHolder(LeafModel Leaf);
}

internal sealed partial class UnconstrainedWrapperModel<T> : RecursiveObservable
{
    [RecursiveMember]
    public required partial T Value { get; set; }
}

internal sealed partial class AnnotatedNullableWrapperModel<T> : RecursiveObservable
{
    [RecursiveMember]
    public partial T? Value { get; set; }
}

internal sealed partial class ParameterNameCollisionModel : RecursiveObservable
{
    [RecursiveMember]
    public partial int offset { get; set; }

    [RecursiveMember]
    public partial string? value { get; set; }

    [RecursiveMember]
    public partial int @event { get; set; }
}

internal sealed partial class LinkedNodeModel(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember]
    public partial LinkedNodeModel? Next { get; set; }
}

internal sealed partial class ManualChildItem(string id, RecursiveObservable? manualChild = null) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember(false)]
    public RecursiveObservable? ManualChild { get; } = manualChild;
}
