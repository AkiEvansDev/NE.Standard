# Presets, Browser Interactions, and Client Effects Reference

Full guides:
- https://akievansdev.github.io/NE.Standard/extensions.html
- https://akievansdev.github.io/NE.Standard/interactions-and-effects.html

## Presets (`NE.Standard.UI.Extensions`)

Always use a preset before assembling raw containers, margins, or font sizes by hand.

| Preset Class | Key Methods & Purpose |
| --- | --- |
| `UIPage` | `Header`, `BoundHeader` (`UIHeaderSize`, `header.InColumn(width)`), `Drawer`/`BoundDrawer` (full-height side-drawer panel with fixed header, pin/close actions, scrolling body, and optional footer), `Section`/`BoundSection`, `Heading`/`BoundHeading`, `Fold`/`BoundFold`, `Labelled`/`BoundLabelled`, `Band` (`band.InPanesList()`), `Column(UIColumnWidth.Reading \| Form \| Wide)`, `Banner`, `Empty`/`BoundEmpty`, `Outcome`/`BoundOutcome`, `Status`/`BoundStatus` |
| `UILayout` | `Stack` (`spacing = 10`), `Row` (auto-aligns button/control boxes with titled field boxes), `Columns`, `Split`, `Sidebar`, `Board`, `Ends` (start + trailing controls; quiet icon buttons, switchers and `UISelectVariant.Quiet` selects hang flush with row edges and use `2 px` box spacing with `--ui-glyph-inset` seam compensation beside framed controls and `8 px` between non-quiet pairs, while wide trailing controls — worded buttons, field inputs, button groups, pagers and nested rows — stay on one line while they fit and wrap flush right onto a second line only when horizontal width runs short at any viewport or narrow host), `Panes` / `InPanesList` (master/detail layout bound to `UIPanesState` with optional `UIBindingScope` — `ShowDetail()`, `ShowList()`, `ShowNothing()`, `DetailInFront`, `Chosen`, `Stacked`, `ListVisibility`/`DetailVisibility`/`PlaceholderVisibility`, `PanesListVisibility`/`PanesDetailVisibility`/`PanesPlaceholderVisibility`, `Share`, `SeedShare`, `ShareChanged`; pass `stacked: true` on `UILayout.Panes` and `new UIPanesState(stacked: true)` to switch in a single column at every breakpoint) |
| `UIButtons` | `Surface` (default button variant), `Primary`, `Accent`, `Danger`, `Ghost`, `Outline`, `Link` (accepts text or `UIStandardAction`), `Icon` (`.BindIcon(path).BindTooltip(path)`), `Pair` (primary + cancel), `Toolbar` |
| `UIIconButtons` / `UIMenuItems` | `Add`, `Attach`, `Back`, `Cancel`, `Close`, `Copy` (plus `UIIconButtons.CopyValue(target, showNotification = true)` / `CopyLiteral(text, showNotification = true)` wiring `CopyToClipboardEffect` + localized `UIStrings.NotificationCopied` toast), `Delete`, `Done`, `Download`, `Duplicate`, `Edit`, `Filter`, `Menu`, `More`, `New`, `Open`, `Pin`, `Redo`, `Refresh`, `Remove`, `Rename`, `Save`, `Search`, `Send`, `Settings`, `Share`, `SignOut`, `Stop`, `Undo`, `Unpin`, `Upload` (`UIStandardAction.ToMenuItem(id)`, `ToButtonItem(id, variant, iconOnly)`, `ButtonVariant(variant)`, `ButtonInk(variant)`) |
| `UIText` | `Display`, `Title`, `Subtitle`, `Body`, `Caption`, `Label`, `Note`, `Paragraph`, `Editable`, `Quote`/`BoundQuote`, `Person`/`BoundPerson` (`UISize.Small \| Medium \| Large`), `WithBadges`/`BoundWithBadges`, plus `TextPresetExtensions` (`AsDisplay`, `AsTitle`, `AsSubtitle`, `AsBody`, `AsCaption`, `AsOverline`, `Muted`, `Editable`) |
| `UIForm` | `Field(input, hint?)`, `BoundField`, `Row(fields...)`, `Composer(textArea, attachments?, banners)` (keeps actions on one row beside the text by default; on a phone with many tools, fold secondary tools into `UIIconButtons.More()` or call `SetActionsBelow(UIResponsiveTier.Md)` without `inField` to place all buttons including Send on a hairline-free row below the text) |
| `UIDetails` | `List`, `Row`, `Amount`/`BoundAmount`, `Total`/`BoundTotal` |
| `UICard` | `Create`/`BoundCreate`, `Centered` |
| `UIMessage` | `Create`/`BoundCreate`, `Info`, `Success`, `Warning`, `Danger` |
| `UIDialogs` | `Create`/`BoundCreate` (`width: UIColumnWidth.Form \| Reading \| Wide` caps wide editor forms; automatically wraps `content` in a `ScrollContainerComponent` with `ScrollFade = true`, `2px` vertical bleed room and `8px` horizontal bleed room — do **not** wrap normal scrolling forms in an extra `ScrollContainerComponent`), `Fill`/`BoundFill` (full-height `Height = UILayoutLength.Fill()` dialog whose `Width` is `UILayoutLength.Fill()` unless `width: UIColumnWidth` caps it, placing `Header` in an `Auto` row and self-scrolling `content` such as `CodeInputComponent`, `TextAreaComponent`, `TableComponent`, `DataGridComponent` or a `Graph` canvas directly in a `Star(1)` row with no outer `ScrollContainerComponent`), custom `IVisualComponent heading` overloads on `Create`/`Fill`/`Content`/`Header` paired with `Heading`/`BoundHeading` (title + inline controls beside the title while keeping `×` pinned on row 1) and `Title`/`BoundTitle` (named `TitleId(key)` title component for custom descriptions, inline rename, or panes), `Header`/`BoundHeader`, `Content`/`BoundContent`, `Form`/`BoundForm`, `Confirm`/`BoundConfirm` (every `Bound*` overload also accepts `UIBindingScope`), `CloseButton(key, action)`, `TitleId(key)`, plus `UIDialog.BindSurfaceLoading` |
| `StatePresetExtensions` | `ShownWhen`, `HiddenWhen`, `EnabledWhen`, `DisabledWhen` (target reacts to source component value in browser) |
| `ResponsivePresetExtensions` | `ShownFrom(breakpoint)`, `ShownBelow(breakpoint)` |
| `FieldExpandExtensions` | `SetWidth(UIColumnWidth)` (sizes a `SetExpandable` modal dialog to a preset column width) |

