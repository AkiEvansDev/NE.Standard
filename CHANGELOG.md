# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.18.0

### Added

- **Host-declared `MaxWindowSize` for windowed item sources (`IItemsHostComponent.MaxWindowSize`):** adds `SetMaxWindowSize(int?)` across `ItemsViewComponent`, `TableComponent`, and `DataGridComponent` to cap how many items a bound `UIItemSourceBase<TItem>` keeps realized in memory and in the DOM as the reader scrolls, validated at compile time (`>= WindowSize`, windowed hosts only, no conflicting caps on one source) and applied automatically by `UIRuntime` before initialization and on source replacement.
- **Visual controls in `TabsComponent` strip actions (`AddAction(IVisualComponent)`, `AddTabAction(string, IVisualComponent)`):** allows placing segmented mode switches (`ButtonGroupComponent`) and other visual controls at the trailing end of a tab strip globally or per active tab (preserving `IButtonComponent` and `FlyoutComponent` overloads and button-anchor validation), compacts `ButtonGroupComponent` in `.ui-tabs__actions` to `26 px` inside the `28 px` caption row, hides empty `.ui-tabs__actions` on tabs with no visible actions, and wraps trailing actions cleanly below the strip rule (`ui-tabs--actions-wrapped`) when a narrow container cannot fit the kept caption and `…` beside them.

### Improved

- **Windowed list and side-drawer layout performance:** eliminates `O(rows)` DOM scans in `ItemsSelectionEngine` via per-row preparation caching (`WeakSet<HTMLElement>`) and ignoring spacer, popup-menu, and plain-text mutations; skips `ScrollAnchorEngine` row re-indexing on internal popup mounts; skips empty `ServerChangeSet` window walks and `400`-rect `measureShares` passes on cursor-windowed indicator lists (`LoadingLook = Indicator`); adds `contain: style` on vertical `ItemsView` rows; and caches side-drawer switch geometry in `SideDrawerEngine`.

### Fixed

- **Per-tab visibility and unbound `ButtonGroupComponent` selection in `UIClientPage` / `UITestPage`, and `.ui-tab-overflow` height:** reports controls inside inactive `TabsComponent` pages and inactive `AddTabAction` regions as `IsVisible == false` in `UIClientPage` / `UITestPage`, supports `ChooseAsync` on unbound `ButtonGroupComponent` rows, and aligns `.ui-tab-overflow` (`…`) from `32 px` (`2rem`) to `28 px` (`@ui-list-row-height`) so overflow toggling never shifts strip height.
