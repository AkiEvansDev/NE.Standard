using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Mechanisms;

internal sealed partial class DemoRowItem(int index) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = FormatId(index);

    [RecursiveMember]
    public partial string Title { get; set; } = FormatTitle(index);

    [RecursiveMember]
    public partial string Detail { get; set; } = FormatDetail(index);

    public static string FormatId(int index)
        => string.Create(CultureInfo.InvariantCulture, $"row-{index}");

    // Static: the source matches a query against rows it has not built, so nothing is allocated per row.
    public static string FormatTitle(int index)
        => string.Create(CultureInfo.InvariantCulture, $"Row {index:N0}");

    public static string FormatDetail(int index)
        => string.Create(CultureInfo.InvariantCulture, $"generated · index {index}");

    public static int ParseIndex(string id)
        => int.TryParse(id.AsSpan("row-".Length), CultureInfo.InvariantCulture, out var index) ? index : 0;
}

/// <summary>
/// A hundred thousand rows of which only the window is ever realized; the source reports the total.
/// </summary>
internal sealed class DemoRowsSource : UIItemSourceBase<DemoRowItem>
{
    public const int TotalRows = 100_000;

    /// <summary>The last query's matches: a scroll through a filtered list asks for window after window of the same query.</summary>
    private MatchedRows? _matched;

    /// <summary>Told where each window read starts: the paged table writes its page into the address from it.</summary>
    internal Func<int, Task>? WindowRead { get; set; }

    /// <summary>How late a read past the first window answers, as a database would: what the list's skeleton rows stand in for.</summary>
    public TimeSpan Latency { get; init; }

    protected override async Task<UIItemWindow<DemoRowItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        // The first window is the render's own, and is read at once.
        if (Latency > TimeSpan.Zero && request.Anchor.Kind != UIItemAnchorKind.Start)
            await Task.Delay(Latency, cancellationToken).ConfigureAwait(false);

