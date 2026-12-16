using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Renderers.Layouts;

namespace NE.Standard.UI.Web.Renderers.Items;

/// <summary>
/// Renders a table as one grid: the header row and the rows' host are subgrids sharing tracks, while only the host scrolls. A row
/// is a composite of one slot per column.
/// </summary>
/// <remarks>
/// Open, with virtual writers, so a package's grid over <see cref="TableComponent{T}"/> renders through this one rather than a copy.
/// </remarks>
public class TableComponentRenderer : ItemsCollectionRendererBase
{
    /// <summary>The authored track list; a viewer's resized columns sit over it in the stylesheet's chain.</summary>
    public const string ColumnsVariable = "--ui-table-columns";

    /// <summary>The track list in force when columns start hidden or are sized on the client, read ahead of <see cref="ColumnsVariable"/>.</summary>
    public const string SizedColumnsVariable = "--ui-table-sized-columns";

    /// <summary>The prefix of the variables the columns engine writes on the root: where a pinned column after the first sticks, in pixels.</summary>
    public const string PinVariablePrefix = "--ui-table-pin-";

    /// <summary>The combined width of active pinned columns written onto <c>.ui-table__scroll</c> so the start horizontal fade begins past them.</summary>
    public const string PinEdgeVariable = "--ui-table-pin-edge";

    /// <summary>The width a start grip's track takes before the first column, which the stylesheet sets while one shows; a pinned cell stands past it.</summary>
    public const string GripLeadVariable = "--ui-table-grip-lead";

    /// <summary>What the host's viewport attribute says when the box around it scrolls for it.</summary>
    public const string ParentViewport = "parent";

    /// <summary>The box that holds the table proper — the tracks, the frame, the ground — and scrolls; the root holds it and the chrome around it.</summary>
    protected const string ScrollClassName = WebClassNames.TableScroll;

    protected const string HeaderClassName = WebClassNames.TableHeader;
    protected const string HeaderCellClassName = WebClassNames.TableHeaderCell;
    protected const string CaptionClassName = WebClassNames.TableCaption;
    protected const string CaptionIconClassName = "ui-table__caption-icon";
    protected const string ResizerClassName = WebClassNames.TableResizer;
    protected const string HostClassName = WebClassNames.TableHost;
    protected const string RowClassName = WebClassNames.TableRow;
    protected const string CellClassName = "ui-table__cell";
    protected const string SelectCellClassName = "ui-table__cell--select";
    protected const string PinnedModifier = "--pinned";
    protected const string PinnedEdgeModifier = "--pinned-edge";
    private const string PinnedClassName = WebClassNames.TablePinned;
    private const string FadeYClassName = "ui-table__fade-y";

    // The host's horizontal mode lands on the root as well, whose box is the scroller, and names the host's viewport.
    private static readonly WebDomOperation[] RootScrollXOperations =
    [
        HostScrollXOperation,
        WebDomOperation.Class("root", WebDomConverters.ScrollXClass),
        WebDomOperation.Attribute(WebAttributes.HostViewport, $"[{WebAttributes.ItemsHost}]", WebDomConverters.HostViewport)
    ];

    public override string ComponentTypeKey => TableComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.Table;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        // A table whose rows are chosen or pressed is a grid: the keyboard walks its header and rows, and a chosen row says so.
        var selectable = RenderSelectableRole(context, root);

        _ = root.Attribute("role", ActsAsGrid(context) ? "grid" : "table");
        RenderAccessibleName(context, root);
        var cellRole = CellRole(context);

        RenderFlags(context, root);
        RenderWideMode(context, root);
        RenderSelection(context, root);

        // While the checkboxes are there they are the only way to choose: a click on a row is its open or its detail's.
        if (HasSelectionColumn(context))
            _ = root.Attribute(WebAttributes.NoRowSelect);

        SelectionStyleRenderer.RenderSelectionStyle(context, root);

