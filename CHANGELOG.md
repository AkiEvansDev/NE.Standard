# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.7

### Changed

- Wrote `WindowFoot` surface color directly as `background-color` on `<html>` (with `--ui-window-foot-ink` kept on the foot element) instead of a root custom property, avoiding whole-document style recalculations when modal dialogs, drawers, or popovers open and close.
- Replaced featureless `> :not(...)` button hover brightening with explicit `.ui-brighten-button-parts()` selectors and expanded multi-branch `:is(...)` / `:where(...)` CSS subjects into bucketed selectors across the core stylesheet and plugin mixins to avoid Blink subtree invalidations and universal-bucket style matching.
- Eliminated forced synchronous layout flushes in `soleControlOf` (skipping `getClientRects()` on rows with no pressable controls), `SideDrawerEngine` (reading focus and restoring it before settling drawer motion), and `OwnedPopups` (batching `describe` attribute writes before `place` layout reads).

### Fixed

- Updated `ScrollAnchorEngine` to snap end-anchored containers immediately on container box resizes, guard against transient `scrollTop` clamps while an auto-growing field replaces text or the viewport expands, and react to `BindEndReserve` property patches (`0` to positive and back to `0`) instead of a row-shrink heuristic.
