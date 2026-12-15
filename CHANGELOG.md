# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.20.3

### Fixed

- Stepped `--ui-color-border`, `--ui-color-mark`, and nested `--ui-surface-fill` / `--ui-popup-ground` inside `Filled` fields and segmented tracks on lifted `Surface`, `Dialog`, drawer, and popup grounds (`--ui-field-border` / `--ui-field-mark` with `--ui-page-border` / `--ui-page-mark` page fallbacks), fixed multi-level `.ui-surface--surface` and popup-in-popup elevation stepping without custom-property cycles, and restored page border/mark tokens inside nested `Background`, `Tinted`, and bottom-sheet containers.
- Lifted `.ui-drag-picture` `32 px` clear above the touch point (`clientY`) during touch row, tree, tab, and column reorder drags (flipping below near the top viewport edge and clamping inside `4 px` viewport margins) while keeping drop hit-testing and auto-scroll anchored to the finger position.
- Reset `overflow-clip-margin: unset` on `<img>` in `core/reset.less` so Chromium keeps smooth downscale filtering under `object-fit: cover` across `ImageComponent`, `ImageInputComponent` (including multi-image shelf tiles), and add-on thumbnails while preserving `overflow: clip` and `border-radius` clipping.

### Changed

- Kept `WebRenderMetadataBaseline` immutable across controller-backed SSR requests that register dynamic `ItemValues` or `Words`, splicing delta JSON slices into pre-encoded static UTF-8 baseline segments instead of deep-cloning baseline metadata collections.
- Batched synchronous form submit field commits into a single `ProcessChangeSet` frame (`ValueChangeDispatcher.batch`) and pipelined form submit commands behind `whenSent()` in one round trip with per-instance `SettledComponents` refusal checks on the server.
- Eliminated `querySelectorAll("*")` and `scrollHeight` / `clientHeight` layout reads during `captureSideScroll` and `restoreSideScroll` across soft route transitions.
