# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.20.0

### Added

- `ColorInputComponent.Variant` (`UIColorInputVariant.Field` | `UIColorInputVariant.Swatch`), `SetVariant`, `BindVariant`, and `AsSwatch()` for compact `32 / 24 / 40 px` square swatch-only triggers with centred whole-pixel (`20 / 16 / 24 px`) swatches (#319).
- Inline header title renaming (`IRenamableItemsComponent` + `IRenamableComponent`, right-aligned `.ui-input__rename` trigger grouped with `SetHeaderAction`/`SetHeaderActions` and separated from system actions by `.ui-input__header-divider`, `TextRenameEngine` + `FieldExpandEngine` modal header support, colored ghost header-action hover feedback, and `24 px` compact header action sizing inside expanded field dialogs) for renamable input headers such as `CodeInputComponent`.

### Changed

- `MultiSelectComponent` narrows leading start padding before chips to `4 px` (`2 px` on `Small`) for symmetric `1:1` top/bottom/start clearance and `12 px` label alignment with sibling inputs, unifies `UIMultiSelectVariant.Badges` field chips to `24 / 18 / 28 px` height, `6 px` radius, and hover-washed remove buttons matching `Chips` while keeping compact `16 px` badges in popup rows, and defaults uncoloured options and free-text tags in `Badges` to neutral `UIBadgeVariant.Surface` (#320).
- `SelectComponent`, `MultiSelectComponent`, `SearchComponent`, and `MenuComponent` size `[data-ui-empty-placeholder]` to a single `28 px` row (`24 px` with `Caption` text on `Small` `Select*`, `48 px` on mobile bottom sheets) in muted secondary ink, and wrap client zero-match search placeholders in `<div data-ui-empty-placeholder>` matching SSR (#320).
- Bare single-line empty templates (`DefaultEmptyTemplate` with title only) now render in muted secondary ink across all empty-state hosts — centred on `TableComponent`, `ItemsViewComponent`, `TreeComponent`, `TabsViewComponent`, `MenuComponent`, and `Select*` popups, and leading-aligned on `KeyValueActionComponent`, `RadioGroupComponent`, and checkbox `MultiSelectComponent` — while preserving full-ink titles and start alignment for templates with icons, descriptions, badges, or custom layouts (`UIPage.Empty`); horizontally scrollable `TableComponent` hosts pin their empty placeholder to the visible scrollport width so centred empty states stay in view across horizontal scroll.
