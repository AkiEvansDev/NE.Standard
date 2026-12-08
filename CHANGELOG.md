# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.17.2

### Changed

- **Unified control scale, crisp `1 px` focus contour, and size-matched popup search fields:** aligns field and button heights onto `24 / 32 / 40 px` (`Small / Medium / Large`) with `6 px` control radii, tightens the caption-to-field gap (`4 px → 2 px`), softens dark-mode field rest fills (`8% → 6%`, lifted ground share `12% → 8%`), replaces the outer `2 px` input focus halo with a crisp `1 px` focus contour (`UIMarkTone.Neutral` raised `28% → 40%`), and scales `SearchComponent`'s dropdown search bar across `UISize` (`24 / 32 / 36 px` in `Ghost`, `24 / 28 / 32 px` boxed, `12 px` `Small` search icon).
- **Phone bottom-sheet unification (`< 640 px`) and `UIPage.Drawer` polish:** promotes `SearchComponent` popups (with a pinned `40 px` search header above scrolling `48 px` options and list-aware swipe-down dismissal) and `FlyoutComponent` panels wrapping a `MenuComponent` into bottom sheets on phones without closing an underlying anchored flyout on sheet-scrim taps; scopes lifted `--ui-color-border` and `--ui-color-mark` inside drawers to `> *` so pinned drawers keep a calm outer border, and tightens drawer header and footer vertical paddings (`8 px` / `6 px`).

### Fixed

- **Pinnable drawer soft-navigation persistence and drawer/touch responsiveness:** restores persisted `ne.ui:<id>:pinned` state across soft navigation before `MenuGroupEngine` measures, auto-closes open modal drawers during soft page swaps, removes `content-visibility: hidden` re-layout stalls and backdrop double-tap delay on side drawers, defers `touchmove` `preventDefault()` past `6 px` swipe slop in `swipe-follow.ts`, and parallelizes stylesheet and ES module loading during soft navigation.
- **Hidden-tab (`0×0`), deferred `<template>`, and inactive-tab shortcut lifecycle hardening:** runs a shared `pre-paint-pass` on both initial boot and soft navigation, unifies lazy `<template>` mounting across `FlyoutComponent` and `DialogComponent` (`mountDeferredSurface` with synchronous root mutation flushes and unmounted-template `UpdateProcessor` patching), clears stale inline `TextAreaComponent` auto-grow height on `0×0` mounts until `ResizeObserver` reveals the tab, reapplies sticky `TableComponent` column pins on restored subtrees, gates inactive tab keyboard shortcuts via `TabRegionNames.TryGetTabKey`, and generalizes `LayoutClipReachRenderer` through `IWebComponentRenderer.GetClipReach` (`WebClipReach`).
