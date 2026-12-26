# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 4.0.0

### Breaking Changes

- Split `NE.Standard.UI.Server` and `NE.Standard.UI.Web` namespaces and removed 2.x `[TypeForwardedTo]` shims: moved server transport options into `NE.Standard.UI.Server.Hosting` (`UIServerEndpointOptions`, `UIHubOptions`, `UIValueOptions`, `UIResponseCompressionOptions`, `UISessionHttpContextExtensions`), kept web-only options (`WebEndpointOptions : UIServerEndpointOptions`, `WebManifestOptions`, `WebServiceWorkerMode`) in `NE.Standard.UI.Web.Hosting`, and replaced `MapStandardUIWebAsync()` / `MapStandardUIServerAsync()` with synchronous `MapStandardUIWeb()` / `MapStandardUIServer()`.
- Renamed `WebNumberCulturePack` / `WebTemporalCulturePack` to `UINumberCulturePack` / `UITemporalCulturePack` under `NE.Standard.UI.Shell.Localization`, and removed `WebWireJson` and `WebTemporalPatterns` from `NE.Standard.UI.Web.Abstractions`.
- Removed the `ClientUIUpdate` base type (client updates carry `ClientValueUIUpdate` directly) and replaced reflection-based client-effect registration with source-generated `[UIClientEffect]` (`UIClientEffectGenerator`, diagnostic `NEUI019`).
- Removed legacy `UITestComponent`, `UITestRow`, `UITestDownload`, and `UITestCommandResult` wrappers from `NE.Standard.UI.Testing`; `UITestPage` and `UITestClient` now expose `NE.Standard.UI.Client` types directly.
- Overhauled built-in component contracts and fluent APIs: replaced `ImageInputComponent.Multiple` with `UIImageInputVariant.Tiles` and `UIImageInputVariant.Shelf`; renamed `ProgressComponent.ValueUnit` to `Unit`; made `IconComponent.Size` responsive (`UIResponsive<UISize>`); consolidated `OnClick*`, `OnRename*` / `Editable`, `Virtualized` / `BindSource`, and `SetHeaderActions` into shared contract extensions (`ClickableComponentExtensions`, `RenamableComponentExtensions`, `ItemsHostComponentExtensions`, `HeaderActionComponentExtensions`, `IFreeTextOptionsComponent`, `IHeaderActionComponent<T>`, `IViewValidatedComponent`); replaced `IUIExpandedFieldBuilder<T>` boilerplate with `UIExpandedFieldBuilderBase<T>`.
- Upgraded the browser plugin contract (`ne-standard-ui.d.ts`) to `ContractVersion = 5`: replaced `propertyPatchEngine`, `ownDescendants`, and `GlobalApi.registerStrings` with runtime-scoped `domOperations`, `collectionSinks`, `effects`, `events`, `motion`, `listen`, and `onDispose` on `PluginEngineContext`, added `componentTypes` gating on `GlobalApi.registerEngine`, removed `ValueConverterRegistration.name`, and aligned plugin Less tokens (`@ui-control-height-*`, `.ui-row-ground()`).

### Added

- `RecursiveCollection<T>.ReplaceAll` and `Sync` for key-preserving bulk collection synchronization.
- Context-scoped upload, download, and dialog helpers (`IUIContextUploadService` with `OpenFirstAsync` / `ReadBytesAsync`, `UIUploadedBytes`, and `IUIDialogService` / `IUIDownloadService` overloads).
- Self-submitting `SaveAsync` and `OnSubmit` form-scoping parity across the Web client, `NE.Standard.UI.Client`, and `NE.Standard.UI.Testing`.
- `SplitButtonComponent` `AddItems` / `BindItems` overloads, `TabItemComponent` `OnRemove*` / `OnRename*` overloads, `TabsViewComponent.AddTabMenuEntries(IEnumerable<MenuItem>)`, and `ITooltipComponent` / `IAccessibleNameComponent` support across switchers, navigation, pager, and grid-splitter components.
- `ownAttributes` and `ignoreInside` filters on `ObserveComponents` to prevent descendant DOM churn from waking unrelated client engines.

### Changed

- Inlined `UIUpdateDispatcher` answer/flush draining, pre-collapsed bulk crowded collection updates, and cut SSR row allocations.
- Cached compiled item template plans on the Web client, fenced table and row CSS custom properties, switched drag-bar motion to compositor transforms, and eliminated forced reflows in client scroll paths.
- Aligned the temporal picker Today/Now button to the left and removed the redundant calendar period caption.

### Fixed

- Fixed temporal picker Today/Now paging and range-selection state updates.
- Fixed `NE.Standard.UI.Desktop` window/shell control teardown races, `AccessibleName` fallbacks across text, switcher, and indicator renderers, and client scroll, expand, and virtualized height invalidation races.
- Fixed `UIUpdateDispatcher` `Sent` / `Dispose` serialization, bulk collection crowding edge cases, nested tree mounts, and polymorphic `ClientEffectJsonConverter` serialization edge cases.
