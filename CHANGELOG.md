# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 4.2.0

### Added

- **Resource-level authorization (`[UIResourceAuthorize]`) and route command filters**: added `UIResourceAuthorizeAttribute` for controller, view, and command resource authorization checks, and added route-level command filters (`UIRouteDefinitionBuilder.AddCommandFilter`, `UIRouteDefinition.CommandFilters`) evaluated alongside global and controller filters.
- **Command and sign-in rate limiting**: added `[UIRateLimit]` (`UIRateLimitAttribute`), `IUICommandRateLimiter` / `StandardCommandRateLimiter` (`UICommandRateLimitedException`), and `IUISignInAttemptLimiter` / `StandardSignInAttemptLimiter` (`UISignInAttemptOptions`, configured via `UISecurityOptions` and `UIApplicationBuilder`), with saturated-bucket protection and localized error strings.
- **Component gate contracts and session lifecycle listeners**: added `IEventGateComponent`, `IReadOnlyInteractiveComponent`, `IFormSubmittingComponent.SubmitsComponent` (plus client plugin `submitsComponent`), and `IUISessionStateListener` so components enforce read-only and toggle-gated events across server and client and session stores migrate or clear state on session rotation and eviction.
- **Generator diagnostics and `RecursiveMemberAnalyzer`**: added `RecursiveMemberAnalyzer` and diagnostics `NEUI020` (unsupported component property type), `NEUIR011` (unsupported recursive member type), and `NEUIR012` (recursive member hiding an observable base member).

### Changed

- **Unified scalar query reads and query term hashing**: consolidated scalar query parameter reads across navigation, `PushAddressEffect`, and `UIQueryParameterDescriptor`, and hardened `UIItemsQuery` term hashing and comparison.
- **Component `SetDefaults` and preset alignment**: aligned `SetDefaults` snapshot handling across built-in components (`TableComponent`, `KeyValueActionComponent`, and inputs), tightened row scope validation, and aligned extension presets (`UIDialogs`, `UILayout`, `UIPage`).

### Fixed

- **Server write gates, row scopes, and runtime compaction**: hardened server-side client write checks across `FileInputComponent`, `ImageInputComponent`, `CalendarComponent`, `PaneContainerComponent`, `ButtonComponent`, menu/row item gates, submenu scopes, visible-key checks, collection compaction, recursive ownership checks, and `UIRuntime` source write hold handling.
- **Web TypeScript runtime scoping, inert guards, and held drafts**: scoped virtualized drafts by host in `ValueBindingEngine`, guarded `field-expand`, cross-list interactions, action bars, context menus, popups, dialogs, lightbox, image crop, tree, tabs, validation, and refusal engines against inert states, hardened inbound update ordering and `attach-retry`, and fixed composite slot dynamic parameter scopes.
- **Client, Server, Desktop, Testing, and Generators**: migrated staged values across session rotations (`WebValueStagingStore`, `WebSessionAllowance`), added full-resync fallback for expired staged values in `RemoteUIClientTransport`, hardened `DesktopShellControl` download and lifecycle handling, refreshed instance navigation on query/address updates, fixed `UIClientEffectGenerator` incremental caching and generator nullability/escaping, and fixed `UITestApp` session store disposal.
