# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.19.2

### Fixed

- **Nested `UISurfaceStyle.Surface` panels on lifted `Surface` grounds (`.ui-surface--surface`):** lifts nested `Surface` cards, panels and expanders one step (`+8%` `on-surface`, matching `.ui-field-box`) above enclosing `Surface` dialogs, drawers and outer `Surface` panels (`+6%` inside popups and flyouts), steps their `1 px` outer border (`--ui-surface-step-edge`) an equal `+8%` above their lifted fill without double-stepping across deeper nesting, passes the step through transparent lists and `.ui-expander--quiet`, and resets it on `Background`, `Tinted` and bottom-sheet grounds.
- **Table layout thrashing, soft-navigation hydration and spanning detail row washes (`NE.Standard.UI.Web`):** registers `--ui-table-sticky-top` and `--ui-table-sticky-bottom` as non-inheriting CSS `@property` declarations, fences `--ui-table-columns` and `--ui-table-sized-columns` on direct `.ui-table__scroll` children so large grids do not invalidate descendant styles on sticky measurement, batches `TableColumnsEngine` and `ItemsSelectionEngine` DOM reads and writes across tables, skips redundant fresh-DOM tree walks during soft navigation, and excludes `[data-ui-inner-pointer~="hover"]` and spanning detail cells (`[role='gridcell'][aria-colspan]:not([data-ui-table-column])`) from parent row hover and quiet-button washes.
