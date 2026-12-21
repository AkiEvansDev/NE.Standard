# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.3

### Fixed

- Fixed deferred, nested, and shared-scope (`Root`/`Parent`-then-`Relative`) dynamic template collections across `NE.Standard.UI.Core`, `NE.Standard.UI.Client`, and `NE.Standard.UI.Web`: scope parameters now emit `null` wildcards in `dynamicParameters` so multi-level nested collections and item `Value` pushes update live DOM rows, `HeldCollections`, `PropertyStateStore`, and `UIClientPage` in place without replacing focused rows.
- Registered immutable initial item scopes for server-rendered rows inside deferred `<template>` surfaces before hydration updates apply, and held collection-sink updates on pre-paint surfaces awaiting deferred add-on bundles until mounted.
- Preserved ancestor-shared collections, sinks, and `PropertyStateStore` entries across inner row removals, `Reset`s, and same-template outer row redraws while purging dropped or variant-switched rows and refreshing `RowMenus`.
