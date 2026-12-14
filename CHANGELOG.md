# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.20.2

### Changed

- **Asymmetric `64 KB` server-to-client inline value threshold (`WebOutgoingValues.LargeValueBytes`):** raises the outgoing value and collection-batch staging threshold from `8 KB` to `64 KB` while keeping client-to-server staging at `8 KB` beneath SignalR's `32 KB` `MaximumReceiveMessageSize` receive cap, eliminating extra `GET /_ne/values/{token}` HTTP round trips before `applyChanges` and `OpenDialogEffect` on `8–64 KB` payloads over LAN/Wi-Fi.
- **Single-round-trip pipelining for value commits and `settlesValue` commands (`EventPipeline`, `UICommandRequest`, `UIRuntime`):** pipelines `.OnChange`, `.OnEnter`, and package `settlesValue` commands directly behind `ValueBindingEngine.whenSent()` in the same turn instead of waiting for `ProcessChangeSetAsync` to answer first, while recording per-instance refused writes on `UIRuntime` so commands targeting a value the server turned down are still skipped cleanly.
- **Side drawer, anchored popup, and tablet wake-probe responsiveness (`SideDrawerEngine`, `anchored-popup.ts`, `WakeProbe`):** checks candidate drawer-switch layout visibility on clean styles prior to setting `data-ui-drawer-open`, memoizes confining-ancestor style checks per microtask turn across popup lifts, and lowers `WakeProbe` thresholds to `2 000 ms` hidden / `1 000 ms` timeout for faster recovery from half-open mobile/tablet sockets after wake.

### Fixed

- **Quiet debug logging for premature WebSocket disconnects (`WebUIHub.OnDisconnectedAsync`):** logs expected client transport disconnects without a close handshake (`WebSocketError.ConnectionClosedPrematurely`, `ConnectionResetException`, `OperationCanceledException`) as a single debug line without dumping an exception stack trace when mobile or tablet browsers suspend tabs.
