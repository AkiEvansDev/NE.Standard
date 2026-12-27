# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 4.0.1

### Fixed

- Waited for `DOMContentLoaded` in `WebUIRuntime` whenever `domContentLoadedEventStart` has not yet fired (including `document.readyState === "interactive"`), ensuring deferred and module plugin scripts finish registering before the runtime attaches.
- Held in-flow side-region track width while measuring horizontal `CollapsibleEngine` folds and forced `--ui-visibility-motion: 0s` on folding content to prevent `1fr` content-column reflows and descendant visibility transitions on close.
- Eliminated hover churn and forced reflows when closing side drawers (`pointer-events: none` on hidden drawers, deferred focus/teardown ordering, and conditional inline transform cleanup) and awaited closing drawer slides before swapping soft-navigation documents.
