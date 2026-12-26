using System;
using System.Collections.Generic;
using System.Diagnostics;
using NE.Standard.UI.Primitives.Recursive;

namespace NE.Standard.UI.Abstractions.Recursive;

/// <summary>
/// Represents a change reported by a recursively observed object graph.
/// </summary>
[DebuggerDisplay("{Kind}({Path}, Index = {Index}, Count = {Count}, OldIndex = {OldIndex})")]
public sealed class RecursiveChange
{
    private sealed class PrefixNode
    {
        private readonly RecursivePath? _path;
        private readonly PathSegment _segment;

        public PrefixNode(RecursivePath path, PrefixNode? next)
        {
            _path = path;
            Next = next;
            Count = path.Count;
            TotalCount = path.Count + (next?.TotalCount ?? 0);
        }

        public PrefixNode(PathSegment segment, PrefixNode? next)
        {
            _segment = segment;
            Next = next;
            Count = 1;
            TotalCount = 1 + (next?.TotalCount ?? 0);
        }

        public PrefixNode? Next { get; }
        public int Count { get; }
        public int TotalCount { get; }

        public PathSegment SegmentAt(int index)
            => _path is not null ? _path[index] : _segment;

        public void CopyTo(PathSegment[] destination, int index)
        {
            if (_path is not null)
            {
                for (var i = 0; i < _path.Count; i++)
                    destination[index + i] = _path[i];

                return;
            }

            destination[index] = _segment;
        }
    }

    private static readonly string[] EmptyItemIds = [];
    private static readonly object[] EmptyItems = [];

    private readonly RecursivePath _localPath;
    private readonly PrefixNode? _prefix;

    private readonly string[] _itemIds;
    private readonly string[] _oldItemIds;

    /// <summary>
    /// Creates a change of the given kind for the given path.
    /// </summary>
    public RecursiveChange(RecursiveChangeKind kind, RecursivePath path, int index = -1, int count = 0, int oldIndex = -1)
        : this(kind, path, index, count, oldIndex, EmptyItemIds, EmptyItemIds)
    { }

    /// <summary>Validates a change a caller described and takes a copy of its item ids, which the caller may go on changing.</summary>
    private RecursiveChange(RecursiveChangeKind kind, RecursivePath path, int index, int count, int oldIndex, string[] itemIds, string[] oldItemIds, bool trimmed = false, object[]? items = null)
        : this(kind, path, null, index, count, oldIndex, Copy(itemIds), Copy(oldItemIds), trimmed, items ?? EmptyItems)
    {
        ArgumentNullException.ThrowIfNull(path);

        Validate(kind, index, count, oldIndex, _itemIds, _oldItemIds);
    }

    /// <summary>Builds a change from parts already validated and owned, as a prepend does: it re-checks and re-copies nothing per hop.</summary>
    private RecursiveChange(RecursiveChangeKind kind, RecursivePath localPath, PrefixNode? prefix, int index, int count, int oldIndex, string[] itemIds, string[] oldItemIds, bool trimmed, object[] items)
    {
        Kind = kind;
        Trimmed = trimmed;

        _localPath = localPath;
        _prefix = prefix;

        Index = index;
        Count = count;
        OldIndex = oldIndex;

        _itemIds = itemIds;
        _oldItemIds = oldItemIds;
        Items = items;
    }

    private static string[] Copy(string[] itemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        return itemIds.Length == 0 ? EmptyItemIds : [.. itemIds];
    }