        IReadOnlyList<UITableColumn> columns = ResolveColumns(context);
        // Once per render: the same slots draw every server row and tell the client how to draw its own.
        WebRenderItemsCompositeMetadata composite = CreateComposite(columns, cellRole);

        // A row's marks drawn again above its pinned cells, and the grips that stick with them, read it off the root.
        if (HasPinnedColumn(columns))
            _ = root.Class(PinnedClassName);

        RenderTracks(root, columns);
        RenderHiddenColumns(root, columns);
        RenderTemplates(context, root);
        RegisterItemsTemplateMetadata(context, composite: composite, rowDecorator: DrawsRowGrip(context) ? RowGripDecorator : null, announcesSelection: selectable);
        RegisterItemsFilterSortMetadata(context);

        RenderOverTable(context, root, columns);

        _ = root.Element("div", scroll =>
        {
            _ = scroll.Class(ScrollClassName);

            // The frame and the ground belong to the scrolling box, not the root, so what a package draws over/under the table
            // (a grid's band, its pager) stands beside the frame, not inside it.
            SurfaceStyleRenderer.RenderSurface(context, scroll, ISurfaceStyleComponent.SurfaceProperty);
            BorderStyleRenderer.RenderBorderStyle(context, scroll);

            RenderHeader(context, scroll, columns);
            RenderRows(context, scroll, columns, composite);
        });

