# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.22.0

### Added

- `ContainerComponent.WrapEnds` (`SetWrapEnds`) for intrinsic leading/trailing flex-wrap rows that stay on one line while both sides fit and wrap the trailing block flush right onto a second line only when horizontal room runs short (`WebAttributes.EndsWrap`, `data-ui-ends-wrap`).
- `StackPanelComponent.ControlOnTextLine` (`SetControlOnTextLine`) to centre a horizontal row of controls vertically on a `UITextType` role's line height per breakpoint (`WebClassNames.StackPanelOnLine*`), alongside public `WebClassNames.StackPanelLineOn*` constants for `FirstLineOnControl`.
- Plugin Less contract mixins `.ui-ends-wrap()`, `.ui-ends-wrap-start()`, and `.ui-ends-wrap-end()` in `Client/plugin/ne-standard-ui.less`, plus the client-side `EndsWrapEngine` to clear single-row vertical alignment hooks (`AlignWithFieldBoxes`, `FirstLineOnControl`, `ControlOnTextLine`, pinned row-1 siblings, and collapsed sides) whenever an ends-wrap row wraps.

### Changed

- Switched `UILayout.Ends`, `UIPage.Header` (`Page`, `Pane`, `Strip`), `UIPage.Heading`, `UIPage.Drawer`, `UIDialogs.Header`, `UIMessage`, and `CardComponent` headers from viewport `< md` stacking to intrinsic width-based ends wrapping (`WrapEnds` / `.ui-ends-wrap()`), while keeping compact icon and untitled-toggle strips single-row in `Page` and `Strip` headers and pinning system chrome (`Pin`, `Close`) in column `24` on row 1 of drawers and dialog headers.
- Kept `CommandBarComponent` on a single overflowing line (`StripFitter` `«…»`) below `md` as well instead of forcing `flex-wrap: wrap`, unless `Wrap = true` is explicitly authored.