        // The rows the query leaves, or null for the whole hundred thousand, which is never materialized.
        var matches = Match(request.Query);
        var total = matches?.Length ?? TotalRows;

        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Start => 0,
            UIItemAnchorKind.End => total - request.Count,
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            UIItemAnchorKind.Before => PositionOf(matches, request.Anchor.Key!) - request.Count,
            UIItemAnchorKind.After => PositionOf(matches, request.Anchor.Key!) + 1,
            _ => 0
        };

        start = Math.Clamp(start, 0, Math.Max(0, total - 1));

        var count = Math.Max(0, Math.Min(request.Count, total - start));

        DemoRowItem[] items = matches is null
            ? [.. Enumerable.Range(start, count).Select(static index => new DemoRowItem(index))]
            : [.. matches.Skip(start).Take(count).Select(static index => new DemoRowItem(index))];

        if (WindowRead is { } read)
            await read(start).ConfigureAwait(false);

        return new UIItemWindow<DemoRowItem>(items)
        {
            Offset = start,
            TotalCount = total,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + count < total
        };
    }

    /// <summary>
    /// Applies the query the host's rules resolved to, which the client could not since it holds only a window; the matches are
    /// kept until the query changes.
    /// </summary>
    /// <remarks>A scan, because these rows are generated; a source over a database would translate the terms instead.</remarks>
    private int[]? Match(UIItemsQuery query)
    {
        if (query.Filters.Length == 0)
            return null;

        var key = KeyOf(query);

        // One reference read: two window reads racing each other see either the old matches or the new, never half of each.
        if (_matched is { } matched && matched.Key == key)
            return matched.Rows;

        List<int> matches = [];

        for (var index = 0; index < TotalRows; index++)
        {
            if (Matches(index, query))
                matches.Add(index);
        }

        _matched = new MatchedRows(key, [.. matches]);

        return _matched.Rows;
    }

    /// <summary>What the scan reads of a query: each term's property and value.</summary>
    private static string KeyOf(UIItemsQuery query)
    {
        var parts = new string[query.Filters.Length];

        for (var i = 0; i < parts.Length; i++)
            parts[i] = $"{query.Filters[i].ItemProperty}\u001f{Convert.ToString(query.Filters[i].Value, CultureInfo.InvariantCulture)}";

        return string.Join('\u001e', parts);
    }

    private static bool Matches(int index, UIItemsQuery query)
    {
        for (var i = 0; i < query.Filters.Length; i++)
        {
            UIItemFilterTerm term = query.Filters[i];

            var value = string.Equals(term.ItemProperty, nameof(DemoRowItem.Detail), StringComparison.Ordinal)
                ? DemoRowItem.FormatDetail(index)
                : DemoRowItem.FormatTitle(index);

            if (!value.Contains(Convert.ToString(term.Value, CultureInfo.InvariantCulture) ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    /// <summary>Where a row stands in the list the reader sees; the matches are in order, and a row the filter left out stands where it would be.</summary>
    private static int PositionOf(int[]? matches, string key)
    {
        var index = DemoRowItem.ParseIndex(key);

        if (matches is null)
            return index;

        var position = Array.BinarySearch(matches, index);

        return position >= 0 ? position : ~position;
    }

    private sealed record MatchedRows(string Key, int[] Rows);
}

/// <summary>
/// A checklist of a task: its lines and its comments, and what is being typed under each, which the row's fields write through the
/// source.
/// </summary>
internal sealed partial class DemoChecklist : TextItem
{
    [RecursiveMember]
    public partial string? Draft { get; set; }

    [RecursiveMember]
    public partial string? CommentDraft { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Lines { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Comments { get; } = [];
}

/// <summary>
/// The tasks' checklists, read as one window: a field in a row writes its draft back through <see cref="TryWriteAsync"/>, as a
/// source over a store would, and the row's Enter finds it there.
/// </summary>
internal sealed class DemoChecklistSource : UIItemSourceBase<DemoChecklist>
{
    private readonly List<DemoChecklist> _checklists =
    [
        Create("move", "Move the billing database", "Freeze writes", "Copy the snapshot"),
        Create("onboard", "Onboard the new on-call engineer", "Pager access"),
        Create("review", "Quarterly access review")
    ];

    private int _lines;
    private int _comments;

    private static DemoChecklist Create(string id, string title, params string[] lines)
    {
        DemoChecklist checklist = new() { Id = id, Title = title, IsContent = true };

        for (var i = 0; i < lines.Length; i++)
            checklist.Lines.Add(new TextItem { Id = string.Create(CultureInfo.InvariantCulture, $"{id}-{i}"), Title = lines[i], IsContent = true });

        return checklist;
    }

    /// <summary>Adds the checklist's draft as its last line and empties the draft; the line added, or null for an empty draft.</summary>
    public string? AddLine(string id)
    {
        DemoChecklist? checklist = Find(id);
        var line = checklist?.Draft?.Trim();

        if (checklist is null || string.IsNullOrEmpty(line))
            return null;

        _lines++;
        checklist.Lines.Add(new TextItem { Id = string.Create(CultureInfo.InvariantCulture, $"{id}-added-{_lines}"), Title = line, IsContent = true });
        checklist.Draft = null;

        return line;
    }

    /// <summary>Adds the checklist's comment draft, every line of it, and empties the draft; the comment, or null for an empty draft.</summary>
    public string? AddComment(string id)
    {
        DemoChecklist? checklist = Find(id);
        var comment = checklist?.CommentDraft?.Trim();

        if (checklist is null || string.IsNullOrEmpty(comment))
            return null;

        _comments++;
        checklist.Comments.Add(new TextItem { Id = string.Create(CultureInfo.InvariantCulture, $"{id}-comment-{_comments}"), Title = comment, IsContent = true });
        checklist.CommentDraft = null;

        return comment;
    }

    protected override Task<UIItemWindow<DemoChecklist>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
        => Task.FromResult(new UIItemWindow<DemoChecklist>([.. _checklists]) { Offset = 0, TotalCount = _checklists.Count });

    /// <summary>The row's fields write their drafts; nothing else of a checklist is written from the page.</summary>
    protected override Task<bool> TryWriteAsync(DemoChecklist item, string itemProperty, object? value, CancellationToken cancellationToken)
    {
        switch (itemProperty)
        {
            case nameof(DemoChecklist.Draft):
                item.Draft = value as string;
                return Task.FromResult(true);
            case nameof(DemoChecklist.CommentDraft):
                item.CommentDraft = value as string;
                return Task.FromResult(true);
            default:
                return Task.FromResult(false);
        }
    }
}

/// <summary>
/// Sources too large to send whole, read a window at a time — a list's and a table's —, a collection held whole and drawn in part,
/// a table that pages, its page in the address, and a window of checklists whose rows write their drafts back through the source.
/// </summary>
/// <summary>
/// A row in the server-aggregated ledger window: an invoice code, region, and formatted euro total.
/// </summary>
internal sealed partial class DemoLedgerRow : RecursiveObservable, IBindableItem
{
    public DemoLedgerRow(int index)
    {
        Id = $"inv-{index}";
        Code = $"INV-{202600 + index}";
        Region = (index % 4) switch
        {
            0 => "eu-west",
            1 => "eu-north",
            2 => "us-east",
            _ => "ap-south"
        };
        AmountEuros = 40 + (index * 37 % 920);
        AmountFormatted = $"{AmountEuros} €";
    }

    [RecursiveMember]
    public partial string Id { get; set; }

    [RecursiveMember]
    public partial string Code { get; set; }

    [RecursiveMember]
    public partial string Region { get; set; }

    [RecursiveMember]
    public partial int AmountEuros { get; set; }

    [RecursiveMember]
    public partial string AmountFormatted { get; set; }
}

/// <summary>
/// A server source demonstrating <see cref="UIItemWindow{TItem}.Aggregates"/> and <see cref="UIItemsQuery.Sorts"/> over 4,000 invoices.
/// </summary>
internal sealed partial class DemoLedgerSource : UIItemSourceBase<DemoLedgerRow>
{
    public const int TotalInvoices = 4_000;

    [RecursiveMember]
    public partial UIPhrase? Summary { get; set; } = UIPhrase.Of("demo.mechanisms.lists.aggregates.summary", ("matched", TotalInvoices), ("sum", "0"), ("avg", "0"));

    protected override Task<UIItemWindow<DemoLedgerRow>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        List<DemoLedgerRow> all = [];
        for (var i = 0; i < TotalInvoices; i++)
        {
            DemoLedgerRow row = new(i);
            if (MatchesQuery(row, request.Query))
                all.Add(row);
        }

        if (request.Query.Sorts.Length > 0)
        {
            UIItemSortTerm sort = request.Query.Sorts[0];
            all.Sort((left, right) =>
            {
                var cmp = string.Equals(sort.ItemProperty, nameof(DemoLedgerRow.AmountEuros), StringComparison.Ordinal)
                    ? left.AmountEuros.CompareTo(right.AmountEuros)
                    : string.Compare(left.Code, right.Code, StringComparison.Ordinal);
                return sort.Direction == UIItemsSortDirection.Descending ? -cmp : cmp;
            });
        }

        long sum = 0;
        for (var i = 0; i < all.Count; i++)
            sum += all[i].AmountEuros;

        var avg = all.Count == 0 ? 0 : (int)(sum / all.Count);
        var sumText = sum.ToString("#,0", CultureInfo.InvariantCulture);
        var avgText = avg.ToString("#,0", CultureInfo.InvariantCulture);

        Summary = UIPhrase.Of("demo.mechanisms.lists.aggregates.summary", ("matched", all.Count), ("sum", sumText), ("avg", avgText));

        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Start => 0,
            UIItemAnchorKind.End => Math.Max(0, all.Count - request.Count),
            UIItemAnchorKind.Offset => request.Anchor.Offset,
            UIItemAnchorKind.Before => FindIndex(all, request.Anchor.Key!) - request.Count,
            UIItemAnchorKind.After => FindIndex(all, request.Anchor.Key!) + 1,
            _ => 0
        };

        start = Math.Clamp(start, 0, Math.Max(0, all.Count - 1));
        var take = Math.Max(0, Math.Min(request.Count, all.Count - start));
        DemoLedgerRow[] slice = [.. all.Skip(start).Take(take)];

        return Task.FromResult(new UIItemWindow<DemoLedgerRow>(slice)
        {
            Offset = start,
            TotalCount = all.Count,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + take < all.Count,
            Aggregates = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["matched"] = all.Count,
                ["sum"] = sum,
                ["average"] = avg
            }
        });
    }

    private static bool MatchesQuery(DemoLedgerRow row, UIItemsQuery query)
    {
        for (var i = 0; i < query.Filters.Length; i++)
        {
            var term = Convert.ToString(query.Filters[i].Value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (term.Length > 0 && !row.Region.Contains(term, StringComparison.OrdinalIgnoreCase) && !row.Code.Contains(term, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static int FindIndex(List<DemoLedgerRow> rows, string key)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            if (string.Equals(rows[i].Id, key, StringComparison.Ordinal))
                return i;
        }

        return 0;
    }
}

/// <summary>
/// A live feed backed by <see cref="UIItemSourceBase{TItem}"/> mutation helpers: <c>Prepend</c>, <c>Append</c>, <c>Replace</c>,
/// <c>Remove</c> and <c>Invalidate</c>.
/// </summary>
internal sealed class DemoLiveFeedSource : UIItemSourceBase<DemoRowItem>
{
    private readonly List<DemoRowItem> _backing = [.. Enumerable.Range(1, 24).Select(static i => new DemoRowItem(i))];
    private int _nextSequence = 100;
    private int _edits;

    protected override Task<UIItemWindow<DemoRowItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var start = request.Anchor.Kind == UIItemAnchorKind.Offset ? Math.Clamp(request.Anchor.Offset, 0, Math.Max(0, _backing.Count - 1)) : 0;
        var count = Math.Max(0, Math.Min(request.Count, _backing.Count - start));
        DemoRowItem[] items = [.. _backing.Skip(start).Take(count)];

        return Task.FromResult(new UIItemWindow<DemoRowItem>(items)
        {
            Offset = start,
            TotalCount = _backing.Count,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + count < _backing.Count
        });
    }

    public string PrependNext()
    {
        DemoRowItem item = new(++_nextSequence);
        _backing.Insert(0, item);
        Prepend(item);
        return item.Title;
    }

    public string AppendNext()
    {
        DemoRowItem item = new(++_nextSequence);
        _backing.Add(item);
        Append(item);
        return item.Title;
    }

    public string? ReplaceTop()
    {
        if (Items.Count == 0)
            return null;

        DemoRowItem current = Items[0];
        _edits++;
        DemoRowItem updated = new(DemoRowItem.ParseIndex(current.Id))
        {
            Detail = $"Updated in place (#{_edits})"
        };

        var idx = _backing.FindIndex(x => string.Equals(x.Id, current.Id, StringComparison.Ordinal));
        if (idx >= 0)
            _backing[idx] = updated;

        _ = Replace(updated);
        return updated.Title;
    }

    public string? RemoveTop()
    {
        if (Items.Count == 0)
            return null;

        var id = Items[0].Id;
        var title = Items[0].Title;
        var idx = _backing.FindIndex(x => string.Equals(x.Id, id, StringComparison.Ordinal));
        if (idx >= 0)
        {
            _backing.RemoveAt(idx);
            _ = Remove(id, idx);
        }

        return title;
    }

    public void ReloadFromBacking()
        => Invalidate();
}

/// <summary>
/// A cursor-only stream (<c>Offset = null</c>, <c>TotalCount = null</c>) that walks forward and backward purely by item key cursors.
/// </summary>
internal sealed class DemoCursorSource : UIItemSourceBase<DemoRowItem>
{
    private const int StreamCap = 600;

    protected override Task<UIItemWindow<DemoRowItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.After => DemoRowItem.ParseIndex(request.Anchor.Key!) + 1,
            UIItemAnchorKind.Before => Math.Max(0, DemoRowItem.ParseIndex(request.Anchor.Key!) - request.Count),
            UIItemAnchorKind.End => StreamCap - request.Count,
            _ => 0
        };

        start = Math.Clamp(start, 0, StreamCap - 1);
        var count = Math.Max(0, Math.Min(request.Count, StreamCap - start));
        DemoRowItem[] items = [.. Enumerable.Range(start, count).Select(static i => new DemoRowItem(i))];

        return Task.FromResult(new UIItemWindow<DemoRowItem>(items)
        {
            Offset = null,
            TotalCount = null,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + count < StreamCap
        });
    }
}

internal sealed partial class ListsController() : DemoController
{
    /// <summary>The paged table's page size, which the address counts its pages in.</summary>
    public const int PageSize = 20;

    [RecursiveMember]
    public partial DemoGroupContext LocalGroup { get; set; } = new();

    [RecursiveMember]
    public partial DemoGroupContext RowsGroup { get; set; } = new();

    [RecursiveMember]
    public partial DemoGroupContext ChecklistGroup { get; set; } = new();

    [RecursiveMember]
    public partial DemoGroupContext PagedGroup { get; set; } = new();

    [RecursiveMember(false)]
    public DemoRowsSource Rows { get; } = new() { Latency = TimeSpan.FromMilliseconds(400) };

    /// <summary>
    /// What the filter box holds; on the controller because a windowed host's rules are resolved server-side.
    /// </summary>
    [RecursiveMember]
    public partial string RowsFilter { get; set; } = string.Empty;

    /// <summary>The filtered list's own hundred thousand: a source feeds one host, whose window it holds.</summary>
    [RecursiveMember(false)]
    public DemoRowsSource FilteredRows { get; } = new();

    /// <summary>The table's own hundred thousand.</summary>
    [RecursiveMember(false)]
    public DemoRowsSource TableRows { get; } = new();

    /// <summary>
    /// An ordinary bound collection held whole by both sides: two thousand rows costing the layout of thirty. Two lists show it.
    /// </summary>
    [RecursiveMember(false)]
    public RecursiveCollection<DemoRowItem> LocalRows { get; } = [.. Enumerable.Range(0, 2_000).Select(static index => new DemoRowItem(index))];

    [RecursiveMember(false)]
    public DemoChecklistSource Checklists { get; } = new();

    /// <summary>The paged table's own hundred thousand.</summary>
    [RecursiveMember(false)]
    public DemoRowsSource PagedRows { get; } = new();

    [RecursiveMember]
    public partial DemoGroupContext MutationsGroup { get; set; } = new();

    [RecursiveMember(false)]
    public DemoLiveFeedSource LiveFeed { get; } = new();

    [RecursiveMember]
    public partial string LedgerFilter { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string LedgerSort { get; set; } = "amount-desc";

    [RecursiveMember(false)]
    public DemoLedgerSource LedgerRows { get; } = new();

    [RecursiveMember(false)]
    public DemoCursorSource CursorRows { get; } = new();

    /// <summary>
    /// Reads the first window here rather than leaving it to the client, so the page paints with rows in it.
    /// </summary>
    protected override async Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        await Rows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 50), cancellationToken).ConfigureAwait(false);
        await LiveFeed.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 20), cancellationToken).ConfigureAwait(false);
        await LedgerRows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 20), cancellationToken).ConfigureAwait(false);
        await CursorRows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 30), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The page the address names, read before the page draws — on arrival, on a reload, from a copied link; a page past the end reads
    /// as the last. From then on each page the source reads is written back into the address, in place.
    /// </summary>
    protected override async Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(navigation);

        var page = navigation.TryGetParameter("page", out int named) && named > 1 ? Math.Min(named, DemoRowsSource.TotalRows / PageSize) : 1;

        PagedRows.WindowRead = null;
        await PagedRows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At((page - 1) * PageSize), PageSize), cancellationToken).ConfigureAwait(false);
        PagedRows.WindowRead = WritePageAsync;
    }

    /// <summary>The page into the address, the first as the bare route; outside a command, so through the context's own channel.</summary>
    private Task WritePageAsync(int offset)
    {
        var page = (offset / PageSize) + 1;

        PagedGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.page", ("page", page)));

        return Context.SendEffectsAsync([new ReplaceAddressEffect(page == 1 ? null : new Dictionary<string, object?>(StringComparer.Ordinal) { ["page"] = page })]);
    }

    [UICommand]
    public async Task JumpToMiddleAsync(CancellationToken cancellationToken)
    {
        await Rows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.At(50_000), 50), cancellationToken).ConfigureAwait(false);

        RowsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.jumped", ("offset", Rows.Offset), ("total", Rows.TotalCount)));
    }

    [UICommand]
    public async Task BackToStartAsync(CancellationToken cancellationToken)
    {
        await Rows.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 50), cancellationToken).ConfigureAwait(false);

        RowsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.start", ("offset", Rows.Offset)));
    }

    [UICommand]
    public void AddLocalRow()
    {
        LocalRows.Add(new DemoRowItem(LocalRows.Count));

        LocalGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.added", ("count", LocalRows.Count)));
    }

    [UICommand]
    public void AddChecklistLine(string id)
    {
        if (Checklists.AddLine(id) is string line)
            ChecklistGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.line", ("checklist", id), ("line", line)));
    }

    [UICommand]
    public void AddChecklistComment(string id)
    {
        if (Checklists.AddComment(id) is string comment)
            ChecklistGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.comment", ("checklist", id), ("count", comment.Length)));
    }

    [UICommand]
    public void PrependFeedRow()
        => MutationsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.prepend", ("row", LiveFeed.PrependNext())));

    [UICommand]
    public void AppendFeedRow()
        => MutationsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.append", ("row", LiveFeed.AppendNext())));

    [UICommand]
    public void ReplaceFeedTop()
    {
        if (LiveFeed.ReplaceTop() is string row)
            MutationsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.replace", ("row", row)));
    }

    [UICommand]
    public void RemoveFeedTop()
    {
        if (LiveFeed.RemoveTop() is string row)
            MutationsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.remove", ("row", row)));
    }

    [UICommand]
    public void InvalidateFeed()
    {
        LiveFeed.ReloadFromBacking();
        MutationsGroup.LogEvent(UIPhrase.Of("demo.mechanisms.lists.log.invalidate"));
    }
}
