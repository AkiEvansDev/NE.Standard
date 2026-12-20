# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.2

### Added

- `ICopyableInputComponent` (`SetCopyable(copyable: true, showNotification: true)`) on `TextInputComponent` and `TextAreaComponent` for a built-in copy button with the localized `UIStrings.NotificationCopied` (`"Copied."`) toast.
- `CopyToClipboardEffect.WithNotification(...)` (defaulting to `UIStrings.NotificationCopied`), `RequestNotificationPermissionEffect.WithDeniedNotification(...)`, and `UIIconButtons.CopyValue` / `UIIconButtons.CopyLiteral` presets.

### Changed

- Pre-warmed language-independent Web metadata baselines at startup, background-precompressed metadata and word payloads, cached remote client views and words (`RemoteUIClientSession`), parallelized shell and soft-navigation loads, gzip-compressed large staged values (`> 16 KB`), removed legacy v1 metadata serialization, and pruned unused text, badge, and static flat-menu DOM skeletons (`MenuComponent.SetSubmenuDepth(0..4)`).
- Updated NuGet dependencies (`Microsoft.AspNetCore.*`, `Microsoft.Extensions.*` to `11.0.1`, `Microsoft.Web.WebView2` to `1.0.4402.50`, `Microsoft.NET.Test.Sdk` to `18.13.0`, `Microsoft.CodeAnalysis.Analyzers` to `5.13.0`) and npm client toolchain (`typescript` `7.1.2`, `vite` `8.4.4`, `oxlint` `1.98.0`, `material-symbols` `0.51.0`).
- Updated `skills/ne-standard/` descriptions to cover `SetCopyable`, copy and notification-permission toasts, `MenuComponent.SetSubmenuDepth(0..4)`, and read-only `CodeInputComponent` search.

### Fixed

- Eliminated duplicate attach snapshots, passive flush latency, and held-value echoes; hardened runtime window, change-set, and row-key write gates, deferred surface asset manifest scoping, engine inertness checks, tab surface loader anchoring, and `TableComponent` overlay scrollbar clearance.
