using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Primitives.Constants;

namespace NE.Standard.UI.Compiled.Indexes;

/// <summary>
/// Provides graph lookup access to compiled UI components and component slots.
/// </summary>
public sealed class UIComponentGraph
{
    private readonly record struct ComponentSlotKindKey(UIComponentId ComponentId, UIComponentSlotKind Kind);
    private readonly record struct ComponentSlotExactKey(UIComponentId ComponentId, UIComponentSlotKind Kind, string? Key);

    private static readonly UIComponentSlot[] EmptySlots = [];
    private static readonly UIComponentId[] EmptyChildren = [];

    private readonly FrozenDictionary<UIComponentId, UIComponentNode> _nodes;
    private readonly FrozenDictionary<ComponentSlotKindKey, UIComponentSlot[]> _slotsByKind;
    private readonly FrozenDictionary<ComponentSlotExactKey, UIComponentSlot> _slotsByExactKey;
    private readonly FrozenDictionary<UIComponentId, UIComponentSlot> _slotsByRoot;
    private readonly FrozenDictionary<string, UIComponentId> _componentIdsByAuthoringId;
    private readonly FrozenDictionary<UIComponentId, UIComponentId[]> _itemScopes;
    private readonly UIComponentNode[] _all;

    /// <summary>
    /// Initializes the component graph and validates node and slot references.
    /// </summary>
    public UIComponentGraph(UIComponentNode[] nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        _all = [.. nodes];

        Dictionary<UIComponentId, UIComponentNode> nodeBuilder = [with(nodes.Length)];
        Dictionary<ComponentSlotKindKey, List<UIComponentSlot>> slotsByKindBuilder = [];
        Dictionary<ComponentSlotExactKey, UIComponentSlot> slotsByExactKeyBuilder = [];
        Dictionary<UIComponentId, UIComponentSlot> slotsByRootBuilder = [];
        Dictionary<string, UIComponentId> idsByAuthoringId = [with(StringComparer.Ordinal)];

        for (var i = 0; i < nodes.Length; i++)
        {
            UIComponentNode node = nodes[i];

            if (node.ComponentId.IsEmpty)
                throw new InvalidOperationException("Component id must not be empty.");

            if (node.ContextId.IsEmpty)
                throw new InvalidOperationException($"Component '{node.ComponentId}' context id must not be empty.");

            ArgumentException.ThrowIfNullOrWhiteSpace(node.TypeKey);

            if (!nodeBuilder.TryAdd(node.ComponentId, node))
                throw new InvalidOperationException($"Component '{node.ComponentId}' is already registered.");

            ArgumentException.ThrowIfNullOrWhiteSpace(node.AuthoringId);

            if (!idsByAuthoringId.TryAdd(node.AuthoringId, node.ComponentId))
                throw new InvalidOperationException($"Authoring component id '{node.AuthoringId}' is already registered.");

            for (var slotIndex = 0; slotIndex < node.Slots.Length; slotIndex++)
            {
                UIComponentSlot slot = node.Slots[slotIndex];

                ValidateSlot(node, slot);

                GroupingIndex.Add(slotsByKindBuilder, new ComponentSlotKindKey(node.ComponentId, slot.Kind), slot);
                _ = slotsByRootBuilder.TryAdd(slot.RootComponentId, slot);

                if (slot.Kind != UIComponentSlotKind.Child)
                {
                    ComponentSlotExactKey exactKey = new(node.ComponentId, slot.Kind, slot.Key);

                    if (!slotsByExactKeyBuilder.TryAdd(exactKey, slot))
                        throw new InvalidOperationException($"Slot '{slot.Kind}' with key '{slot.Key}' is already registered for component '{node.ComponentId}'.");
                }
            }
        }

        for (var i = 0; i < nodes.Length; i++)
            ValidateNodeReferences(nodes[i], nodeBuilder);

        // Read on every command: worked out once per view, and a component that starts no row shares its parent's array.
        Dictionary<UIComponentId, UIComponentId[]> itemScopes = [with(nodes.Length)];

        for (var i = 0; i < nodes.Length; i++)
            ResolveItemScopes(nodes[i], nodeBuilder, itemScopes);

        _nodes = nodeBuilder.ToFrozenDictionary();
        _slotsByKind = GroupingIndex.Freeze(slotsByKindBuilder);
        _slotsByExactKey = slotsByExactKeyBuilder.ToFrozenDictionary();
        _slotsByRoot = slotsByRootBuilder.ToFrozenDictionary();
        _componentIdsByAuthoringId = idsByAuthoringId.ToFrozenDictionary(StringComparer.Ordinal);
        _itemScopes = itemScopes.ToFrozenDictionary();
    }

