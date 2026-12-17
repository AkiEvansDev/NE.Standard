# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.21.1

### Changed

- Aligned `ParagraphComponent.FieldNote` notes and `.ui-validation-message` lines flush with field edges and captions (`0 px`), while keeping notes and validation messages under `CheckboxComponent` and `SwitchComponent` aligned with their label text.
- Emitted authored `UITableColumn.Width` tracks explicitly in `TableComponentRenderer` (`Absolute(N)` as exact `Npx`, `Star` as `minmax(min, weight fr)`, and bare `Auto()` in sideways-scrolling tables as `minmax(max-content, auto)`) instead of rewriting non-fixed `Absolute` columns to `minmax(Npx, Nfr)`.
- Redesigned `DemoApp` component, mechanism, preset, and screen pages for tighter layout proportions and presentation clarity.

### Fixed

- Fixed table column divider resizing (`moveTableColumn`) to move only the two neighbouring visible columns smoothly within their authored bounds (down to `32 px` when unbounded, without the `120 px` sliver snap) without shifting other columns.
- Centered `.ui-table__resizer` hit areas and drag lines on column dividers (including `1 px` compensation under `.ui-table--column-lines` for resizers, pinned edges, and reorder drop indicators) and stacked earlier pinned table headers above later ones so pinned resizer handles remain unobstructed.
