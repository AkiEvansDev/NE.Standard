# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.4

### Fixed

- Fixed live caret interactions, browser-restored form value reconciliation across reloads, and icon-only button square sizing and description detection across buttons, split buttons, multi-select triggers, flyout anchors, and field headers.
- Scoped side-drawer visibility transitions to active toggles, awaited deferred add-on stylesheets before revealing pre-paint surfaces (dialogs, flyouts, side drawers, tabs), and isolated menu-group unfold state.
- Fixed fold, expander, and side-drawer motion bugs (including overlay scrollbar wake after collapse and reduced-motion rules on range inputs), reduced expander and scrollbar layout churn, fixed zero-span linear progress share, and moved linear progress animations to `transform`.