## Browser-Side Interactions (`Interact*`)

Interactions execute in the browser without a server round-trip:
- **Call on the target, pass the source**:
  `targetButton.EnabledWhen(sourceInput)` or `targetPanel.ShownWhen(toggleSwitch, true)` or `targetButton.DisabledWhen(sourceInput, "locked")`.
- General property rule:
  `target.Interact(sourceComponentOrId, sourceProp, targetProp, UIComparisonOperator.Equal, compareValue, whenTrue, whenFalse)`.
- Live value mirror: `target.InteractCopyValue(sourceComponentOrId, targetProp)`.
- Event-driven rules & effects: `InteractBefore`/`InteractAfter(eventName, targetPropOrEffect, ...)`, `InteractBeforeClick`/`InteractAfterClick`, `InteractBeforeItemClick`, `InteractOnHoverStart`/`InteractOnHoverEnd`, `InteractOn(eventName, targetPropOrEffect)` (events from `EventNames`; `InteractOn` cannot share an event with a server command on the same source — pair a frame-0 dialog open with a server load command via `InteractBeforeClick(new OpenDialogEffect(key, UISurfaceLoadingMode.Fresh))` or `InteractBeforeItemClick(...)`).
- Busy states (never use a manual controller `IsBusy` property for a single command!):
  - `button.OnClickShowingLoading(nameof(Controller.Save))`
  - `button.OnSubmitShowingLoading("formId", nameof(Controller.Save))` (`OnSubmitShowingLoadingLiteral` with literal arguments)
  - `otherComponent.ShowLoadingDuring(sourceId, EventNames.Click)`
