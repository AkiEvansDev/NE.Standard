# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.19.1

### Fixed

- **Inside input header-row captions (`UIInputTitlePlacement.Inside` with `.ui-input__header-row`):** extends `@ui-text-with-*` and `.ui-input__header` depth-3 selectors (`> :not([data-ui-id]) > .ui-input__header-row > .ui-input__header.ui-text` via `:where(...)` without crossing nested `[data-ui-id]` roots or raising selector specificity) so `CodeInputComponent` and inside-captioned fields with `ShowSearchButton`, `SetExpandable` or `SetHeaderAction` render their visible title, icon, badge and required marker inside the integrated header band.
- **Rounded surface background-image blur clipping in Chromium (`[data-ui-surface-image][data-ui-surface-image-blur]`):** sets `corner-shape: round` on blurred image surfaces (`Surface`, `Card`, `Expander` and layout containers wearing `.ui-surface-image()`) so Chromium's compositor blurs the full rounded padding box instead of clipping the `backdrop-filter` pseudo-element to child content bounds under `overflow: clip` and `corner-shape: squircle`.