    /// <summary>A node's item scopes, outermost first, built down from the nearest ancestor already resolved.</summary>
    private static void ResolveItemScopes(UIComponentNode node, Dictionary<UIComponentId, UIComponentNode> nodes, Dictionary<UIComponentId, UIComponentId[]> resolved)
    {
        List<UIComponentNode> unresolved = [];
        UIComponentId[] scopes = [];

        for (UIComponentNode? current = node; current is not null; current = current.ParentId is UIComponentId parent ? nodes[parent] : null)
        {
            if (resolved.TryGetValue(current.ComponentId, out UIComponentId[]? known))
            {
                scopes = known;
                break;
            }

            unresolved.Add(current);
        }

        for (var i = unresolved.Count - 1; i >= 0; i--)
        {
            if (unresolved[i].DefinesContextParameter)
                scopes = [.. scopes, unresolved[i].ComponentId];

            resolved[unresolved[i].ComponentId] = scopes;
        }
    }

    /// <summary>
    /// Gets all registered component nodes.
    /// </summary>
    public IReadOnlyList<UIComponentNode> All => _all;

    /// <summary>
    /// Gets child component ids for a component.
    /// </summary>
    public IReadOnlyList<UIComponentId> GetChildren(UIComponentId componentId)
    {
        UIComponentId[] children = GetRequired(componentId).Children;

        return children.Length == 0 ? EmptyChildren : children;
    }

    /// <summary>
    /// Gets slots of the specified kind owned by a component.
    /// </summary>
    public IReadOnlyList<UIComponentSlot> GetSlots(UIComponentId componentId, UIComponentSlotKind kind)
    {
        if (componentId.IsEmpty)
            throw new ArgumentException("Component id must not be empty.", nameof(componentId));

        return _slotsByKind.TryGetValue(new ComponentSlotKindKey(componentId, kind), out UIComponentSlot[]? slots)
            ? slots
            : EmptySlots;
    }

    /// <summary>
    /// Attempts to get a non-child slot by owner, kind, and optional key.
    /// </summary>
    public bool TryGetSlot(UIComponentId componentId, UIComponentSlotKind kind, [NotNullWhen(true)] out UIComponentSlot? slot, string? key = null)
        => componentId.IsEmpty
            ? throw new ArgumentException("Component id must not be empty.", nameof(componentId))
            : _slotsByExactKey.TryGetValue(new ComponentSlotExactKey(componentId, kind, key), out slot);

    /// <summary>
    /// Gets a non-child slot by owner, kind, and optional key, or throws when it is not registered.
    /// </summary>
    public UIComponentSlot GetRequiredSlot(UIComponentId componentId, UIComponentSlotKind kind, string? key = null)
        => TryGetSlot(componentId, kind, out UIComponentSlot? slot, key)
            ? slot
            : throw new InvalidOperationException($"Slot '{kind}' was not found.");

    /// <summary>
    /// Attempts to get a component node by id.
    /// </summary>
    public bool TryGet(UIComponentId componentId, [NotNullWhen(true)] out UIComponentNode? node)
        => componentId.IsEmpty
            ? throw new ArgumentException("Component id must not be empty.", nameof(componentId))
            : _nodes.TryGetValue(componentId, out node);

    /// <summary>
    /// Gets a component node by id or throws when it is not registered.
    /// </summary>
    public UIComponentNode GetRequired(UIComponentId componentId)
        => TryGet(componentId, out UIComponentNode? node)
            ? node
            : throw new InvalidOperationException($"Component '{componentId}' was not found.");

    /// <summary>
    /// The roots of the item scopes (row templates) a component stands in, outermost first, the component itself included: where each
    /// key of its row address begins. Empty for a component the graph does not hold.
    /// </summary>
    public IReadOnlyList<UIComponentId> GetItemScopes(UIComponentId componentId)
        => !componentId.IsEmpty && _itemScopes.TryGetValue(componentId, out UIComponentId[]? scopes) ? scopes : EmptyChildren;

    /// <summary>
    /// Counts how many outermost item row scopes <paramref name="first"/> and <paramref name="second"/> share, treating co-rendered
    /// composite slots of one row host (such as two columns of one table row) as the same row scope while keeping separate hosts,
    /// group headers, and mutually exclusive template variants distinct.
    /// </summary>
    public int GetSharedItemScopeDepth(UIComponentId first, UIComponentId second)
    {
        IReadOnlyList<UIComponentId> firstScopes = GetItemScopes(first);
        IReadOnlyList<UIComponentId> secondScopes = GetItemScopes(second);
        var limit = Math.Min(firstScopes.Count, secondScopes.Count);
        var depth = 0;

        while (depth < limit && AreSameItemRowScope(firstScopes[depth], secondScopes[depth]))
            depth++;

        return depth;
    }

