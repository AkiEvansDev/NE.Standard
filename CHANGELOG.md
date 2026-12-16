# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.21.0

### Added

- Unified instant-open surface loading for `UIDialog`, side drawers, and `FlyoutComponent`: `UISurfaceLoadingMode` (`Subtle` default | `Fresh`), `UIDialog.LoadingMode`, `UIDialog.OnOpen` / `OnOpenLiteral`, `UIDialog.BindSurfaceLoading` (plus `UIDialogs.BindSurfaceLoading<TSource>` expression overload), `FlyoutComponent.LoadingMode` (`SetLoadingMode`), `IVisualComponent.SurfaceLoading` (`SetSurfaceLoading` / `BindSurfaceLoading`), `OpenDialogEffect(dialogKey, loadingMode)`, `OpenDialogEffect.FromValue(...)`, and `ItemClickComponentExtensions.InteractBeforeItemClick`.
- `MultiSelectComponent.ChipOrder` (`UIMultiSelectChipOrder.Options` default | `UIMultiSelectChipOrder.Chosen`) and `SetChipOrder` to order chosen chips by option order (with free-text tags following) or strictly in the order chosen.
- `WebAssetDescriptor.ContentBytes` for binary in-memory web assets and `IWebMappedGlyphs` so icon packs subsetting their font at startup automatically include `MapUIGlyph` targets.

### Changed

- Externalized static per-language view metadata baselines into compact v2 Brotli/Gzip-precompressed immutable assets at `/_ne/views/{hash}.meta.json` (preloaded in `<head>` and LRU-cached across soft navigations), leaving only a small inline per-page delta in each HTML response.
- Deferred inactive `TabsComponent` pages and closed `UISideDrawers.Always` drawers into inert `<template>` elements until first shown (matching closed dialogs and flyouts) while still applying live server updates, and deferred scoped add-on stylesheets/scripts (`RequiredComponentTypes`) used solely inside inert templates until first open.
- Overhauled CSS selectors, style hooks, and responsive breakpoint fences across core stylesheets and plugin mixins (`ne-standard-ui.less`), and omitted dead `data-ui-context`, non-center `data-ui-align-h`, and default `surface-image-size` attributes.
- Enabled `TableComponent.ScrollFade` by default (`true`) and unified scroll-edge ground fades across popups, mobile sheets, tables, `ItemsViewComponent`, `TreeComponent`, and scrollers.
- Unified popup and menu surfaces to use background ground matched to host tiers with page-mark borders.
- Rebuilt `DemoApp` component pages with tabbed Examples / Options views, expanded all thirteen screens, upgraded design and mechanism views, and moved core's test projects and parity corpora into the public mirror.

### Fixed

- Improved popup scroll isolation, focus isolation, mobile sheet swipe handling, overlay scrollbars, virtualized items windowing, submenu docking, and search alignment.
- Fixed dialog exit transitions, mobile sheet scroll fades, horizontal table `ScrollFade`, and popup stacking/clipping when opened inside scroll-fade containers.