    private static void Validate(RecursiveChangeKind kind, int index, int count, int oldIndex, string[] itemIds, string[] oldItemIds)
    {
        switch (kind)
        {
            case RecursiveChangeKind.Set:
            case RecursiveChangeKind.Reset:
                if (index != -1 || count != 0 || oldIndex != -1)
                    throw new ArgumentException("Set and Reset changes must not specify collection indices or counts.");

                if (itemIds.Length != 0 || oldItemIds.Length != 0)
                    throw new ArgumentException("Set and Reset changes must not specify collection item ids.");

                break;

            case RecursiveChangeKind.Add:
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

                if (oldIndex != -1)
                    throw new ArgumentException("Add change must not specify oldIndex.");

                ValidateItemIds(count, itemIds, nameof(itemIds));
                ValidateNoItemIds(oldItemIds, nameof(oldItemIds), "Add change must not specify old item ids.");
                break;

            case RecursiveChangeKind.Remove:
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

                if (oldIndex != -1)
                    throw new ArgumentException("Remove change must not specify oldIndex.");

                ValidateNoItemIds(itemIds, nameof(itemIds), "Remove change must not specify new item ids.");
                ValidateItemIds(count, oldItemIds, nameof(oldItemIds));
                break;

            case RecursiveChangeKind.Replace:
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

                if (oldIndex != -1 && oldIndex != index)
                    throw new ArgumentException("Replace change must use oldIndex equal to index or -1.");

                ValidateItemIds(count, itemIds, nameof(itemIds));
                ValidateItemIds(count, oldItemIds, nameof(oldItemIds));
                break;

            case RecursiveChangeKind.Move:
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfNegative(oldIndex);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

                ValidateItemIds(count, itemIds, nameof(itemIds));
                ValidateNoItemIds(oldItemIds, nameof(oldItemIds), "Move change must not specify old item ids.");
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static void ValidateItemIds(int count, string[] itemIds, string parameterName)
    {
        if (itemIds.Length == 0)
            return;

        if (itemIds.Length != count)
            throw new ArgumentException("Collection item id count must match the changed item count.", parameterName);

        for (var i = 0; i < itemIds.Length; i++)
            ArgumentException.ThrowIfNullOrWhiteSpace(itemIds[i]);
    }

    private static void ValidateNoItemIds(string[] itemIds, string parameterName, string message)
    {
        if (itemIds.Length != 0)
            throw new ArgumentException(message, parameterName);
    }

    /// <summary>
    /// Gets the change kind.
    /// </summary>
    public RecursiveChangeKind Kind { get; }

    /// <summary>
    /// Gets the changed path.
    /// </summary>
    public RecursivePath Path => field ??= MaterializePath();

    /// <summary>
    /// Gets whether a remove only took the items out of what the collection holds — a window's far side trimmed — while they still
    /// exist where it reads them from (<see cref="Trim"/>).
    /// </summary>
    public bool Trimmed { get; }

    /// <summary>
    /// Gets the collection index affected by the change, or -1 when not applicable.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Gets the number of collection items affected by the change.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// Gets the previous collection index for move or replace changes, or -1 when not applicable.
    /// </summary>
    public int OldIndex { get; }

    /// <summary>
    /// Gets new item ids associated with the change, when available.
    /// </summary>
    public IReadOnlyList<string> ItemIds => _itemIds;

    /// <summary>
    /// Gets old item ids associated with the change, when available.
    /// </summary>
    public IReadOnlyList<string> OldItemIds => _oldItemIds;

    /// <summary>
    /// Gets whether the change includes new item ids.
    /// </summary>
    public bool HasItemIds => _itemIds.Length > 0;

    /// <summary>
    /// Gets whether the change includes old item ids.
    /// </summary>
    public bool HasOldItemIds => _oldItemIds.Length > 0;

    /// <summary>
    /// Items captured at the moment the collection mutated, so later removals or shifts in the same flush batch cannot hide or swap them.
    /// </summary>
    internal object[] Items { get; }

    /// <summary>
    /// Creates a change reporting that the value at the given path was set.
    /// </summary>
    public static RecursiveChange Set(RecursivePath path)
        => new(RecursiveChangeKind.Set, path);

    /// <summary>
    /// Creates a change reporting that items were added to a collection at the given path.
    /// </summary>
    public static RecursiveChange Add(RecursivePath path, int index, int count, string[] itemIds)
        => new(RecursiveChangeKind.Add, path, index, count, oldIndex: -1, itemIds, oldItemIds: EmptyItemIds);

    internal static RecursiveChange AddWithItems(RecursivePath path, int index, int count, string[] itemIds, object[] items)
        => new(RecursiveChangeKind.Add, path, index, count, oldIndex: -1, itemIds, oldItemIds: EmptyItemIds, items: items);

    /// <summary>
    /// Creates a change reporting that items were removed from a collection at the given path.
    /// </summary>
    public static RecursiveChange Remove(RecursivePath path, int index, int count, string[] oldItemIds)
        => new(RecursiveChangeKind.Remove, path, index, count, oldIndex: -1, itemIds: EmptyItemIds, oldItemIds);

    /// <summary>
    /// Creates a remove that only took items out of the collection, which still exist where it reads them from: a window's far side
    /// trimmed (<see cref="Trimmed"/>).
    /// </summary>
    public static RecursiveChange Trim(RecursivePath path, int index, int count, string[] oldItemIds)
        => new(RecursiveChangeKind.Remove, path, index, count, oldIndex: -1, itemIds: EmptyItemIds, oldItemIds, trimmed: true);

    /// <summary>
    /// Creates a change reporting that items were replaced in a collection at the given path.
    /// </summary>
    public static RecursiveChange Replace(RecursivePath path, int index, int count, string[] oldItemIds, string[] itemIds)
        => new(RecursiveChangeKind.Replace, path, index, count, oldIndex: index, itemIds, oldItemIds);

    internal static RecursiveChange ReplaceWithItems(RecursivePath path, int index, int count, string[] oldItemIds, string[] itemIds, object[] items)
        => new(RecursiveChangeKind.Replace, path, index, count, oldIndex: index, itemIds, oldItemIds, items: items);

    /// <summary>
    /// Creates a change reporting that an item was moved within a collection at the given path.
    /// </summary>
    public static RecursiveChange Move(RecursivePath path, int oldIndex, int newIndex, int count, string[] itemIds)
        => new(RecursiveChangeKind.Move, path, index: newIndex, count, oldIndex, itemIds, oldItemIds: EmptyItemIds);

    /// <summary>
    /// Creates a change reporting that the collection at the given path was reset.
    /// </summary>
    public static RecursiveChange Reset(RecursivePath path)
        => new(RecursiveChangeKind.Reset, path);

    /// <summary>
    /// Returns a change with the specified path prefix prepended.
    /// </summary>
    public RecursiveChange Prepend(RecursivePath prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        return prefix.Count == 0
            ? this
            : new RecursiveChange(Kind, _localPath, new PrefixNode(prefix, _prefix), Index, Count, OldIndex, _itemIds, _oldItemIds, Trimmed, Items);
    }

    /// <summary>
    /// Returns a change with the specified path segment prepended.
    /// </summary>
    public RecursiveChange Prepend(PathSegment segment)
        => new(Kind, _localPath, new PrefixNode(segment, _prefix), Index, Count, OldIndex, _itemIds, _oldItemIds, Trimmed, Items);

    internal RecursiveChange PrependProperty(PathSegment segment, RecursivePath singleSegmentPath)
        => _prefix is null && _localPath.Count == 0
            ? new RecursiveChange(Kind, singleSegmentPath, prefix: null, Index, Count, OldIndex, _itemIds, _oldItemIds, Trimmed, Items)
            : Prepend(segment);

    internal bool IsTopCollectionOrRowChange(PathSegment collectionSegment)
    {
        var totalCount = (_prefix?.TotalCount ?? 0) + _localPath.Count;

        if (totalCount == 0 || !FirstSegment.Equals(collectionSegment))
            return false;

        if (totalCount == 1)
            return Kind != RecursiveChangeKind.Set;

        return SecondSegment.Kind is PathSegmentKind.Key or PathSegmentKind.Index;
    }

    private PathSegment FirstSegment
        => _prefix is not null ? _prefix.SegmentAt(0) : _localPath[0];

    private PathSegment SecondSegment
        => _prefix is null
            ? _localPath[1]
            : _prefix.Count >= 2
                ? _prefix.SegmentAt(1)
                : _prefix.Next is { } next
                    ? next.SegmentAt(0)
                    : _localPath[0];

    private RecursivePath MaterializePath()
    {
        if (_prefix is null)
            return _localPath;

        var prefixSegmentCount = 0;

        for (PrefixNode? current = _prefix; current is not null; current = current.Next)
            prefixSegmentCount += current.Count;

        PathSegment[] segments = new PathSegment[prefixSegmentCount + _localPath.Count];

        var writeIndex = 0;

        for (PrefixNode? current = _prefix; current is not null; current = current.Next)
        {
            current.CopyTo(segments, writeIndex);
            writeIndex += current.Count;
        }

        for (var i = 0; i < _localPath.Count; i++)
            segments[writeIndex++] = _localPath[i];

        return new RecursivePath(segments, ownsArray: true);
    }
}
