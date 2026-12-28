# Changelog

Each section below becomes the GitHub release body for that tag and is removed from this file after the release is cut; published history lives on the [Releases page](https://github.com/AkiEvansDev/NE.Standard/releases).

## 4.1.0

### Added

- **Three-level scrollable temporal calendar (`days` / `months` / `years`)**: redesigned the shared calendar across `DateInputComponent`, `DateTimeInputComponent`, `CalendarComponent`, phone `TimeInputComponent` sheets, and `DataGrid` temporal filters/editors into a Win11-style continuous row-scrolling `7 × 6` days and `4 × 4` months/years tape with equal pane height (`206 px` desktop, `254 px` sheet), shared `[Start] [End]` period switcher above range clocks, and decade/century `PageUp`/`PageDown` (`Shift+PageUp`/`Shift+PageDown`) navigation.
- **Card tooltips (`TooltipTitle`, `TooltipImage`, `TooltipImagePlacement`) and row-aware tooltip anchoring**: added `ITooltipComponent.TooltipTitle`, `TooltipImage`, and `TooltipImagePlacement` (`UITooltipImagePlacement.Start | Top` on `ITooltipModel` / `TextBaseItem`) switching `.ui-tooltip` into a cover-fitted `64 × 64 px` rounded-square thumbnail + plain-text heading + inline-markup body card (`Start` side-by-side up to `24rem`, `Top` centered stacked up to `18rem`) with safe URL validation, live attribute/language updates, `Select` trigger and `MultiSelect` chip forwarding, icon-only button `aria-label` fallback, plugin `DomNames` bindings (`tooltipTitle`, `tooltipImage`, `tooltipImagePlacement`), and automatic `top-start` cell/content alignment across `TableComponent`, `DataGridComponent`, `TreeComponent`, `KeyValueActionComponent`, and vertical `ItemsViewComponent` rows when `TooltipPlacement` is unset.
- **Composite row template configuration (`ConfigureDefaultRow`)**: added `RowItemsComponentBase.ConfigureDefaultRow(...)` across `TableComponent`, `DataGridComponent`, `TreeComponent`, and `KeyValueActionComponent`, stamping row-level `Tooltip*`, `ContextMenu`, `ShowContextMenu`, and `ActionBar` onto SSR and client-virtualized composite rows.
- **Inline context-menu `⋮` trigger (`IContextMenuButtonComponent.ShowContextMenuButton`)**: added `SetShowContextMenuButton(true)` across `MenuItemComponent` (`DefaultMenuItemTemplate`), `TreeNodeComponent`, `DefaultTextTemplate` (`ItemsViewComponent`), and `DefaultRowTemplate` (`TableComponent`, `DataGridComponent`, `KeyValueActionComponent`, `TreeComponent`) to render an always-visible trailing `⋮` button opening `ContextMenu` on click (placed inside the entry highlight box on menu items).
- **Sidebar `MenuComponent` pinned footer, divider, and variant template configurators**: added `MenuComponent.Footer` (`AddFooterItem`, `AddFooterItems`, `SetFooterItems`, `BindFooterItems`, `ConfigureFooter`), `SetShowFooterSeparator(true)`, `SetShowDivider(true)` (with symmetrical `8 px` padding and full-height side-region stretching), `SetPadding(...)`, and `ConfigureDefaultCheckTemplate` / `ConfigureDefaultSelectTemplate` / `ConfigureDefaultHeaderTemplate`.
- **Uniform `ConfigureDefaultTemplate` across collection hosts**: added `ConfigureDefaultTemplate(...)` to `SelectComponent`, `MultiSelectComponent`, `SearchComponent`, `RadioGroupComponent`, `BreadcrumbsComponent`, `ButtonGroupComponent`, `CommandBarComponent` (plus `ConfigureDefaultGroupTemplate`), and `TabsViewComponent`.

### Changed

- **Redesigned `NEGlyphs` face and expanded `UIGlyphs` to 212 icons**: rebuilt the embedded `NEGlyphs.woff2` icon font from Lucide stroked vectors alongside retained Material Symbols and framework-authored SVGs (`LICENSE-lucide.txt` bundled in `NE.Standard.UI.Web` and documented in `THIRD-PARTY-NOTICES.md`), expanding `UIGlyphs` (`ne-*` and plugin `glyphs.less`) to 212 glyphs.

### Fixed

- Aligned the temporal calendar header title flush left over the shared navigation rule, cleared the range end when selecting a new range start, and styled the Today cell with a frame outline only.
- Fixed the `after` drag-drop indicator and disabled opacity on rows with `ShowContextMenuButton`, and pruned flat `MenuComponent.Footer` depth in render output.
