# Items, Lists, Tables, Trees, and Windowed Sources Reference

Full guide: https://akievansdev.github.io/NE.Standard/items.html

## Items Hosts & Templates

- Hosts: `ItemsViewComponent`, `TableComponent`, `TreeComponent`, `TabsViewComponent`, `MenuComponent`, `BreadcrumbsComponent`, `StepsComponent`, `ButtonGroupComponent`, `SelectComponent`, `MultiSelectComponent`, `SearchComponent`, `RadioGroupComponent`, `KeyValueActionComponent`.
- Bind collection: `.BindItems<OrdersController>(c => c.Orders)` (or `.SetItems(...)` for static items).
- Custom row template (remember `UIBindingScope.Relative`!):
  ```csharp
  new ItemsViewComponent()
      .BindItems<OrdersController>(c => c.Orders)
      .SetTemplate(new SurfaceComponent()
          .AddChild(new TextComponent()
              .BindTitle<OrderItem>(x => x.Title, UIBindingScope.Relative)
          )
      )
  ```
- Polymorphic templates: `.SetTemplateKeyProperty<OrderItem>(x => x.Kind)` + `.AddTemplateVariant("invoice", ...)` (every variant must be non-null).
- Empty & group states: `.SetEmptyTemplate(UIPage.Empty(UIGlyphs.Folder, "No orders", "Create an order to get started"))`, `.ConfigureDefaultEmptyTemplate(...)`, `.ConfigureDefaultGroupTemplate(...)`, `.SetAccessibleName(...)`, `.SetDisplay(UIMenuDisplay.Rail, xl: UIMenuDisplay.List)` on navigation menus, or `.SetShowEmptyTemplate(false)` (collapses the host root when empty so nested tag/attachment lists leave no parent gap).
- Accordion over a dynamic collection: `.SetLayoutType(UIItemsLayoutType.Accordion)` on `ItemsViewComponent` with an `ExpanderComponent` row template coordinates single-expand and connected borders/corners across visible rows on the client without controller `Expanded`/`BorderThickness`/`BorderRadius` state.

## Filtering, Sorting, Selection, and Row Events

