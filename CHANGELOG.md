# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.19.0

### Added

- **Circular dot badges (`UIBadgeFill.Dot`):** adds `UIBadgeFill.Dot` (`BadgeComponent.SetFill(UIBadgeFill.Dot)`), rendering a neutral surface pill with a `1 px` `--ui-color-border` inset edge and a leading `8 × 8 px` circular (`50%`) dot in the badge's semantic or custom colour before the label, preserved in forced-colours mode.
- **Optional card header divider (`CardComponent.ShowHeaderSeparator`):** omits the horizontal divider under `.ui-card__header` by default (`false`) so cards read as one quiet panel unless `.SetShowHeaderSeparator(true)` opts into the rule.
- **Neutral elevated surface button preset and default (`UIButtons.Surface`, `ButtonComponent.Variant = UIButtonVariant.Surface`):** adds `UIButtons.Surface(UIPhrase, string?)` and `UIButtons.Surface(UIStandardAction, bool)` and changes `ButtonComponent`'s default `Variant` from `Primary` to `Surface` (`--ui-button-surface-share`: `12%` dark / `10%` light over the ambient ground), reserving `Primary` for the committing action of an area.
- **Unified tooltip geometry and semantic anchor accents (`--ui-tooltip-accent`, `data-ui-tooltip-accent`):** removes the tooltip arrow tail in favour of a clean `6 px` air gap with all four `6 px` rounded corners intact, draws a straight `2 px` inset vertical capsule bar for both validation severities (`data-ui-tooltip-severity`) and custom semantic anchor colours (`@property --ui-tooltip-accent: <color>`), positions unpainted inner markers (`.ui-validation-message--marker`) against their enclosing `[data-ui-tooltip-mark]` box, and aligns table-cell validation tooltips with column alignment (`top-start`, `top`, `top-end` via `--ui-validation-marker-placement`).

### Changed

- **Low-glare dark/light theme ladder, `12 px` card radius, field hover contours, and refined built-in chrome:** steps `Surface` `±10` from `Background` (`#141414 → #1E1E1E` dark, `#F2F2F2 → #E8E8E8` light), keeps `Filled` fields and `ButtonGroup` tracks at `8%` (`--ui-field-rest-share` / lifted `--ui-field-ground-share`), softens `OnBackground` and `OnSurface` to `#D8D8D8` (`--ui-text-selected = #F4F4F4`), tunes `Border` (`#2C2C2C` / `#0000001A`), `Mark` (`#383838` / `#CCCCC8`), lifted popup inner borders (`--ui-popup-border`, borderless `Tinted` surfaces/alerts), `UIThemeShape.CardRadius = 12d` (`6d` on controls), soft `1 px` pointer `:hover` contours on `Filled`, `Outline` and `Underline` inputs, calm `Border → Mark` dropzones (`FileInput`, `ImageInput`), full-width `ColorInput` mode switchers, open borderless `Table` headers (`padding-top: 0` with `--ui-scrollbar-room`), compact drag pills and row drop indicators, `8 px` neutral `ProgressComponent` tracks, `4 px` vertical `Separator` block inset, non-flashing `Tabs` underlines, and indicator-only toggle hover rings (`Checkbox`, `Switch`, `RadioGroup`, `MultiSelect` checkboxes).

### Fixed

- **Lazy-rendered dialog item collections and cloaked background Desktop test execution:** seeds item keys and re-evaluates client state when a dialog containing an `ItemsView` or `Table` renders lazily on first open; cloaks `DesktopWindow` test surfaces (`ConfigureBackgroundMode()`), suppresses WinRT toast popups (`IToastNotification2.put_SuppressPopup`), and gates external `window.open` and navigation launches on `IsUserInitiated` via `ExternalUriLauncher`.