- Per-item client effect on a menu/bar/list without a server trip:
  - `menu.OnItemClick("copy", CopyToClipboardEffect.ValueOf(codeComponent).WithNotification())` (or `OnActionClick(key, effect)`)
  - `menu.OnItemClick("phrases", InsertTextEffect.CurrentItemValue(composerId))` (matches any dynamic sub-entry under submenu `"phrases"` and inserts `MenuItem.Value` or its shown title into an `ICaretFieldComponent`)
  - `rowTemplate.InteractOnRow(EventNames.Click, "open-dialog", new OpenDialogEffect("details"))`

## Client Effects (`ClientEffect`)

Returned from `[UICommand]` via `UICommandResult.Ok([effect])`, pushed via `Context.SendEffectsAsync`, or triggered from interactions (`CanRunInInteraction`; `ClientEffectKinds` lists built-in kinds and custom `ClientEffect` subclasses register via `[UIClientEffect("kind")]`; every targeted effect accepts a `UIComponentReference` instance or string ID, and misused targets report `DevelopmentReportEffect` in Development):
- Navigation & URL: `NavigateEffect(url)`, `NavigateBackEffect(fallbackUrl)`, `ReplaceAddressEffect(parameters)`, `PushAddressEffect(parameters)` (query/fragment-only updates use `ReplaceAddressEffect`/`PushAddressEffect`/`ScrollToEffect`, never `NavigateEffect`), `ConfirmLeaveEffect(target)`.
- Focus & Scroll: `FocusEffect(target)`, `ScrollToEffect(target)`, `ScrollEffect(target, position)`, `ScrollToItemEffect(list, itemKey)`.
- Dialogs & Toasts: `OpenDialogEffect(key)` / `OpenDialogEffect(key, UISurfaceLoadingMode.Fresh)` / `OpenDialogEffect.FromValue(source, dialogKeys, loadingMode)`, `CloseDialogEffect(key)` (`RaisesClose = true` triggers `UIDialog.OnClose`; `UIDialogs.CloseButton(key)` does this automatically), `ShowNotificationEffect(message, style)`, `ShowSystemNotificationEffect(title, body)`, `RequestNotificationPermissionEffect()` (`.WithDeniedNotification(message, tone = UIColorStyle.Warning)` shows a toast when browser permission is denied; accepts `string` or `UIPhrase`).
- Editing & Clipboard: `CopyToClipboardEffect.Literal(str)` / `CopyToClipboardEffect.ValueOf(target)` (silent by default; `.WithNotification(tone = UIColorStyle.Info)` shows the localized `UIStrings.NotificationCopied` toast after copying, or `.WithNotification(message, tone)` for custom `string`/`UIPhrase`; prefer `SetCopyable()` on `ICopyableInputComponent` fields or `UIIconButtons.CopyValue`/`CopyLiteral` for standard copy buttons), `InsertTextEffect.Literal(target, text)` / `InsertTextEffect.CurrentItemKey(target)` / `InsertTextEffect.CurrentItemValue(target)`, `RenameItemEffect(target)` / `RenameItemEffect(host, itemKey)` / `RenameItemEffect.Of(rowTarget, rowKeys...)` (use `RenameItemEffect.Of` when addressing an inline-renamable component inside a row template with dynamic row keys; requires writable `.BindRenamedTitle(...)` on target/host), `DiscardFormEffect(formId)`, `OpenPickerEffect(fileInput)`, `ExpandFieldEffect(target)` (opens an `IExpandableInputComponent` `SetExpandable` modal dialog), `ShowImageEffect(url)` / `ShowImageEffect.Of(target)` / `ShowImageEffect.AmongRows(rowPicture)`.
- Session & Theme: `SetThemeEffect(mode)`, `SetThemeColorsEffect(UIThemeColors.Create(primary, accent))`, `SetLanguageEffect(lang)`, `DownloadFileEffect(url, fileName)`, `AnnounceEffect(message)`.
