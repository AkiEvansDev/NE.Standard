using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestMessageItem(string id, string title) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Title { get; set; } = title;

    [RecursiveMember]
    public partial DateOnly? Due { get; set; }
}

/// <summary>A message of a grouped feed: a day as its group, a kind picking its row's variant, a menu of its own.</summary>
internal sealed partial class UITestFeedItem(string id, string? group) : RecursiveObservable, IBindableGroup
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string? Group { get; set; } = group;

    [RecursiveMember]
    public partial string Kind { get; set; } = "a";

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Menu { get; } = [];
}

/// <summary>A windowed source over a list a test fills, which reports the group of the item before each window it answers.</summary>
internal sealed class UITestFeedSource : UIItemSourceBase<UITestFeedItem>
{
    public List<UITestFeedItem> All { get; } = [];

    /// <summary>Whether the source says what lies before a window; a source that does not leaves the group before it unknown.</summary>
    internal bool ReportsGroupBefore { get; set; } = true;

    internal int WindowLimit { get; set; } = 200;

    /// <inheritdoc />
    protected override int MaxWindowSize => WindowLimit;

    protected override Task<UIItemWindow<UITestFeedItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Start => 0,
            UIItemAnchorKind.End => Math.Max(0, All.Count - request.Count),
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            UIItemAnchorKind.Before => Math.Max(0, IndexOf(request.Anchor.Key!) - request.Count),
            UIItemAnchorKind.After => IndexOf(request.Anchor.Key!) + 1,
            _ => throw new InvalidOperationException()
        };

        var end = request.Anchor.Kind == UIItemAnchorKind.Before ? IndexOf(request.Anchor.Key!) : Math.Min(All.Count, start + request.Count);
        UITestFeedItem[] items = [.. All.Skip(start).Take(end - start)];

        return Task.FromResult(new UIItemWindow<UITestFeedItem>(items)
        {
            Offset = start,
            TotalCount = All.Count,
            HasMoreBefore = start > 0,
            HasMoreAfter = end < All.Count,
            GroupBefore = ReportsGroupBefore && start > 0 ? All[start - 1].Group : null
        });
    }

    /// <summary>A message that just arrived, at the end of the window.</summary>
    public void Arrive(UITestFeedItem item)
    {
        All.Add(item);
        Append(item);
    }

    private int IndexOf(string key)
        => All.FindIndex(item => string.Equals(item.Id, key, StringComparison.Ordinal));
}

/// <summary>A windowed source over a fixed list, with a switch for refusing writes.</summary>
internal sealed class UITestMessageItemSource : UIItemSourceBase<UITestMessageItem>
{
    private readonly List<UITestMessageItem> _all =
        [.. Enumerable.Range(1, 40).Select(static i => new UITestMessageItem($"m{i}", $"Message {i}"))];

    internal bool RefuseWrites { get; set; }

    /// <summary>The window cap, small enough that an extending read trims inside a forty-item source.</summary>
    internal int WindowLimit { get; set; } = 200;

    /// <inheritdoc />
    protected override int MaxWindowSize => WindowLimit;

    public int Requests { get; private set; }

    public UIItemWindowRequest? LastRequest { get; private set; }

    /// <summary>Awaited by every read once it is counted, so a test can hold a read open.</summary>
    internal Func<Task>? BeforeRead { get; set; }

    /// <summary>Awaited by every write before it applies, so a test can run a source's own code there.</summary>
    internal Func<Task>? BeforeWrite { get; set; }

    /// <summary>The value the last write handed the source, as the runtime read it.</summary>
    public object? LastWrittenValue { get; private set; }

    public int Writes { get; private set; }

    protected override async Task<UIItemWindow<UITestMessageItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        Requests++;
        LastRequest = request;

        if (BeforeRead is { } beforeRead)
            await beforeRead().ConfigureAwait(false);

        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Start => 0,
            UIItemAnchorKind.End => Math.Max(0, _all.Count - request.Count),
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            UIItemAnchorKind.Before => Math.Max(0, IndexOf(request.Anchor.Key!) - request.Count),
            UIItemAnchorKind.After => IndexOf(request.Anchor.Key!) + 1,
            _ => throw new InvalidOperationException()
        };

        UITestMessageItem[] items = [.. _all.Skip(start).Take(request.Count)];

        return new UIItemWindow<UITestMessageItem>(items)
        {
            Offset = start,
            TotalCount = _all.Count,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + items.Length < _all.Count
        };
    }

    protected override async Task<bool> TryWriteAsync(UITestMessageItem item, string itemProperty, object? value, CancellationToken cancellationToken)
    {
        if (BeforeWrite is { } beforeWrite)
            await beforeWrite().ConfigureAwait(false);

        Writes++;
        LastWrittenValue = value;

        if (string.Equals(itemProperty, nameof(UITestMessageItem.Due), StringComparison.Ordinal))
            return true;

        if (RefuseWrites || !string.Equals(itemProperty, nameof(UITestMessageItem.Title), StringComparison.Ordinal))
            return false;

        item.Title = value as string ?? "";

        return true;
    }

    private int IndexOf(string key)
        => _all.FindIndex(item => string.Equals(item.Id, key, StringComparison.Ordinal));
}