- Client/server rules on the host:
  - `.FilterBy<OrderItem>(x => x.Status, UIComparisonOperator.Equal, "Open")` (or bound filter value via `FilterBy` / `DataGridComponent.AddFilter<TRow>`; `UIComparisonOperator.In` also checks intersection when the item property is a collection of strings or `IBindableItem`s against a `MultiSelectComponent`'s `ValueProperty`).
  - `.SortBy<OrderItem>(x => x.CreatedAt, UIItemsSortDirection.Descending)`.
  - `.AddItemReads<OrderItem>(x => x.ExtraField)` ensures custom properties needed by the client are projected.
- Selection: `.SetSelectionMode(UISelectionMode.One | Many)` + `.BindSelectedKey(c => c.SelectedId)` / `.BindSelectedKeys(c => c.SelectedIds)`.
- Clickable non-selectable rows & flush row bleed: `.OnItemClick*` (server command, client interaction, or per-key `.OnItemClick(key, effect)`) with `SelectionMode.None` automatically marks clickable rows (`cursor: pointer` and press ripple across `ItemsViewComponent`, `TableComponent`, `TreeComponent`, and `KeyValueActionComponent`; `OnItemOpen*` alone keeps `cursor: auto`). Inside a padded panel (`Padding >= 8`), `.SetRowBleed(true)` / `.BindRowBleed(...)` on a vertical `ItemsViewComponent` with `RowHoverable` or selection chrome aligns row content flush at `0px` with sibling labels/fields while bleeding hover/selection pills `-8px` into parent padding.
- Standard row event blocks (`IItemClickComponent`, `IItemOpenComponent`, `IItemRemoveComponent`, `IItemMoveComponent` — `OnItemMoveWithItemKey` passes the new index too —, `IItemRenameComponent`, `IItemUnfoldComponent`: `OnItemClick*`, `OnItemOpen*`, `OnItemRemove*`, `OnItemMove*`, `OnItemRename*`, `OnItemUnfold*`), each with 6 overloads (any inline rename via `.SetRenamable(true)`/`.BindRenamable(...)`, `OnItemRename*`, `UITabMenuEntries.Rename`, or `RenameItemEffect` also requires a writable `.BindRenamedTitle(...)`):
  - `OnItemOpen(command)`
  - `OnItemOpen(command, UIAction.ArgRelative("id", "Id"))`
  - `OnItemOpenLiteral(command, args...)`
  - `OnItemOpenWithItem(command)`
  - `OnItemOpenWithItemKey(command)`
  - `OnItemOpenWith(command, "id", UIActionArgumentKind.ItemKey)`

## Tables (`TableComponent`)

- Add columns with `.AddColumn(caption, template, width, alignment, key)` or the typed shorthand `.AddTextColumn<OrderItem>("Customer", x => x.CustomerName, width: UIGridUnit.Star(1))`.
- Row-level tooltips (`64 × 64 px` rounded-square card tooltips aligned `top-start` to the hovered cell or row content by default), context menus, action bars, and inline `⋮` triggers: configure `DefaultRowTemplate` via `.ConfigureDefaultRow(row => row.BindTooltipTitle<OrderItem>(x => x.Name, UIBindingScope.Relative).BindTooltipImage<OrderItem>(x => x.PreviewUrl, UIBindingScope.Relative).SetTooltipImagePlacement(UITooltipImagePlacement.Start).BindTooltip<OrderItem>(x => x.Summary, UIBindingScope.Relative).SetContextMenu(rowMenu).SetShowContextMenuButton(true))` (every `ItemsComponentBase` host also offers `.ConfigureDefaultTemplate(...)`).
- Accessibility: every row is named by its first captioned column or `.SetRowHeaderColumn(columnKey)`.
- Row reordering & drag handle placement (`ItemsViewComponent`, `TableComponent`, `DataGridComponent`): `.SetDraggable(true)` + `.OnItemMoveWithItemKey(nameof(MoveRow))` drags whole rows by default; `.SetDragHandle(true)` restricts dragging to a trailing grip (`UIDragHandlePlacement.End`), and `.SetDragHandle(UIDragHandlePlacement.Start | End)` (or `.BindDragHandlePlacement(...)`) chooses which side the grip stands on (in tables/grids, `Start` adds a narrow leading grip track before column 1 and pins it sticky at `left: 0` alongside a pinned first column).

## Windowed / Virtualized Data (`UIItemSourceBase<TItem>`)

For large datasets or chat/activity streams that should not sit in memory all at once:

```csharp
public sealed class OrderSource : UIItemSourceBase<OrderItem>
{
    protected override async Task<UIItemWindow<OrderItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        // Query slice using request.Anchor, request.Count, and request.Query (filters/sorts)
        return new UIItemWindow<OrderItem>(items)
        {
            Offset = offset,
            TotalCount = totalCount,
            HasMoreBefore = hasMoreBefore,
            HasMoreAfter = hasMoreAfter
        };
    }
}
```

- Bind on `ItemsViewComponent` or `TableComponent`: `.BindSource<OrdersController>(c => c.OrderSource)`, optionally sizing each fetch batch with `.SetWindowSize(30)` (default `50`, max `1000`) and capping total retained rows in the DOM/source with `.SetMaxWindowSize(60)` (`>= WindowSize`; overrides `UIItemSourceBase<TItem>.MaxWindowSize`, which defaults to `200`).
- Mutate the active window from the server using protected methods on `UIItemSourceBase<TItem>` — **never** mutate `Items` directly:
  - `Append(item)` / `Prepend(item)` / `Insert(item, sourceIndex)`
  - `Replace(item)` (updates an item in-place if currently in the window)
  - `Move(item, oldIndex, newIndex)`
  - `Remove(key, sourceIndex?)`
  - `Invalidate()` (forces the client to re-request the window from its current edge, including `AnchorToEnd` chat views); `LoadWindowAsync` reads a window on the server, and `UIComparisonEvaluator` evaluates `UIItemsQuery` filters in memory.
- Use `.AnchorToEnd()` for chat/log views that start at the bottom and load older history when scrolling up, or `.AnchorToEnd(smooth: true)` with `.SetEndReserve(200)` on streaming chat feeds so newly appended replies grow into an absorbing bottom cushion before gliding smoothly.
- Use `.SetLoadingLook(UIItemsLoadingLook.Indicator)` when rows have variable heights.
