# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.17.1

### Added

- **Responsive `UIAspectRatio` on `ImageComponent` and `SurfaceComponent`:** adds `UIAspectRatio` (`UIAspectRatio.Square`, `UIAspectRatio.Of(double width, double height)`, `UIAspectRatio.Auto()`) and `UIResponsive<UIAspectRatio>? AspectRatio` on `ImageComponent` and `SurfaceComponent` (inherited by `CardComponent`) emitting `--ui-aspect-ratio`, and defaults `.ui-image-fit--cover`, `--contain`, and `--fill` unset axes to `auto` when `.ui-image--circle` or `--ui-aspect-ratio` is active so fluid-width grid tiles maintain exact proportions without stretching to taller row neighbours.

### Fixed

- **Flush `0 px` quiet-glyph horizontal row spacing:** reduces quiet-button spacing from `4 px` to `0 px` across `UILayout.Ends`, `UIPage.Header`, `UIPage.PaneHeader`, `UICard.Create`, `UIDialogs.Header`, `UIButtons.Toolbar`, and `.ui-tabs__actions` (so Small `6 px + 6 px` and Medium `11 px + 11 px` glyph insets form the `12 px` / `22 px` glyph-to-glyph rhythm without a `4 px` gap), while keeping `8 px` between non-quiet controls, `--ui-glyph-inset` (`12 px` / `22 px`) across framed-to-quiet seams, and `row-gap: 4 px` on wrapped `0 px` seam rows.
- **Popup list scrollbars, flush scroll shades, and mobile text triggers:** hides native and overlay scrollbars on popup lists and menus (`.ui-popup-list-scroll` / `.ui-popup-list-shades`), pins scroll-timeline top and bottom edge shades flush to inner popup borders without a padding gap (alongside `ScrollFade` block scroll-timeline edge masking), resolves `display: contents` field-box anchor bounds (`SetActionsBelow`) in `anchored-popup.ts`, and evaluates text triggers across mobile virtual-keyboard IME composition and touch `selectionchange` caret moves without stealing field focus.