    /// <summary>
    /// Whether <paramref name="outer"/> stands in the same row as <paramref name="inner"/>, in an enclosing outer row, or outside all rows.
    /// </summary>
    public bool SharesOuterItemScopes(UIComponentId outer, UIComponentId inner)
    {
        IReadOnlyList<UIComponentId> outerScopes = GetItemScopes(outer);
        IReadOnlyList<UIComponentId> innerScopes = GetItemScopes(inner);

        return outerScopes.Count <= innerScopes.Count && GetSharedItemScopeDepth(outer, inner) == outerScopes.Count;
    }

    private bool AreSameItemRowScope(UIComponentId firstScopeRoot, UIComponentId secondScopeRoot)
    {
        if (firstScopeRoot == secondScopeRoot)
            return true;

        if (!_slotsByRoot.TryGetValue(firstScopeRoot, out UIComponentSlot? firstSlot)
            || !_slotsByRoot.TryGetValue(secondScopeRoot, out UIComponentSlot? secondSlot)
            || firstSlot.OwnerComponentId != secondSlot.OwnerComponentId)
        {
            return false;
        }

        if (firstSlot.Kind == UIComponentSlotKind.GroupTemplate || secondSlot.Kind == UIComponentSlotKind.GroupTemplate)
            return false;

        if (TryGetSlot(firstSlot.OwnerComponentId, UIComponentSlotKind.TemplateVariant, out _, TemplateNames.Row))
        {
            if (firstSlot.KeyProperty is not null
                && secondSlot.KeyProperty is not null
                && string.Equals(BaseSlotKey(firstSlot.Key), BaseSlotKey(secondSlot.Key), StringComparison.Ordinal))
            {
                return string.Equals(firstSlot.Key, secondSlot.Key, StringComparison.Ordinal);
            }

            return true;
        }

        return (firstSlot.Kind == UIComponentSlotKind.Template && string.Equals(secondSlot.Key, TemplateNames.Submenu, StringComparison.Ordinal))
            || (secondSlot.Kind == UIComponentSlotKind.Template && string.Equals(firstSlot.Key, TemplateNames.Submenu, StringComparison.Ordinal));
    }

    private static string? BaseSlotKey(string? key)
    {
        if (key is null)
            return null;

        var colon = key.IndexOf(':', StringComparison.Ordinal);
        return colon < 0 ? key : key[..colon];
    }

    /// <summary>
    /// Attempts to get a compiled component id by authoring component id.
    /// </summary>
    public bool TryGetComponentId(string authoringId, out UIComponentId componentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authoringId);

        return _componentIdsByAuthoringId.TryGetValue(authoringId, out componentId);
    }

    /// <summary>
    /// Gets a compiled component id by authoring component id or throws when it is not registered.
    /// </summary>
    public UIComponentId GetRequiredComponentId(string authoringId)
        => TryGetComponentId(authoringId, out UIComponentId componentId)
            ? componentId
            : throw new InvalidOperationException($"Component '{authoringId}' was not found.");

    private static void ValidateSlot(UIComponentNode owner, UIComponentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);

        if (slot.OwnerComponentId.IsEmpty)
            throw new InvalidOperationException($"Component '{owner.ComponentId}' has slot with empty owner component id.");

        if (slot.RootComponentId.IsEmpty)
            throw new InvalidOperationException($"Component '{owner.ComponentId}' has slot with empty root component id.");

        if (!slot.OwnerComponentId.Equals(owner.ComponentId))
            throw new InvalidOperationException($"Slot owner '{slot.OwnerComponentId}' does not match component '{owner.ComponentId}'.");
    }

    private static void ValidateNodeReferences(UIComponentNode node, Dictionary<UIComponentId, UIComponentNode> nodes)
    {
        if (node.ParentId is { } parentId)
        {
            if (parentId.IsEmpty)
                throw new InvalidOperationException($"Component '{node.ComponentId}' parent id must not be empty.");

            if (!nodes.ContainsKey(parentId))
                throw new InvalidOperationException($"Component '{node.ComponentId}' parent '{parentId}' was not found.");
        }

        for (var i = 0; i < node.Slots.Length; i++)
        {
            UIComponentSlot slot = node.Slots[i];

            if (!nodes.ContainsKey(slot.RootComponentId))
                throw new InvalidOperationException($"Slot root component '{slot.RootComponentId}' was not found for component '{node.ComponentId}'.");
        }

        for (var i = 0; i < node.Children.Length; i++)
        {
            UIComponentId childId = node.Children[i];

            if (childId.IsEmpty)
                throw new InvalidOperationException($"Component '{node.ComponentId}' has empty child id.");

            if (!nodes.ContainsKey(childId))
                throw new InvalidOperationException($"Component '{node.ComponentId}' child '{childId}' was not found.");
        }
    }
}
