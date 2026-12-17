# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.1

### Added

- `UIDialogs.Heading`, `UIDialogs.BoundHeading`, `UIDialogs.Title`, and `UIDialogs.BoundTitle` presets, plus `IVisualComponent heading` overloads on `UIDialogs.Create`, `Fill`, `Content`, and `Header` that resolve `TitleId` automatically from the heading tree while keeping the close button pinned in column `24` on row 1.

### Fixed

- Kept `.ui-field-aligned` trailing ends flush right (`margin: 0 0 0 auto`) when an ends-wrap row wraps onto a second line instead of letting the field-aligned top-margin reset drop `margin-inline-start: auto`.
- Added geometric rounded-corner and resize-grip clearance to `OverlayScrollbarEngine`: keeps a `4 px` base end inset, pulls overlay scrollbar track bounds inward so the `6 px` pill's round cap stays clear of clipping rounded corners on the scroller and ancestors, and leaves `14 px` at the lower-right corner of resizable boxes (`resize !== "none"`) so the thumb neither covers `.ui-resize-dots` nor intercepts drag gestures.
