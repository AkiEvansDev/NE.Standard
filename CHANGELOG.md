# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 2.17.3

### Changed

- **Tightened anchored popup gap, Extensions preset rhythm, and quiet expander spacing:** lowers the anchored popup gap (`PopupGap`) from `4 px` to `2 px`, tightens vertical preset spacing across `UILayout.Stack` and `UIPage.Fold` (`12 px → 10 px`), `UIPage.Section`, `UIForm.Row`, `UIDialogs` (`Create`, `Fill`, `Form`, `Confirm`) and `.ui-field-expand-dialog__surface` (`16 px → 12 px`), `UIForm.Field` hints and section/form heading notes (`4 px → 2 px`), and quiet `ExpanderComponent` content top padding (`8 px → 6 px`).
- **Compact `16 × 16 px` field header actions, `2 px` quiet-glyph action rows, and `GlyphEdge` support for quiet `SelectComponent`:** aligns `.ui-input__header-action` onto a `16 × 16 px` box (`14 px` glyph, `--ui-glyph-inset: 0px`) flush with the field's right border and `2 px` clear above its top border, introduces a `2 px` gap across quiet-glyph action rows (`UILayout.Ends`, `UIPage.Drawer`, `UIPage.Header`, `UICard`, `UIDialogs.Header`, `UIButtons.Toolbar`, `.ui-tabs__actions`, `.ui-field-expand-dialog__actions`) so active toggle pills and hovered neighbors never touch edge-to-edge, and extends `GlyphEdge` (`.ui-stack-panel--glyph-start` / `--glyph-end` and `UIPage.IsQuietGlyph`) to uncaptioned and inside-captioned `SelectComponent` with `UISelectVariant.Quiet` (`6 / 8 / 12 px` across `Small / Medium / Large`).

### Fixed

- **Compound buttons, switchers, field action hosts, and hidden button state:** unifies `SplitButtonComponent`, button-mode `MultiSelectComponent`, `ThemeSwitcherComponent`, and `LanguageSwitcherComponent` onto the `24 / 32 / 40 px` (`Small / Medium / Large`) scale and fits them cleanly inside field leading/trailing action slots (`22 × 22 px` in `24 px` `Small` fields, `28 × 28 px` in `32 px` `Medium` fields), enforces `display: none` on `.ui-button[hidden]`, and aligns small icon close buttons (`.ui-field-expand-dialog__close`, `.ui-notification__close`) and `Large` quiet `SelectComponent` (`32 px`) with the control height scale.
