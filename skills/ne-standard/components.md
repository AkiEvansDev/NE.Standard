# The components

Every component the framework and its add-ons ship. A built-in's page lists every property with its `Set*`/`Bind*`, its events
and its methods: `https://akievansdev.github.io/NE.Standard/components/<kebab-name>.html`, the name without `Component`
(`DateTimeInputComponent` is `date-time-input`). The index is https://akievansdev.github.io/NE.Standard/components/index.html,
with the item models and the enums on their own pages beside it.

## Layouts

- `ContainerComponent` - the 24-column grid: `SetColumn`/`SetRow`/`AddRow` (each track per breakpoint: `md:`…), a child's
  `SetPlacement`, `SetScrollbarAir`, `SetWrapEnds(true)` (intrinsic leading/trailing flex-wrap row that stays on one line while both fit and wraps the trailing child flush right only when horizontal room runs short).
- `StackPanelComponent` - children along one axis (`SetOrientation(Vertical, md: Horizontal)`) with `Spacing`; `GlyphEdge` (an end
  icon or quiet words on the edge), `FirstLineOnControl` (its first child's first line on a button's middle), `ControlOnTextLine`
  (centres a horizontal control row on a text role's line height), `FirstChildAsCaption`
  (its first child in a field's caption row: a label over a control).
- Layout values are responsive: `Orientation`, a button's or an input's `Size`, an items view's `LayoutType`, a grid's tracks,
  `HorizontalAlignment`/`VerticalAlignment` take per-breakpoint values. A control with no caption (a button, an untitled input, a
  switch, a button group, a panel of them) beside a field that is captioned itself (a titled input, a field switcher, a labelled
  panel, a field and its hint) stands level with its box automatically, in a non-wrapping stack running across or on a grid's row;
  never a card or a list, never beside a column of fields, never in a wrapping panel of your own - `UILayout.Row` does it itself
  (`AlignWithFieldBoxes`; `None` or an authored `Margin` opts out).
- `WrapPanelComponent` - children flowing onto further lines; `ItemMinWidth` keeps them in even columns.
- `ScrollContainerComponent` - scrolls its content either way; `SetScrollGroup` to scroll with another, `SetScrollFade(true)` for top/bottom edge fades while scrolled (`ItemsViewComponent` and `TreeComponent` opt into `SetScrollFade(true)` via ClearType-preserving ground-fade overlays, whereas `TableComponent` and `DataGridComponent` enable `ScrollFade = true` by default). Because a scrolling host is a scrollport (`overflow: hidden/auto` ignores `overflow-clip-margin`), pad inside (or on) a custom `ScrollContainerComponent` horizontally when a `GlyphEdge` band hangs a button past the edge or when `SwitchComponent` / `CheckboxComponent` (`::before` `inset: -2px -6px`) stands at `x = 0` (`UIDialogs.Create` / `Form` scroll bodies and unscrolled `ItemsViewComponent` hosts with both scrollbars disabled grant the `8px` reach automatically).
- `SurfaceComponent` - one framed region (fill, edge, radius, `SetShape(UIShape.Circle)`, `SetAspectRatio(UIAspectRatio.Square)` / `UIAspectRatio.Of(w, h)` / `UIAspectRatio.Auto()`, `UICornerRadius.Pill`; `OnClick`/`OnClickWithItemKey` makes it pressable, `OnClickShowImage`,
  `SetUrl` makes it a link; `SetClickable(false)` turns a click off; `BackgroundImage`, `BackgroundImageBlur`, `BackgroundImageDim` — `BackgroundImageDim` mixes `--ui-color-background` over the image so it adapts automatically to both Light and Dark themes; for a translucent reading column over a background-image surface in both themes, use a child `SurfaceComponent` with `SetSurface(UISurfaceStyle.Background)` and `SetBackground(UIThemeColor.Create(light.WithOpacity(factor), dark.WithOpacity(factor)))`).
- `CardComponent` - a surface with an optional header (`CardHeaderRegion`, `SetHeaderAction`/`SetHeaderActions`, `ShowHeaderSeparator` off by default) and footer band.
- `ExpanderComponent` - a header that folds its content; `ExpanderHeaderRegion` draws the header, and `SetHeaderAction`/`SetHeaderActions` places interactive controls outside `<summary>` at the far edge while expanded. `OnExpand`/`OnCollapse` (with
  bound or literal arguments: `OnExpandLiteral`/`OnCollapseLiteral`) on a person's fold, as on every `IExpandableComponent`.
- `AccordionComponent` - expanders of which one is open at a time.
- `CollapsiblePanelComponent` - a panel folding to an edge (a sidebar, a properties pane, a log) with its own switch; a press on
  it raises `OnExpand`/`OnCollapse`, a pushed `Expanded` neither.
- `FlyoutComponent` - a popup anchored to another component; its panel is named by the anchor's button unless `AccessibleName`
  names it, and closed flyout panels render inside an inert `<template>` and mount on first open; `IsOpen` two-way, `OnOpen`/`OnOpenLiteral` (shows the top-center three-dot wave via `SetLoadingMode(UISurfaceLoadingMode.Subtle | Fresh)` or `BindSurfaceLoading`), `OnClose` only for a person's dismissal (the anchor, a press outside, Escape), never the page's take-down.
- `GridSplitterComponent` - a dragged track boundary (`SetOrientation(UIOrientation.Horizontal, md: UIOrientation.Vertical)` supports cross-axis responsive splitters with per-tier `SetPlacement` and per-tier `SetColumn`/`SetRow`); `BindPosition` keeps the share in the controller.
- `PaneContainerComponent` - panes the reader moves between places by a grip; `AddPane`, `BindLayout`.

## Contents

- `TextComponent` - an icon, a title, a description and a badge, one line each unless told to wrap; `TitleType` is its role, `SetHeadingLevel(1..6)` renders `.ui-text__title` as `<h1>`–`<h6>`, and `SetRenamable(true)` / `BindRenamedTitle` / `OnRename` (or `UIText.Editable` / `.Editable(...)`) opens its title for inline editing on double click, `F2` or `RenameItemEffect(target)`.
- `ParagraphComponent` - text meant to be read, wrapping, `MaxLines`.
- `IconComponent`, `ImageComponent` (`SetShape(UIShape.Circle)`, `SetAspectRatio(UIAspectRatio.Square)` / `UIAspectRatio.Of(w, h)` / `UIAspectRatio.Auto()`, `OnClick`/`OnClickWithItemKey`, `OnClickShowImage`, `SetUrl` for pressable or linked avatars/thumbnails without a wrapper surface, and `SetLazy(false)` to omit `loading="lazy"` for off-screen drawer/popover thumbnails that should decode ahead of opening), `BadgeComponent` (`SetVariant(UIBadgeVariant.*)`, `SetColor(...)`, `SetFill(UIBadgeFill.Filled | Tinted | Outline | Dot)`), `SeparatorComponent`. A picture with no picture - no address, an empty one,
  one that fails - draws a glyph (`UIGlyphs.Person` in a circle, `UIGlyphs.Image` otherwise); `IconFallback`
  replaces it, and an image tries `FallbackSource` first.
- `LinkComponent` - an address the platform opens (only safe schemes survive).
- `StatusComponent` - a page's state in place of its content (not found, refused, failed); `UIPage.Status` builds it.
- `TimestampComponent` - a moment in the reader's zone and language, a day, a time or how long ago, kept current by the page.
- `FileTileComponent` - a file as a tile: glyph, name, size; `OnClickWithItemKey(command)` for a row's tile, `SetUrl` a link to the file. The same size in any
  other text is a `UIFileSize` phrase argument.
- `KeyValueActionComponent` - key/value rows with an optional trailing action (`KeyValueActionItem`), edited in place with `EnableEditing` (an unnamed value-input template is named by `Key.Title`); `UIDetails` builds lists.

## Actions

- `ButtonComponent` - `UIButtonVariant.Surface` by default; `OnClick`, `OnClickWithItemKey`, `OnClickShowingLoading`, `OnSubmit(formId, command)`,
  `OnSubmitShowingLoading(formId, command)`, `SetVariant(UIButtonVariant.*)`, `SetShape(UIShape.Circle)`, `SetBorderRadius(UICornerRadius.Pill)`, `SetShortcut`, `SetUrl` (the button's look on a link).
- `ActionComponent` - a full-width row that runs a command, with a chevron and a value; the row a list jumps to (`SetUrl`: a link).
- `SplitButtonComponent` - a main press and a menu at its end.
- `CommandBarComponent` - a toolbar of button items that folds what does not fit; a standard one is
  `UIStandardAction.Delete.ToButtonItem(id, variant, iconOnly)`, as `ToMenuItem(id)` is a menu's.
- `ThemeSwitcherComponent`, `LanguageSwitcherComponent` - the reader's theme and language, as a button (`ButtonVariant`, `Size`) or a
  field (`AsField()`, its box `Appearance`, `Size`).

## Inputs

All share `Value` (two-way), `Title` (the caption above), `SetHelp`, `SetHeaderAction`/`SetHeaderActions` (compact buttons on the `16 px` caption line without raising the title or pushing the field box down), the validation rules and `OnChange`/`OnBlur` (with bound
arguments, or literal ones: `OnChangeLiteral`/`OnBlurLiteral`). A field with a box
(`IFieldInputComponent`: text, number, select, date and time, file, colour, image) takes `Appearance`
(`UIInputAppearance.Filled`/`Outline`/`Underline`/`Ghost`); a checkbox, a switch, a radio group, a slider and a calendar have none.

- `TextInputComponent`, `TextAreaComponent` (both implement `ICopyableInputComponent` and support `SetCopyable(copyable: true, showNotification: true)` for a built-in copy button — trailing inside the row on `TextInputComponent`, on the caption line beside `SetExpandable` / `SetHeaderAction` on `TextAreaComponent` — with localized `UIStrings.NotificationCopied` toast; `TextAreaComponent` also takes `SetExpandable(expand => ...)` — `UIExpandedTextAreaBuilder`: `SetAppearance`, `SetWidth`, `SetShowButton` — + `ExpandFieldEffect` promoting the live area into a full-height modal dialog; inline `@`/`/` trigger suggestions and pill tokens via `AddTrigger`, `SetTriggerItems`/`BindTriggerItems` of `UITextTriggerItem`, `OnTriggerSearch`, `OnTriggerSelect` and `OnTriggerClick`), `NumberInputComponent`, `SliderComponent` (one value or a range; its value on `Step` from `Min`, 1 unless set, with a fixed-width value readout sized from `Min`/`Max`/`Step`, split start/end readouts on range sliders, and `RowFieldBox` auto-centering a horizontal `24 px` track row beside sibling field boxes).
- `CheckboxComponent`, `SwitchComponent`, `RadioGroupComponent` (`ItemMinWidth` stands its radios in even columns, as a wrap
  panel's children).
- `SelectComponent` (`SetVariant(UISelectVariant.Quiet)` renders a compact borderless `fit-content` trigger showing `Icon + Title` + chevron with `--ui-wash-hover` on hover/focus/open while keeping full option rows in a content-sized popup; non-windowed single-value selects automatically dim their value/placeholder and chevron to `--ui-disabled-opacity` while keeping the chevron visible and locking popup opening when `0` selectable options exist or `1` already-chosen option matches `Value`), `MultiSelectComponent`, `SearchComponent` (a select with a popup search field; `OnSearch` asks the server, and `SetAllowFreeText()` lets `Enter` in the popup search field commit a typed value not in `Options`; all three take in-field `AddLeadingAction`, `AddTrailingAction` and `SetTrailingAction` buttons or button-anchored `FlyoutComponent`s, with trailing actions standing inside the field before the rightmost divided chevron cell). A
  multi-select's `SetVariant(UIMultiSelectVariant…)` draws it as `Chips` (the default), `Badges` (each option its badge — compact `16 px` pills in the dropdown list and full `24 / 18 / 28 px` `6 px`-radius chips inside the trigger matching `Chips` geometry, defaulting uncoloured options and free-text tags to neutral `UIBadgeVariant.Surface`) or `Checkboxes` (a box per option in place, no list; `Orientation`/`Spacing`/`ItemMinWidth` as a radio group's;
  no free text or field actions) or `Button` (a compact button trigger with `ButtonVariant`, icon/title and an automatic chosen-count badge when `Value.Count > 0` that opens the multi-select popup and also fits in `TextInputComponent`/`TextAreaComponent` field actions; no free text or field actions of its own). `SetVariant` installs the variant's option template unless one of your own is set; `SetChipOrder(UIMultiSelectChipOrder.Options | Chosen)` orders chosen chips by the options list (`Options`, the default) or in selection order (`Chosen`).
- `DateInputComponent`, `TimeInputComponent`, `DateTimeInputComponent`, `CalendarComponent` (a three-level scrollable `days` / `months` / `years` calendar tape, popup or in place, for a day or a period; week starts on Monday regardless of culture unless `FirstDayOfWeek` overrides it).
  A period (`SetIsRange()`) keeps its ends `SetMinDistance(TimeSpan)` apart, as a range slider keeps its handles; a date's in whole days, a time's under a day.
- `ColorInputComponent` (`UIColorInputVariant`: `Field` by default, or `Swatch` via `SetVariant(UIColorInputVariant.Swatch)` / `AsSwatch()` for a compact `32 / 24 / 40 px` square trigger centred around the swatch without the text value) - a colour picked freely in an always-available picker (`#RRGGBB`, or `#RRGGBBAA` with `ShowOpacity` enabled by default and toggled via `SetShowOpacity(bool)`), with `ShowPalette` (`SetShowPalette(bool)`) optionally adding a palette tab and `Picker | Palette` switcher.
- `FileInputComponent` (`UIFileInputVariant`: `Row`, `Tiles` or `Shelf`, binding `SelectionId` or `SelectionIds`), `ImageInputComponent` (`UIImageInputVariant`: `Picture`, `Avatar`, `Inline`, `Tiles` or `Shelf`, binding `Value`/`SelectionId` or `SelectionIds`; both take `SetDropTarget(component)` / `SetDropTargetId(id)`) - upload on pick.

## Items

- `ItemsViewComponent` - a collection held whole, virtualized or windowed from a source (`BindSource`, `SetWindowSize`, `SetMaxWindowSize`), grouped, scrolled,
  laid out any way (`Vertical`, `Horizontal`, `Wrap`, `Accordion` — single-expand coordination and connected borders across visible `ExpanderComponent` rows); `SetTemplate`, `ConfigureDefaultTemplate` (supports `SetContextMenu(...)` + `SetShowContextMenuButton(true)` for a trailing `⋮` trigger), `AnchorToEnd` / `AnchorToEnd(smooth: true)`, `SetEndReserve(px)` (absorbing trailing headroom under streamed tail rows), `SetLoadingLook`, `SetShowEmptyTemplate(false)` (collapses the host root when empty so nested tag or attachment lists leave no parent gap).
- `TableComponent` - rows under a header (borderless outer frame by default on `Background`, restored via `SetBorderThickness(1)` or non-`Background` `Surface`; horizontal and vertical `ScrollFade` enabled by default, opt out of vertical fades via `SetScrollFade(false)`), a template per column (`AddTextColumn<TRow>(caption, r => r.Prop)` or custom template), row-level tooltips (`64 × 64 px` rounded-square card tooltips via `BindTooltipTitle` / `BindTooltipImage` / `SetTooltipImagePlacement(UITooltipImagePlacement.Start | Top)` / `BindTooltip`, aligning `top-start` to the hovered cell by default), `SetContextMenu(...)`, `SetActionBar(...)`, and trailing `⋮` triggers (`SetShowContextMenuButton(true)`) via `ConfigureDefaultRow(...)`, filters and sorts by rule, selection (`SelectionMode = Many` adds a leading checkbox column with `Shift+Click` range selection and a three-state select-all header box), row reordering and drag handles (`SetDraggable(true)`, `SetDragHandle(UIDragHandlePlacement.Start | End)` — `End` by default, `Start` pinned with a pinned first column); each row named by its
  header cell, the first captioned column or `SetRowHeaderColumn(key)`.
- `TreeComponent` with `TreeNodeComponent` - thin rows with a glyph and a title over `TreeNode` items; inline rename
  (`RenameItemEffect`), moves, per-kind or default `SetContextMenu(...)` with optional always-visible trailing `⋮` trigger via `SetShowContextMenuButton(true)`; for a small set or folders loaded as they open (`HasChildren` + `OnItemUnfold`), never virtualized.
- `PagerComponent` - the pages of a paged list (`SetPaging(true)` on its list).

Built-in item models: `TextItem`, `TextBaseItem`, `ButtonItem`, `MenuItem`, `TabItem`, `BreadcrumbItem`, `BadgeItem`,
`OptionItem`, `UIOptionValue`, `UIValueItem`, `FileItem`, `KeyValueActionItem`, `TreeNode`. Default templates draw them:
`DefaultTextTemplate`, `DefaultButtonTemplate`, `DefaultActionTemplate`, `DefaultMenuItemTemplate`, `DefaultTabItemTemplate`,
`DefaultBreadcrumbItemTemplate`, `DefaultFileTemplate`, `DefaultGroupTemplate`, `DefaultKeyTemplate`, `DefaultValueTemplate`,
`DefaultRowTemplate`, and `DefaultEmptyTemplate` for an empty list.

## Navigation

- `MenuComponent` with `MenuItemComponent` - navigation entries and nested submenus (`SetSubmenuDepth(0..4)` — pass `0` on flat bound menus to omit submenu templates; static `SetItems` auto-sizes from `0` to `4` based on nested submenus and `UIMenuItemKind.Select` entries), folding to icons or standing as a rail (`UIMenuDisplay.Rail`), with `SetPadding(...)`, optional content-facing border `SetShowDivider(true)` (symmetrical `8 px` padding), pinned un-searched bottom entries via `AddFooterItem`/`AddFooterItems`/`SetFooterItems`/`BindFooterItems`/`ConfigureFooter` + `SetShowFooterSeparator(true)`, template configurators `ConfigureDefaultTemplate` / `ConfigureDefaultCheckTemplate` / `ConfigureDefaultSelectTemplate` / `ConfigureDefaultHeaderTemplate` / `ConfigureSubmenu`, and optional always-visible trailing `⋮` context-menu triggers on entries via `SetShowContextMenuButton(true)` (paired with `SetContextMenu(...)`);
  its switch raises `OnExpand`/`OnCollapse`, a section of entries opening neither.
- `TabsComponent` with `TabItemComponent` and `TabCaptionComponent` - fixed pages under captions; `TabCaptionRegion` draws a caption, `AddAction(IVisualComponent)` / `AddTabAction(key, IVisualComponent)` place trailing controls (buttons, flyouts, or a `ButtonGroupComponent` mode switch) at the strip's end globally or per active tab, and `SetAddressKey("tab")` syncs the active tab with a URL query parameter without requiring a controller property.
- `TabsViewComponent` - document tabs over a collection, renamed in place (`RenameItemEffect`), with `SetAddressKey("tab")` for URL query synchronization.
- `BreadcrumbsComponent` with `BreadcrumbItemComponent` - the trail back. `StepsComponent` - numbered wizard steps over `TextItem`s, one current by `SelectedKey` and the ones before it completed, auto-switching from horizontal to vertical when container width runs short.
- `ButtonGroupComponent` - segments pressed flush, one current: a view's mode.

## Indicators

- `ProgressComponent` (linear or circular, `ShowValue` + `Unit`), `SpinnerComponent` (with no title or `AccessibleName`, it says "Loading"; `SetLoadingStyle(UILoadingStyle.Ring | UILoadingStyle.Dots)` on a spinner or any visual component, or globally via `theme.UseLoadingStyle(...)`).

## Add-on components

Each add-on ships a library package and a web renderer package (`services.Add*()` beside `AddStandardRenderers()`); its README in the NuGet cache is its full reference.

- CodeInput (https://github.com/AkiEvansDev/NE.Standard.UI.CodeInput, host `services.AddCodeInput()`): `CodeInputComponent` - code editor field (`UIInputAppearance.Filled` with `1px` border and card-grade corners and `UIInputTitlePlacement.Inside` integrated header band by default; `SetTitlePlacement(UIInputTitlePlacement.Top)` moves the caption row above the box; inline header title rename via `.Editable(c => c.FileName, renameCommand?)` or `SetRenamable(true)` + `BindRenamedTitle` + `OnRename*` + `RenameItemEffect` with a quiet pencil trigger beside the title inline and in the expanded dialog; `SetLanguage(UICodeLanguages.Json)`, `SetRows` (overlay scrollbars reserve bottom/trailing room automatically without an extra row), `SetScrollFade`, `SetCopyable(copyable: true, showNotification: true)` (`ICopyableInputComponent`, localized toast by default), `BindValue`, `OnSave`/`OnSaveLiteral` on `Ctrl+S`, `OnImageUpload`/`OnImageUploadLiteral`, `SetHeaderAction`/`SetHeaderActions`, `SetSearchButtonVisibility` (`UICodeSearchButtonVisibility`: `Touch` by default when enabled, `Always`, `Hidden`; Find works on read-only editors too while keeping Replace disabled), full-height modal expansion via `SetExpandable(expand => ...)` — `UIExpandedCodeInputBuilder`: `SetLineNumbers`, `SetWrapLines`, `SetScrollFade`, `SetStatusBar`, `SetFormatBar`, `SetSearch`, `SetSearchButtonVisibility`, `SetMultiCaret`, `SetCompletions`, `SetAppearance`, `SetWidth`, `SetShowButton` — and `ExpandFieldEffect`, inline completions via `AddCompletion`/`SetCompletionItems`/`SetCompletionTriggers`, custom styles via `SetMarkStyle`/`AddSpanStyle`/`AddTokenStyle`, find/replace); `MarkdownDisplayComponent` - formatted Markdown display (`SetMarkStyle`, `AddSpanStyle`, `AddTokenStyle`).
- DataGrid (https://github.com/AkiEvansDev/NE.Standard.UI.DataGrid, host `services.AddDataGrid()`): `DataGridComponent` - typed table (borderless outer frame by default on `Background`, restored via `SetBorderThickness(1)` or non-`Background` `Surface`, with horizontal and vertical `ScrollFade` enabled by default; `AddTextColumn`, `AddEnumColumn<T>`, `AddNumberColumn`, `AddMoneyColumn`, `AddDateColumn`, `AddBooleanColumn`, `AddColumn<TRow>`, `AddEditableColumn<TRow, TInput>`, `AddFilter<TRow>`, sorting, editing, paging, intra-grid and cross-host row drag/drop via `SetDraggable`/`SetDragKind`/`SetDragHandle(UIDragHandlePlacement.Start | End)`/`OnDrop`, totals, `UIDataGridCsv.WriteAsync` export); `DataGridCellComponent`; `DataGridFilterComponent`.
- Charts (https://github.com/AkiEvansDev/NE.Standard.UI.Charts, host `services.AddCharts()`): `LineChartComponent`, `AreaChartComponent`, `BarChartComponent`, `PieChartComponent`, `ShareBarComponent` (`SetLegendColumns`), `ScatterChartComponent`, `RadarChartComponent`, `SparklineComponent`, `GaugeComponent` over keyed collections (`BindItems`, `SetX`, `SetXAxis(UIChartAxis.Time(...))`, `SetSeriesPath`, `SetValuePath`, `AddSeries`, `UIChartAxis.AsContent`, `UIChartSeries.AsContent`, `SetHideEmptySeries`, `OnPointClick`, `OnWindowChange`).
- Graph (https://akievansdev.github.io/NE.Standard.UI.Graph, host `services.AddGraph()`, `AddGraphFiles(new UINodeFiles { BasePath = ... })`, `AddGraphImages()`): every canvas implements `IBorderedComponent` (`SetBorderThickness`/`SetBorderRadius`/`SetBorderColor`, auto-squaring outer corners to `0` when unframed or stroked on one side alone for full-bleed sheets); `NodesComponent` (`SetCatalog`/`BindCatalog`, `UINodeCatalog.FromTypes`, `UINodeRuns`, `UINodeKinds.Common`/`UINodeKinds.Files`, `SetPinChoices`/`BindPinChoices`, `SetMaxFileSize`/`BindMaxFileSize`, `UINodePin.MaxFileSize`, `SetNodeCornerRadius`/`BindNodeCornerRadius` for node/group corners, `Add*MenuEntries`/`Remove*MenuEntries`, `OnSave`/`OnSaveLiteral`, `OnRun`/`OnRunLiteral`, `OnImageUpload`/`OnImageUploadLiteral`, `OnMenuEntry`, `OnNodeClick`, `OnStop`/`OnStopLiteral`, plus `CalculatorNodes.Kinds` and `ImageNodes.Kinds`/`ImageNodes.FileKinds`/`IUINodeImageStore`); `NodesParametersComponent` (`SetCanvas(canvas)`, `ISurfaceComponent` + `IBorderedComponent`); `LayeredGraphComponent` (`UIGraphNode`); `ProductionGraphComponent` (`UIProductionEntry` `Image`/`Icon`, `UIResource`, `UICraft` `Workers`, `UIProductionPlanner`).
- Icons (https://github.com/AkiEvansDev/NE.Standard.UI.Icons, host `services.AddMaterialWebIcons(names...)` / `MaterialIconStyle`, `MapUIGlyph`): `MaterialIcons` names for every icon property.