        RenderUnderTable(context, root, columns);
    }

    private static bool HasPinnedColumn(IReadOnlyList<UITableColumn> columns)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Pinned)
                return true;
        }

        return false;
    }

    /// <summary>What a cell is to a screen reader: a grid's cell where the table acts as one, a table's otherwise — for a package's cells too.</summary>
    protected string CellRole(WebRenderContext context)
        => ActsAsGrid(context) ? "gridcell" : "cell";

    /// <summary>Whether the table acts as a grid — its rows chosen, or raising a command on a press — rather than a table that is only read.</summary>
    protected virtual bool ActsAsGrid(WebRenderContext context)
        => DrawsSelectionColumn(context) || ResolveSelectionMode(context) is UISelectionMode.One || RowsAct(context);

    /// <summary>The seven switches, each a modifier the stylesheet reads, and the rows' drag and its grip the engine reads; a bound one flips live.</summary>
    protected virtual void RenderFlags(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderFlagClass(context, root, TableComponent.ShowHeaderProperty, WebClassNames.TableNoHeader, WebValueCondition.IsFalse);
        RenderFlagClass(context, root, TableComponent.StripedProperty, "ui-table--striped");
        RenderFlagClass(context, root, TableComponent.ShowColumnSeparatorsProperty, "ui-table--column-lines");
        RenderFlagClass(context, root, TableComponent.ShowRowSeparatorsProperty, "ui-table--no-separators", WebValueCondition.IsFalse);
        RenderFlagClass(context, root, IRowHoverableComponent.RowHoverableProperty, "ui-table--row-hover");
        RenderEmptyStateSwitch(context, root);
        RenderFlagClass(context, root, TableComponent.ResizableColumnsProperty, "ui-table--resizable");
        RenderFlagClass(context, root, TableComponent.ReorderableColumnsProperty, WebClassNames.TableReorderable);
        RenderDraggableRows(context, root);
        RenderRowsRemove(context, root);
        RenderDragSource(context, root);
    }

    /// <summary>
    /// The root's class sets the scroll mode so the box scrolls both axes and the header moves with the rows; static here since
    /// live changes ride on the host's property instead.
    /// </summary>
    private static void RenderWideMode(WebRenderContext context, IHtmlElementBuilder root)
    {
        if (ResolveHorizontalScroll(context) is UIScrollMode mode)
            _ = root.Class(WebClassNames.ScrollX(mode));
    }

    private static UIScrollMode? ResolveHorizontalScroll(WebRenderContext context)
    {
        _ = ResolveRenderValue(context, IScrollableComponent.HorizontalScrollProperty, out UIScrollMode? mode, out _);

        return mode;
    }

    /// <summary>Whether the table draws its column of checkboxes: only where the rows may be chosen, many at a time.</summary>
    private static bool HasSelectionColumn(WebRenderContext context)
        => ResolveSelectionMode(context) is UISelectionMode.Many;

    /// <summary>Whether the table emits its checkbox column: where rows may be chosen many at a time now, or a bound mode may switch there live.</summary>
    private static bool DrawsSelectionColumn(WebRenderContext context)
        => ResolveRenderValue(context, ISelectableItemsComponent.SelectionModeProperty, out UISelectionMode? mode, out _) == WebRenderValueKind.Binding || mode == UISelectionMode.Many;

    /// <summary>The columns the table draws: the authored ones, after the table's own checkbox column while many rows may be chosen.</summary>
    protected virtual IReadOnlyList<UITableColumn> ResolveColumns(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, TableComponent.ColumnsProperty, out IReadOnlyList<UITableColumn>? columns, out _);

        IReadOnlyList<UITableColumn> resolved = columns ?? [];

        if (!DrawsSelectionColumn(context) || resolved.Count == 0)
            return resolved;

        UITableColumn selection = new(TableComponent.SelectionColumnKey, null, UIGridUnit.Absolute(34), UITextAlignment.Center) { Fixed = true, Pinned = resolved[0].Pinned, Hidden = !HasSelectionColumn(context) };

        return [selection, .. resolved];
    }

    /// <summary>The client mirror of <see cref="RenderRow"/>: one slot per column, in the column's cell — a grid's cell where rows are chosen.</summary>
    protected virtual WebRenderItemsCompositeMetadata CreateComposite(IReadOnlyList<UITableColumn> columns, string cellRole = "cell")
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentException.ThrowIfNullOrWhiteSpace(cellRole);

        WebRenderItemsCompositeSlotMetadata[] slots = new WebRenderItemsCompositeSlotMetadata[columns.Count];

        for (var i = 0; i < columns.Count; i++)
            slots[i] = new WebRenderItemsCompositeSlotMetadata { VariantKey = columns[i].TemplateKey, WrapperClassName = CellClasses(columns, i), WrapperRole = IsRowHeader(columns, i) ? "rowheader" : cellRole, WrapperAttributes = CellAttributes(columns, i) };

        return new WebRenderItemsCompositeMetadata { ItemClassName = RowClassName, ItemRole = "row", HostSlotVariantKey = TemplateNames.Row, Slots = slots };
    }

    /// <summary>The cell's classes in its row: <see cref="CellClass"/>, and the edge modifier on the last pinned column, which draws the line the rest scroll under.</summary>
    protected string CellClasses(IReadOnlyList<UITableColumn> columns, int index)
    {
        ArgumentNullException.ThrowIfNull(columns);

        var classes = CellClass(columns[index]);

        return IsPinnedEdge(columns, index) ? $"{classes} {CellClassName}{PinnedEdgeModifier}" : classes;
    }

    /// <summary>The cell's class with its alignment modifier, and the pinned one; the header cell of the same column wears the same modifiers.</summary>
    protected virtual string CellClass(UITableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        var classes = column.Alignment switch
        {
            UITextAlignment.Center => $"{CellClassName} {CellClassName}--center",
            UITextAlignment.End => $"{CellClassName} {CellClassName}--end",
            _ => CellClassName
        };

        if (column.Pinned)
            classes = $"{classes} {CellClassName}{PinnedModifier}";

        return column.Key == TableComponent.SelectionColumnKey ? $"{classes} {SelectCellClassName}" : classes;
    }

    /// <summary>Whether the column is the last pinned one.</summary>
    private static bool IsPinnedEdge(IReadOnlyList<UITableColumn> columns, int index)
        => columns[index].Pinned && (index == columns.Count - 1 || !columns[index + 1].Pinned);

    /// <summary>
    /// Whether the column's cells head their rows: the columns marked <see cref="UITableColumn.IsRowHeader"/>, else the first that
    /// <see cref="HeadsRows"/> where another column stands beside it — a header names its row for the row's other cells, so a table of
    /// one column has none.
    /// </summary>
    protected bool IsRowHeader(IReadOnlyList<UITableColumn> columns, int index)
    {
        ArgumentNullException.ThrowIfNull(columns);

        var first = -1;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].IsRowHeader)
                return columns[index].IsRowHeader;

            if (first < 0 && HeadsRows(columns[i]))
                first = i;
        }

        return columns.Count > 1 && index == first;
    }

    /// <summary>
    /// Whether a column can head the rows where none is marked to: the author's own (not <see cref="UITableColumn.Fixed"/>) and named
    /// by a caption — a column with none is a glyph's or a control's, which says nothing of the row.
    /// </summary>
    protected virtual bool HeadsRows(UITableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return !column.Fixed && column.HasCaption;
    }

    /// <summary>
    /// Per-cell attributes beside its classes: the column's index (for the stylesheet to hide it), and for a pinned column past the
    /// first, its offset variable (the width before it is resizable). A derived table adds its own.
    /// </summary>
    protected virtual IReadOnlyDictionary<string, string>? CellAttributes(IReadOnlyList<UITableColumn> columns, int index)
    {
        ArgumentNullException.ThrowIfNull(columns);

        Dictionary<string, string> attributes = new(2, StringComparer.Ordinal) { [WebAttributes.TableColumn] = index.ToString(CultureInfo.InvariantCulture) };

        if (columns[index].Pinned && index > 0)
            attributes["style"] = $"left:{PinOffset(index)}";

        // The checkbox answers the click itself: neither the row's open nor a whole-row drag starts under it.
        if (columns[index].Key == TableComponent.SelectionColumnKey)
        {
            attributes[WebAttributes.TableSelect] = string.Empty;
            attributes[WebAttributes.NoRowOpen] = string.Empty;
            attributes[WebAttributes.NoRowDrag] = string.Empty;
        }

        return attributes;
    }

    /// <summary>Where a pinned cell stands: the variable the columns engine writes for its column, past a start grip's track where one shows.</summary>
    private static string PinOffset(int index)
        => $"calc(var({PinVariablePrefix}{index.ToString(CultureInfo.InvariantCulture)}) + var({GripLeadVariable}, 0px))";

    /// <summary>The authored tracks as a variable on the root, and the bounds the resize handle clamps to.</summary>
    protected virtual void RenderTracks(IHtmlElementBuilder root, IReadOnlyList<UITableColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(columns);

        if (columns.Count == 0)
            return;

        List<UIGridUnit> units = [with(columns.Count)];
        List<UIGridUnit> tracks = [with(columns.Count)];

        for (var i = 0; i < columns.Count; i++)
        {
            units.Add(columns[i].Width);
            tracks.Add(ToColumnTrack(columns[i]));
        }

        _ = root.Style(ColumnsVariable, ContainerComponentRenderer.ToCssGridTemplate(tracks));

        if (ZeroHiddenTracks(columns, tracks) is List<UIGridUnit> sized)
            _ = root.Style(SizedColumnsVariable, ContainerComponentRenderer.ToCssGridTemplate(sized));

        // The splitter's bounds are the author's own, not the floor the track carries: a column may be dragged below the width it was given.
        var limits = WebCssValues.GridTrackLimits(units);

        if (limits.Length > 0)
            _ = root.Attribute(WebAttributes.ColumnLimits, limits);
    }

    /// <summary>
    /// An authored column's width is a floor and a share, not an exact size: an absolute width becomes a star with that width as its floor,
    /// so a hidden column's width redistributes rather than vanishing; a fixed column (checkbox, detail chevron) keeps its exact width.
    /// </summary>
    private static UIGridUnit ToColumnTrack(UITableColumn column)
        => !column.Fixed && column.Width is { Unit: UIGridUnitType.Absolute, Value: > 0 } width
            ? UIGridUnit.Star(width.Value, min: width.Value)
            : column.Width;

    private static List<UIGridUnit>? ZeroHiddenTracks(IReadOnlyList<UITableColumn> columns, List<UIGridUnit> tracks)
    {
        List<UIGridUnit>? sized = null;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Hidden && sized is null)
            {
                sized = [with(columns.Count)];

                for (var copy = 0; copy < i; copy++)
                    sized.Add(tracks[copy]);
            }

            sized?.Add(columns[i].Hidden ? UIGridUnit.Absolute(0) : tracks[i]);
        }

        return sized;
    }

    /// <summary>The columns the author starts hidden, named on the root so the first paint leaves them out; the columns engine takes over from there.</summary>
    private static void RenderHiddenColumns(IHtmlElementBuilder root, IReadOnlyList<UITableColumn> columns)
    {
        List<string>? hidden = null;

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Hidden)
                (hidden ??= []).Add(i.ToString(CultureInfo.InvariantCulture));
        }

        if (hidden is not null)
            _ = root.Attribute(WebAttributes.TableHidden, string.Join(' ', hidden));
    }

    /// <summary>What a package draws over the table and outside its frame — a grid's band of search and filters; nothing here.</summary>
    protected virtual void RenderOverTable(WebRenderContext context, IHtmlElementBuilder root, IReadOnlyList<UITableColumn> columns)
    {
    }

    /// <summary>The captions, always rendered so a bound <c>ShowHeader</c> can show them later; each cell ends in the handle that sizes its column.</summary>
    protected virtual void RenderHeader(WebRenderContext context, IHtmlElementBuilder parent, IReadOnlyList<UITableColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(columns);

        _ = parent.Element("div", header =>
        {
            _ = header.Class(HeaderClassName);
            _ = header.Attribute("role", "row");

            for (var i = 0; i < columns.Count; i++)
                RenderHeaderCell(context, header, columns, i);
        });
    }

    /// <summary>One caption cell: its alignment and pinned modifiers, then what <see cref="RenderHeaderCellContent"/> puts in it.</summary>
    protected virtual void RenderHeaderCell(WebRenderContext context, IHtmlElementBuilder header, IReadOnlyList<UITableColumn> columns, int index)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(columns);

        UITableColumn column = columns[index];

        _ = header.Element("div", cell =>
        {
            _ = cell.Class(HeaderCellClassName);
            _ = cell.Attribute("role", "columnheader");

            if (column.Alignment == UITextAlignment.Center)
                _ = cell.Class($"{HeaderCellClassName}--center");
            else if (column.Alignment == UITextAlignment.End)
                _ = cell.Class($"{HeaderCellClassName}--end");

            // The column's index, key and tier, for the columns engine that hides it and the stylesheet that reads the index.
            _ = cell.Attribute(WebAttributes.TableColumn, index.ToString(CultureInfo.InvariantCulture));
            _ = cell.Attribute(WebAttributes.TableColumnKey, column.Key);

            if (column.Fixed)
                _ = cell.Attribute(WebAttributes.TableFixed);

            if (column.HideBelow is UIResponsiveTier tier)
                _ = cell.Attribute(WebAttributes.TableHideBelow, WebResponsiveCss.TierWord(tier));

            if (column.Hidden && column.Key != TableComponent.SelectionColumnKey)
                _ = cell.Attribute(WebAttributes.TableStartsHidden);

            RenderPinned(cell, HeaderCellClassName, columns, index);
            RenderHeaderCellContent(context, cell, column, index);
        });
    }

    /// <summary>The pinned modifiers and the offset on a cell that is not a slot wrapper — a header cell, a package's footer cell.</summary>
    protected static void RenderPinned(IHtmlElementBuilder cell, string className, IReadOnlyList<UITableColumn> columns, int index)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(columns);

        if (!columns[index].Pinned)
            return;

        _ = cell.Class($"{className}{PinnedModifier}");

        if (IsPinnedEdge(columns, index))
            _ = cell.Class($"{className}{PinnedEdgeModifier}");

        // Through Style rather than the style attribute, so a style written on the same cell later joins it instead of repeating it.
        if (index > 0)
            _ = cell.Style("left", PinOffset(index));
    }

    /// <summary>The caption and the resize handle, or the select-all checkbox over the checkbox column; a grid puts its own marks and attributes between them.</summary>
    protected virtual void RenderHeaderCellContent(WebRenderContext context, IHtmlElementBuilder cell, UITableColumn column, int index)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(column);

        // The box over the checkboxes takes the rows the table has drawn: what the filters left, or the page of a windowed host.
        if (column.Key == TableComponent.SelectionColumnKey)
        {
            _ = cell.Attribute(WebAttributes.TableSelectAll);
            RenderRegion(context, cell, TableComponent.SelectAllRegionName);
            return;
        }

        RenderCaption(context, cell, column);
        RenderResizer(context, cell, column, index);
    }

    /// <summary>The column's icon, when it has one, then its caption; the icon is a mark, and the caption stays the column's name.</summary>
    protected static void RenderCaption(WebRenderContext context, IHtmlElementBuilder cell, UITableColumn column)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(column);

        if (IconValueRenderer.Draws(column.Icon))
            IconValueRenderer.RenderIcon(cell, column.Icon, CaptionIconClassName, column.IconColor);

        _ = cell.Element("span", caption =>
        {
            _ = caption.Class(CaptionClassName);

            if (!column.HasCaption || column.Caption is not { } words)
                return;

            // A phrase's key is looked up wherever it stands. An author's text that is content is written as it stands and left
            // unmarked, so a language switch has nothing to look up there.
            if (!words.IsText)
                WebWords.Write(context, caption, null, words.Key, words.Arguments);
            else if (IsContentCaption(context, column))
                _ = caption.Text(words.Key);
            else
                WebWords.WriteText(context, caption, null, words.Key);
        });
    }

    /// <summary>Whether a column's caption is content: the column says so, or the table marked its columns <c>AsContent</c>.</summary>
    protected static bool IsContentCaption(WebRenderContext context, UITableColumn column)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(column);

        return column.IsContent
            || (context.ViewResolution.View.State.TryGetValue(context.Node.ComponentId, TableComponent.ColumnsProperty, out CompiledUIPropertyValue? columns) && columns.IsContent);
    }

    /// <summary>
    /// The handle that sizes the column, carrying the column's index for the client; the pointer's alone and hidden from a reader, whose
    /// keyboard sizes the column on its caption. A fixed column is the control's own and carries none.
    /// </summary>
    protected static void RenderResizer(WebRenderContext context, IHtmlElementBuilder cell, UITableColumn column, int index)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(column);

        if (column.Fixed)
            return;

        _ = cell.Element("div", resizer =>
        {
            _ = resizer.Class(ResizerClassName);
            // No stop of the Tab order: the header's keyboard sizes a column by Shift with an arrow on its caption.
            _ = resizer.Attribute("tabindex", "-1");
            _ = resizer.Attribute("aria-hidden", "true");
            _ = resizer.Attribute(WebAttributes.TableColumn, index.ToString(CultureInfo.InvariantCulture));
        });
    }

    /// <summary>Renders the rows into an inner host, the element that scrolls; the client's lookup searches descendants only, so the box cannot be it.</summary>
    protected virtual void RenderRows(WebRenderContext context, IHtmlElementBuilder parent, IReadOnlyList<UITableColumn> columns, WebRenderItemsCompositeMetadata composite)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(composite);

        (IReadOnlyList<object?> items, var isBound) = ResolveItems(context);

        UIItemsHostMode hostMode = ResolveHostMode(context);

        RenderItemsHost(context, parent, HostClassName, items, isBound, RowClassName, configureHost: host =>
        {
            _ = host.Attribute("role", "rowgroup");

            // A wide table's box is the scroller (RenderWideMode); the host says so for the engines that read the scroll, and the root's
            // class follows the same property live.
            if (ResolveHorizontalScroll(context) is UIScrollMode.Auto or UIScrollMode.Always)
                _ = host.Attribute(WebAttributes.HostViewport, ParentViewport);

            ApplyHostScroll(context, host, RootScrollXOperations);
            ApplyHostMode(host, hostMode);
            ApplyWindowProperties(context, host, hostMode);
            RenderSelectedKeys(context, host);
            ConfigureHost(context, host);
        }, renderItems: host =>
        {
            HashSet<string> selected = ResolveSelectedKeys(context);
            var grip = DrawsRowGrip(context);
            var virtualized = hostMode == UIItemsHostMode.Virtualized;
            var selectable = ResolveSelectionMode(context) is UISelectionMode.One or UISelectionMode.Many;

            // A virtualized table hands the client every value and only the first rows; the client draws the rest from them.
            RegisterServerRenderedItemValues(context, items, always: virtualized || PublishItemValues);

            var count = virtualized && items.Count > VirtualizedFirstPaintRows ? VirtualizedFirstPaintRows : items.Count;

            for (var i = 0; i < count; i++)
                RenderRow(context, host, items[i], composite, selected, selectable, grip);
        });

        RenderScrollFadeOverlay(context, parent, FadeYClassName);
    }

    /// <summary>What a derived table writes on the host beside the table's own — a grid's paged window; nothing here.</summary>
    protected virtual void ConfigureHost(WebRenderContext context, IHtmlElementBuilder host)
    {
    }

    /// <summary>
    /// Whether a static table hands the client every row's value with no rule to read it — needed when a grid sorts client-side
    /// on values with no authored rule.
    /// </summary>
    protected virtual bool PublishItemValues => false;

    /// <summary>
    /// One row: the slots of <paramref name="composite"/>, each in its cell, as the client draws a row of its own, then the grip it is
    /// dragged by where <paramref name="grip"/> (read once per table, <see cref="ItemsCollectionRendererBase.DrawsRowGrip"/>); a
    /// <paramref name="selectable"/> row says whether it is chosen.
    /// </summary>
    protected virtual void RenderRow(WebRenderContext context, IHtmlElementBuilder host, object? item, WebRenderItemsCompositeMetadata composite, HashSet<string> selected, bool selectable, bool grip)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(composite);

        _ = host.Element("div", row =>
        {
            _ = row.Class(RowClassName);
            _ = row.Attribute("role", "row");

            StampTemplateSlotAsHost(context, row, item, TemplateNames.Row);
            RenderStampedRowAbilities(context, row, item);
            MarkSelected(row, item, selected, announce: selectable);

            for (var i = 0; i < composite.Slots.Count; i++)
            {
                WebRenderItemsCompositeSlotMetadata slot = composite.Slots[i];

                RenderNamedTemplateSlot(context, row, item, slot.VariantKey, slot.WrapperClassName, slot.VariantKeyPropertyName, slot.WrapperRole, slot.WrapperAttributes);
            }

            // Past the cells, in a track the stylesheet adds before or after the columns' while the grip shows: a cell would be a column
            // the columns engine counts, and the grip, hidden from a reader, is no child of the row to it.
            if (grip)
                RenderRowGrip(context, row);
        });
    }

    /// <summary>What a package draws under the table and outside its frame — a grid's pager; nothing here.</summary>
    protected virtual void RenderUnderTable(WebRenderContext context, IHtmlElementBuilder root, IReadOnlyList<UITableColumn> columns)
    {
    }
}
