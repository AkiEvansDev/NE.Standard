# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.18.1

### Changed

- **Recessed segmented track and raised neutral active pill for `ButtonGroupComponent` and `ColorInputComponent` mode tabs:** aligns `ButtonGroupComponent` (`Small / Medium / Large`), `.ui-compact-button-group()`, and `.ui-color-input__tabs` onto the `24 / 32 / 40 px` control height grid over `--ui-field-rest` with `ButtonRadius` (`6 px`, `squircle`) outer corners, `ButtonRadius - 2 px` (`4 px`, `superellipse(1.5)`) inner segments, `500` segment label weight, `flex: 1 0 auto` segment sizing, responsive root `Padding`, and a raised neutral active pill (`#ffffff` in light mode, `14%` `on-surface` over `--ui-field-rest` in dark mode, framed by a `1 px` `8%` inset contour).
- **Pure-black dark-mode `--ui-surface-image-veil`:** dims surface `BackgroundImage` layers toward `#000` on dark themes and `--ui-color-background` on light themes (`light-dark(var(--ui-color-background), #000)`) so dark-mode photographs keep deep black shadows on raised `Surface` and colored cards without losing dark-text legibility in light mode.

### Fixed

- **ClearType LCD subpixel anti-aliasing on non-scrolling `ButtonGroupComponent` strips:** keeps `mask-image: none` at rest on `.ui-button-group` and activates the horizontal edge-fade mask inside `@keyframes ui-strip-fade-mask` only while `scroll(self inline)` is active, preventing Skia offscreen alpha-mask rasterization from degrading text and icons to grayscale anti-aliasing on `1 dppx` displays.
- **`UISelectionStyle.Ground(color)` foreground contrast when `Foreground` is omitted:** pairs filled semantic and raw selection grounds with their matching `On*` foreground (`WebCssValues.ThemeOnColor` / `selectionForegroundCss`) so light-mode active items do not inherit dark `--ui-text-selected` ink over dark fills.
