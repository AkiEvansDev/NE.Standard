# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.6

### Added

- `IScrollableComponent.ScrollAnchorSmooth` and `ScrollableComponentExtensions.AnchorToEnd(bool smooth)` (`data-ui-scroll-anchor-smooth`) for smooth `rAF` glide on end-anchored viewports that yields immediately on upward reader scroll, with `UIComponentConstructorAnalyzer` mapping for `AnchorToEnd(smooth)`.
- `ItemsViewComponent.EndReserve` (`SetEndReserve` with responsive `UIResponsive<double>` support via `--ui-items-view-end-reserve` / `--ui-scroll-end-reserve` on `[data-ui-items-host]::after`), arming absorbing trailing space below newly appended or reset tail rows on end-anchored views so initial streamed lines grow without shifting history above.

### Changed

- Switched vertical stack `ItemsViewComponent` hosts from flex column to block flow (`display: flow-root` with `:nth-child` margin spacing) so growing a streaming row re-lays out only that row instead of every sibling.
- Reduced client style and DOM churn during streaming and periodic ticks by skipping root/host pointer-focus attribute toggles on row-internal focusable presses and roving rows carrying `tabindex`, and by lazily invalidating the DOM registry and skipping unaffected row-binding scans on periodic relative-moment rewrites.

### Fixed

- Updated `keepShownRow` in `ItemsWindowEngine` to record the row's updated content offset after restoring scroll position so subsequent layouts without a fresh `noteShownRow` stay idempotent.
