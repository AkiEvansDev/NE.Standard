# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.17.0

### Added

- **Declarative query-string binding (`[UIQueryParameter]`) and addressable tab strips (`SetAddressKey`):** binds `[RecursiveMember]` controller properties (`string`, `int`, `long`, `double`, `decimal`, `bool`, `Guid`, enums, and nullable value types) bidirectionally to URL query parameters across SSR, live SignalR updates (`ServerPageUIUpdate.QueryParameters` / `AddressHistory.mergeQuery` via `history.replaceState`), and same-route `Navigate`; and adds `.SetAddressKey(string?)` (`IAddressKeyComponent`) on `TabsComponent` and `TabsViewComponent` so controllerless tab strips read and replace `?key=<tabId>` on the client while stripping the address parameter before `IWebViewRenderCache` lookup so tab variants share one cached SSR body.

### Fixed

- **Dialog scroll-body vertical bleed and glyph-edge header/ends seam alignment:** adds `2 px` top and bottom inner bleed inside `.ui-dialog-scroll` (`UIDialogs.Create` and `UIDialogs.BoundCreate`) so trailing `SwitchComponent` rows do not trigger a `2 px` vertical scrollbar and `2 px` focus rings are not clipped at the scroll boundary; and widens adjacent framed-control seams (`4 px` → `8 px`) inside `.ui-header__actions` and `.ui-ends__end` while keeping `Ghost` icon-button clusters compact (`4 px`).
- **Lazy `<template>` mounting for closed `FlyoutComponent` panels:** renders closed `FlyoutComponent` panel bodies inside `<template data-ui-flyout-template>` at SSR and mounts them into `.ui-flyout__panel` on first open (`FlyoutInteractionEngine`), while keeping server property patches, item templates, collection updates, row menus, and HTML form ownership synced directly against unmounted `<template>` subtrees.
- **Sign-out unsaved-work fallback, HTML `<form>` ownership, and cross-host drag-handle grips:** releases unsaved-work tracking on `UIContext.SignOutAsync` even when `IUISessions` is not registered; discovers bound `FormId`s during SSR (`WebPageForms`), wires `form` attributes onto inner and companion inputs (`TemporalInput`, `MultiSelect`, `ColorInput`), and prunes unused `<form>` shells on the client; and renders `.ui-row__grip` handles when `DragKind` and `DragHandle` are configured for cross-host row dragging without intra-list `Draggable`.
