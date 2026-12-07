---
name: ne-standard
description: The map of NE.Standard, the server-driven UI framework for .NET (packages NE.Standard.UI*), with the API that carries each capability, agent-optimized modular references, and links to the live documentation. Use it whenever you write or change an application on NE.Standard - a view (UIViewBase), a controller (UIControllerBase, [RecursiveMember], [UICommand]), a binding, a component, a preset (UIPage, UILayout, UIButtons, UIForm, UIDialogs...), an interaction or a client effect, a dialog or a toast, a list or a windowed item source, a route or a navigation, sign-in and [UIAuthorize], uploads and downloads, words and languages, the theme, the web host, an add-on (icons, CodeInput, DataGrid, Charts, Graph), or a test with NE.Standard.UI.Testing. Read it before writing a helper, a component, a layout or a workaround of your own - the framework very likely has it already.
---

# NE.Standard: what the framework already has

A second way to do something the framework does is a defect: before writing a helper, a layout, a busy flag, a dialog or a
JavaScript snippet of your own, find it here. Every line names the real API and the reference or guide page that explains it.

**Where the details are**

- **Modular references in this skill** — focused, agent-optimized references beside this file (read only the module for your task):
  - [references/views-and-layout.md](references/views-and-layout.md) — `UIViewBase`, regions, 24-column responsive grid, dialogs, shortcuts, links, and surface/card rules.
  - [references/controllers-and-binding.md](references/controllers-and-binding.md) — `UIControllerBase`, `[RecursiveMember]`, `RecursiveCollection<T>`, `[UICommand]` arguments, bindings, validation, and forms.
  - [references/items-and-windowing.md](references/items-and-windowing.md) — `ItemsViewComponent`, `TableComponent`, `TreeComponent`, item templates, filtering/sorting, and `UIItemSourceBase<TItem>` windowing.
  - [references/presets-and-interactions.md](references/presets-and-interactions.md) — `NE.Standard.UI.Extensions` (`UIPage`, `UILayout`, `UIButtons`, `UIIconButtons`, `UIMenuItems`, `UIText`, `UIForm`, `UIDetails`, `UICard`, `UIMessage`, `UIDialogs`), browser-side `Interact*` rules, and `ClientEffect`s.
  - [references/hosting-security-and-testing.md](references/hosting-security-and-testing.md) — `UIStartupBase`, `WebStartupBase`, routing, `[UIAuthorize]`, sessions, uploads/downloads, localization (`UIPhrase`), theming, and `UITestApp` / `UITestPage`.
  - [components.md](components.md) — the full catalogue of built-in and add-on components (`CodeInput`, `DataGrid`, `Charts`, `Graph`, `Icons`).
- **Live documentation site (GitHub Pages)** — fetch with your web/URL reader tool when you need the full prose guide or a component's complete property/event table:
  - Guides index: `https://akievansdev.github.io/NE.Standard/` (`getting-started.html`, `packages.html`, `views.html`, `controllers.html`, `binding.html`, `interactions-and-effects.html`, `extensions.html`, `items.html`, `dialogs-and-notifications.html`, `routing.html`, `security.html`, `files.html`, `localization.html`, `theming.html`, `design.html`, `web-hosting.html`, `testing.html`, `addons.html`).
  - One page per built-in component, item model, value type, and enum:
    `https://akievansdev.github.io/NE.Standard/components/<kebab-name>.html` (`TextInputComponent` is `text-input`; index at `https://akievansdev.github.io/NE.Standard/components/index.html`).
  - Graph add-on site: `https://akievansdev.github.io/NE.Standard.UI.Graph/` (components at `https://akievansdev.github.io/NE.Standard.UI.Graph/components/<kebab-name>.html`).
- **Exact signatures of the version you build against** are in the packages themselves: every package ships its XML docs and
  README in the NuGet cache, `~/.nuget/packages/<package id, lower case>/<version>/lib/net11.0/<Package.Id>.xml` and
  `.../<version>/README.md` (the version is the one in the project's `Directory.Packages.props`). Grep the XML for a member
  (`M:NE.Standard.UI.Extensions.UILayout.Panes`) instead of guessing an overload.
- When an API here and the package disagree, the package wins: this map follows the framework's newest release.

## The model

You write a **view** (a component tree in fluent C#) and a **controller** (an observable object graph with commands). The
framework compiles the pair once, renders it, and keeps the page and the controller in sync both ways over SignalR. The client
holds no application state and decides nothing; state survives a reload exactly when it is in the controller.

- An application is a class library on the platform-free packages (views, controllers, routes, words, services) plus a web host
  project that only hosts it: [getting-started.html](https://akievansdev.github.io/NE.Standard/getting-started.html).
- **Every package brings its namespaces as global usings** - an explicit `using` of one fails the build (IDE0005 under
  warnings-as-errors). `NEStandardUIImplicitUsings=false` turns them off. Package author namespaces (compiled view, web render
  contracts, renderer foundation) are not global: [packages.html](https://akievansdev.github.io/NE.Standard/packages.html).
- Library: `NE.Standard.UI` (engine, built-in components, generators), optional `NE.Standard.UI.Extensions` (presets),
  `NE.Standard.UI.Testing` in the test project. Host: `NE.Standard.UI.Web` + `NE.Standard.UI.Web.Renderers`. An add-on is the
  same two halves. `dotnet list App package --include-transitive` must show no `NE.Standard.UI.Web*` in the library.

## Startup and the hosts (Web, Desktop, Server)

- `AppStartup : UIStartupBase` - `ConfigureServices(services)` for the application's services, `ConfigureApplication(application)`
  for routes and options.
- **Web host (`NE.Standard.UI.Web` + `NE.Standard.UI.Web.Renderers`)**: `AppWebStartup : WebStartupBase<AppStartup>` - `services.AddStandardRenderers()` and each add-on's
  `Add*()`. `Program.cs`: `WebStartupBuilder.Configure<AppWebStartup, AppStartup>(builder.Services)`, then `app.UseStandardUIResponseCompression()`, `app.UseStaticFiles()`,
  `app.UseRouting()`, `await app.MapStandardUIWebAsync()` - in that order, never `MapStaticAssets()`.
- **Windows Desktop host (`NE.Standard.UI.Desktop` + `NE.Standard.UI.Web.Renderers`, `net11.0-windows`)**: `AppDesktopStartup : DesktopStartupBase<AppStartup>` - `ConfigureServices(services)` registers `services.AddStandardRenderers()` and any web add-on `Add*()`, `ConfigureHost(options)` configures `DesktopHostOptions` (`Mode = DesktopHostMode.InProcess | Remote`, `ServerUri`, `WindowTitle`, `Icon`, `AppUserModelId`, `WebRootPath`, `DownloadMode = DesktopDownloadMode.SaveDialog | Directory`). `[STAThread] Program.Main(args)` calls `DesktopStartupBuilder.Run<AppDesktopStartup, AppStartup>(args)` (supports `--server=<url>`, `--route=<path>`, `--icon=<path>`, `--devtools`, applies the default `NE` `.ico` unless overridden, bridges `ShowSystemNotificationEffect` to native Windows Toast notifications with `Minimized || !IsActive` off-screen visibility, epoch-isolated callbacks, and `bringTo` route navigation + window restore on click, and in `InProcess` mode runs `WebView2` over a single HTTPS `HTTP/2` loopback endpoint gated by a per-port `HttpOnly` cookie with `InMemoryWebViewRenderCache`, `4 GB` default file limits, zero-copy local file uploads, and claim-before-dialog atomic disk downloads).
- **API-only Server host (`NE.Standard.UI.Server`)**: `AppServerStartup : UIServerStartupBase<AppStartup>` with `UIServerStartupBuilder.Configure<AppServerStartup, AppStartup>(builder.Services)` and `await app.MapStandardUIServerAsync()` — exposes `/_ne/view`, `/_ne/hub`, `/_ne/files`, `/_ne/content`, `/_ne/values`, `/_ne/words` and `/_ne/session/key` for remote C# clients without HTML rendering or Web assets.
- `UIApplicationBuilder`: `Route`, `SignInView`, `ForbiddenView`, `NotFoundView`, `ErrorView`, `SetIcon`, `SetNoIcon`, `ConfigureSecurity`,
  `ConfigureSessions`, `ConfigurePersistence`, `ConfigureErrorHandling`, `ConfigureLogging` (`UILoggingOptions`, `UIConsoleLogOptions`, `UIFileLogOptions` — `logging.UseFile(...)` for rolling file logs with `Retention` and `CleanupInterval`, plus default `[HH:mm:ss.fff] [LVL]` 24-bit ANSI console formatting on Web/Server), `ConfigureLocalization`, `AddLocalizationSource`,
  `AddFrameworkWords`, `ConfigureTemporal`, `ConfigureTheme`, `ConfigureFiles`, `AddViewFilter`, `AddCommandFilter`.
- Behind a proxy `UseForwardedHeaders` runs before the framework; `WebEndpointOptions` (`RequireAuthorization`,
  `AuthorizationPolicy`, `EnableClientViewEndpoint` to also map `GET /_ne/view` on a web host for `NE.Standard.UI.Client`), `WebResponseCompressionOptions`, `WebViewRenderCacheOptions`, `WebValueOptions`, assets through
  `IWebAssetRegistry`, content scoped to a user through `IUIContentProvider`:
  [web-hosting.html](https://akievansdev.github.io/NE.Standard/web-hosting.html).

## Views

[views.html](https://akievansdev.github.io/NE.Standard/views.html) | [references/views-and-layout.md](references/views-and-layout.md)

- `sealed class XView : UIViewBase, IUIViewDefinition` with `static string ViewKey`; regions `CreateContent()` (required),
  `CreateHeader()`, `CreateFooter()`, `CreateLeftSide()`, `CreateRightSide()` (attach `.OnDrawerOpen(command)` on a side root to refresh only when an unpinned drawer opens); `Title`; `Options` (`UIViewOptions`:
  `StickyHeader`, `ScrollContentOnly`, `ShellLayout`, `SideDrawers`, `LeftDrawerModal`/`RightDrawerModal`,
  `NotificationPlacement`, `NotificationWidth`).
- `CreateDialogs()` returns `UIDialog`s (`Key`, `Content`, `TitleId`, `CloseOnBackdrop`, `CloseOnEscape`, placement as a sheet;
  `OnClose(command)`/`OnCloseLiteral` for the viewer's close);
  `CreateShortcuts()` returns `UIShortcut("Ctrl+S", command or effect)`; a button's own chord is `SetShortcut`.
- Fluent naming: `Set*` a value fixed in the view, `Bind*` a controller path, `On*` an event to a command, `Configure(...)` for
  the rare rest, `AddChild`/`AddChildren` and `SetDefaults<T>(Action<T>)` on containers. An authored id (`new StackPanelComponent("sidebar")`) is what remembers a
  reader's own state across reloads.
- Layout: a 24-column grid per container (`SetPlacement(column, row, span, rows)`, `SetColumn`/`SetRow`/`AddRow` with
  `UIGridUnit.Absolute/Star/Auto`), responsive values `UIResponsive<T>.Create(base, sm:, md:, xl:, xxl:)` written phone first.
  `GridSplitterComponent` lets the reader re-divide tracks (`BindPosition` keeps the share per person), `PaneContainerComponent`
  lets them move whole panes (`AddPane`, `BindLayout`).
- `SetContextMenu(menu)` on any component (press-and-hold on a phone), `OnClick` on a surface, card, file tile or image (pressable with no
  `SetClickable`), `SetUrl`/`BindUrl` on a surface, a card, a file tile, an image, a button or an action row (a link: no click command, no control inside — tabs, a pager, a switcher, an expander, a tree, chosen rows, steps, a data grid or a chart with a legend, zoom or point click count as one, a package's own component through `IPressablePartsComponent`; a description's link inside shows as its words), `SetVisibility`,
  `SetTheme`, `TextSelectable`, inline text markup in a text's words (`SetDescriptionAutolinks(true)` links bare http(s)
  addresses, for a chat's messages; `SetDescriptionPlain(true)` shows the words as written, `SetTooltipPlain(true)` a tooltip's).
- Safe-area insets (`env(safe-area-inset-*)`) keep the root shell, side drawers, bottom bar, toasts, and sheets clear of phone cut-outs and system gesture bars on the fixed theme background.

## Controllers and state

[controllers.html](https://akievansdev.github.io/NE.Standard/controllers.html) | [references/controllers-and-binding.md](references/controllers-and-binding.md)

- `sealed partial class XController : UIControllerBase`. `[RecursiveMember] public partial T Name { get; set; }` generates the
  notifying setter and the binding segment; a nested `RecursiveObservable` property makes a path (`"Group.Striped"`). Add `[UIQueryParameter]` (default camelCase key) or `[UIQueryParameter("q")]` on a `[RecursiveMember]` scalar or `string[]` / `IReadOnlyList<string>` property to hydrate it from the URL query string before `OnNavigatedAsync` (including Back/Forward history steps) and merge controller writes back into the address bar (omitting values equal to the post-`OnInitializeAsync` default).
- Collections are `RecursiveCollection<T>` under `[RecursiveMember(false)]` with no setter, mutated in place. An item is a
  `RecursiveObservable, IBindableItem` whose `Id` is `[RecursiveMember(false)]`, init-only: never re-key an item. A row by the key
  a command received: `TryGet(key, out item)`, `Remove(key)`, `Move(key, index)` (clamped) - never a loop over the collection.
- `[UICommand]` (optional name, `ConcurrencyMode = Exclusive | Background`, `MaxConcurrent`) returns `void`, `Task`,
  `UICommandResult` or `Task<UICommandResult>`; `UICommandResult.Ok(effects)` / `Fail(error, effects)`. Arguments come from the
  event: `UIAction.Arg`, `ArgCurrentItem`, `ArgCurrentItemKey`, `ArgGroupKey`, `ArgRoot/ArgParent/ArgRelative` (string path or typed lambda), `ArgEventValue(name, index = 0)`.
  In a row a control's own item is `ArgRelative`/`ArgCurrentItemKey`; `ArgParent` is the scope around the row (a menu inside a
  row reaches the row with it). The compile refuses an argument no press could read (a path the types lack, an item's key outside
  a row) and a value-type parameter nothing supplies; a path only where certain (a template every row is drawn with), else it
  warns (a variant, a header, a submenu); an argument the command has no parameter for is a warning.
  A background command must not read-modify-write state another command writes.
- Hooks: `OnInitializeAsync`, `OnNavigatedAsync(UINavigationRequest)`, `OnAttachedAsync`, `OnDetachedAsync`,
  `OnVisibilityChangedAsync`, `OnLanguageChangedAsync`, `OnThemeChangedAsync`, `OnNotificationPermissionChangedAsync`,
  `OnLeaveRequestedAsync` with `HoldsUnsavedWork` (the leave guard), `OnNotify(RecursiveChange)` to react to a change.
- `Context` (`UIContext`): `Dialogs`, `Downloads`, `Uploads`, `Translate`, `Services` (the page's scope: take an
  `IDbContextFactory<T>`, a context per command), `Logger`, `Route`, `Handle`, `Connection`, `TimeZone`, `ToLocalTime`,
  `StartOfDayUtc`, `GetSessionAsync`, `SignInAsync`, `SignOutAsync`, `UpdateSessionAsync`, `SendEffectsAsync`,
  `SendEffectsToAllAsync`, `Subscribe`/`Unsubscribe(topic)`, `Runtime`.
- `Context.Runtime` (`IUIRuntimeAccess`): `InvokeAsync` (run under this runtime's lock; what it changes goes out with the next flush; throws when called from inside an action), `Post` (queue between
  exclusive commands), `Start` (a long job the runtime owns, outliving the press), `SendEffectsToAllAsync`, `SendEffectsToAsync`.
- Another person's page is reached through `IUIBroadcast.PostAsync(topic, ...)` / `PostToUserAsync(userId, ...)`, a topic the
  controller subscribed to: chat rooms, a ticket, a dashboard.
- `[UIControllerRuntime(FlushIntervalMilliseconds = n)]` (else the application's flush interval); lifetime `UIPersistenceOptions.Lifetime` (`PerPage`, `PerWindow` default,
  `PerClient`) through `ConfigurePersistence`.

## Binding, validation and forms

[binding.html](https://akievansdev.github.io/NE.Standard/binding.html) | [references/controllers-and-binding.md](references/controllers-and-binding.md)

- Paths are `RecursivePath` (`Lines[0].Price`); write `Bind*<TSource>(c => c.Lines[0].Price)` or `nameof(...)` for a property. Scopes `UIBindingScope.Root` (the default of
  every `Bind*` but a row's own - an item's `CanSelect`/`CanDrag`/`CanRemove`/`CanRename`/`CanShowContextMenu`, a tree node's
  `ParentId`/`HasChildren`/`IsFolder`/`Expanded`/`DropTarget`, a tab's `Order`/`Pinned`, and `IRenamableComponent.RenamedTitle`, which default to `Relative`), `Relative` (inside an
  item template - pass it explicitly), `Parent`; `BindContext` moves a subtree's root. Inline rename (`.Editable`, `.SetRenamable(true)`/`.BindRenamable`, `OnRename*`, `OnItemRename*`, `UITabMenuEntries.Rename`, or `RenameItemEffect`) always requires a writable (`TwoWay`, `OneWayToSource`, or `OnSubmit`) `.BindRenamedTitle(...)` on the renamed component or item host, or view compilation fails.
- Modes `OneWay`, `TwoWay` (an input's `Value` by default), `OneWayToSource`, `OnSubmit` (buffered until
  `ButtonComponent.OnSubmit(formId, command)`; `DiscardFormEffect(formId)` drops the edits). A form nothing submits - no
  button's `OnSubmit(formId, …)`, no field's own submitting event - fails the compile.
- Rules on an input: `Required`, `MinLength`, `MaxLength`, `Range`, `Regex`, `RegexEach`, `Validate(trigger, operator, value, message)` with `UIValidationTrigger`
  and `UIValidationSeverity`; `ValidateAgainst(otherFieldOrId, operator, message)` compares with another field's value ("Password
  again"), the same row's or one in no row, judged in the browser as either changes, and `ValidationInto(targetOrId)` routes messages into another component. The server's verdict is `BindValidation` to
  a `UIValidationMessage`. Keep submit enabled.
- The server refuses a value outside an input's `Min`/`Max`/`Step`, a write to a read-only or hidden input and a command from a
  disabled, loading or hidden component - by a static value or a controller binding. What an interaction opens (`EnabledWhen`, `DisabledWhen`,
  `ShownWhen`, a hover reveal) it does not refuse; a command reveals one by writing its bound visibility: what the rule guards, and
  permissions, belong in the command, or in a gate bound to the controller.

## Interactions: one component reacting to another, on the page

[interactions-and-effects.html](https://akievansdev.github.io/NE.Standard/interactions-and-effects.html) | [references/presets-and-interactions.md](references/presets-and-interactions.md). These run in the
browser with no round trip; reach for them before a command that only flips a flag.

- **The call is made on the target; the source argument (a component instance via `UIComponentReference` or a string id) names the source.** Written the other way round it compiles and does
  nothing.
- `Interact(sourceComponentOrId, source, target, UIComparisonOperator, value, whenTrue, whenFalse)` - a property written from
  another component's value (without the source component, `Interact(source, target, …)` reads the component's own property)
  (`Required`, `Equal`, `NotEqual`, `Greater`..., `Like`, `In`, `Regex`, `LikeIgnoreCase`, `RegexEach`).
- `InteractCopyValue(sourceComponentOrId, target)` - follow a slider or a field live, every input.
- `InteractBefore`/`InteractAfter(eventName, target, value)`, `InteractBeforeClick`/`InteractAfterClick`,
  `InteractOnHoverStart`/`InteractOnHoverEnd`, `InteractOn(eventName, target, value)`; event names from `EventNames`.
- An effect beside a command goes around it: `InteractBefore`/`InteractAfter(eventName, effect)`,
  `InteractBeforeClick`/`InteractAfterClick(effect)` (each with a source id). An `InteractOn` of an event its source runs a command
  on does not compile, nor a rule reading a property its source lacks.
- Busy while a round trip runs: `ShowLoadingDuring(eventName)` (another's: `ShowLoadingDuring(sourceId, eventName)`),
  `ButtonComponent.OnClickShowingLoading(command)` (also refuses a
  second press), a form's button `OnSubmitShowingLoading(formId, command)` (`OnSubmitShowingLoadingLiteral` with literal
  arguments). Never a hand-made busy flag for one command.
- An interaction may run a client-only effect: `InteractOn(event, effect)`, `Interact(source, effect, ...)` - only effects with
  `CanRunInInteraction` (focus, scroll, copy, insert text, theme, language, rename, picker, expand field, lightbox, back, announce, the
  notification permission, a toast with no action, a form's discard, opening a dialog the view declares, the viewer's own close
  `CloseDialogEffect(key) { RaisesClose = true }`, whose answer in a dialog is `UIDialogs.CloseButton(key)`); a language switch names a language
  the application translates into, or the view does not compile.
  A navigation never: a fixed address is a link. A dialog that only opens needs no command.
- One menu entry's effect in place of the entries' command: `OnItemClick(entryKey, effect)` (a menu, split button, command bar,
  button group, breadcrumbs, items view; `OnItemClick`/`OnActionClick(key, effect)`), declared or bound entries, every
  press path (click, keyboard, shortcut, long press, action bar); the other keys keep the command. On a row's own template the same
  is `InteractOnRow(eventName, rowKey, effect)`. A Copy entry is
  `.OnItemClick("copy", CopyToClipboardEffect.ValueOf(textId))`, and a dynamic quick-phrase submenu is `.OnItemClick("phrases", InsertTextEffect.CurrentItemValue(composerId))` (matching any sub-entry under submenu `"phrases"`), never a command answering with the text.
- Presets over them: `ShownWhen`, `HiddenWhen`, `EnabledWhen`, `DisabledWhen` (another component instance or string id), `ShownFrom`/`ShownBelow` (a breakpoint).
- Components that scroll together share `SetScrollGroup("name")`.

## Client effects: what a command asks the page to do

Returned in `UICommandResult.Ok([...])`, pushed with `Context.SendEffectsAsync`, or run by an interaction where allowed:
`NavigateEffect`, `NavigateBackEffect(fallback)`, `ReplaceAddressEffect`/`PushAddressEffect` (state in the address, no reload),
`ConfirmLeaveEffect`, `FocusEffect`, `ScrollToEffect`, `ScrollEffect`, `ScrollToItemEffect(listId, key)`,
`DiscardFormEffect`, `OpenDialogEffect`/`CloseDialogEffect(key)`, `ShowNotificationEffect`,
`ShowSystemNotificationEffect`, `RequestNotificationPermissionEffect` (from an interaction: a browser asks only inside a press),
`AnnounceEffect` (screen reader only), `DownloadFileEffect`, `SetThemeEffect`,
`SetThemeColorsEffect`, `SetLanguageEffect`, `RenameItemEffect` (a tree's node, a tab, a text or header region), `CopyToClipboardEffect`, `InsertTextEffect`,
`OpenPickerEffect`, `ExpandFieldEffect` (opens a `SetExpandable` text area's or code editor's modal dialog), `ShowImageEffect` (lightbox; `OnClickShowImage` on an image or surface) — every targeted effect takes a component instance (`UIComponentReference`) or string id. `ClientEffectKinds` lists the kinds. A dialog
key the view does not declare is refused at compile from an interaction and dropped (logged as an error) from a command; so is an
effect at a component it cannot act on (a picker at no file input, an expand at no `IExpandableInputComponent`, a row at no list, an insert at no `ICaretFieldComponent` - a
text input, a text area, a number input, a search, the code editor; a package's caret field implements it), and an address that is a
query or a fragment alone throws (`ReplaceAddressEffect`/`PushAddressEffect`, `ScrollToEffect` do those). In Development the page's console says
so (`DevelopmentReportEffect`). `CopyToClipboardEffect.ValueOf` of a component with no value copies the words it shows (a text's
description line alone where it shows one).

## Presets (NE.Standard.UI.Extensions)

[extensions.html](https://akievansdev.github.io/NE.Standard/extensions.html) | [references/presets-and-interactions.md](references/presets-and-interactions.md). A preset holds a look in one place - use it
rather than rebuilding the arrangement with your own widths and spacings. Each returns an ordinary built-in component; every preset taking a binding path (`Bound*`, `UILayout.Panes`) also takes a typed `<TSource>(Expression<Func<TSource, object?>>)` selector.

- `UIPage` - `Header`, `BoundHeader` (the band's name and line bound to the controller), `Drawer`/`BoundDrawer` (full-height side-drawer panel with fixed header, pin/close actions, scrolling body, and optional footer), `Section`/`BoundSection`,
  `Heading`/`BoundHeading` (its far end on the title's line; `Heading(component, trailing)` for a heading of your own), `Fold`/`BoundFold`,
  `Labelled`/`BoundLabelled` (names an untitled, unnamed control by the label; its label counts as a field's caption in a form row), `Band`, `Column` (`UIColumnWidth.Reading/Form/Wide`;
  `centered: true` in the middle) with `header.InColumn(width)` for the band over it, `Banner`, `Empty`/`BoundEmpty` (nothing chosen
  or made yet; the icon optional, the ways on in a row), `Outcome`/`BoundOutcome` (what a submit came to), `Status`/`BoundStatus` (not found,
  refused, failed). `UIHeaderSize` sizes a header. Words are `UIPhrase`; words the controller holds go through the `Bound*` twin.
- `UILayout` - `Stack`, `Row`, `Columns`, `Split`, `Sidebar`, `Board`, `Ends` (quiet icon buttons stand 4 px apart with automatic `--ui-glyph-inset` seam spacing beside framed controls, 8 px — 8 / 12 px in `UIPage.Header` — when no item is a quiet glyph, and worded buttons / field inputs / button groups wrap below `< md` while switches stay inline), and `Panes` - a list beside the thing chosen in
  it (chats and a conversation, a tree and a note), one at a time on a phone (or switching in one column at every width when `stacked: true` is passed on both `UILayout.Panes` and `new UIPanesState(stacked: true)`):
  `UILayout.Panes(list, detail, nameof(Controller.Panes), placeholder: UIPage.Empty(...), splitter: true)` over a controller
  property `[RecursiveMember] public partial UIPanesState Panes { get; set; } = new();`. The page calls `Panes.ShowDetail()`
  (an item chosen), `Panes.ShowList()` (back, the chosen one still beside it from md), `Panes.ShowNothing()` (back, nothing
  chosen); `DetailInFront` and `Chosen` read the state and `ListVisibility`/`DetailVisibility`/`PlaceholderVisibility` bind
  anything else that switches with it (`"Panes.ListVisibility"`). The splitter's `Share` is seeded with `SeedShare(stored)` and
  `ShareChanged` (subscribed once) fires on any change but the seed - the reader moving it - with no share path watched in `OnNotify`. `PanesListVisibility`/
  `PanesDetailVisibility`/`PanesPlaceholderVisibility` are the values the state holds, for a part that follows a pane;
  `band.InPanesList()` gives a band over the list the list's width. Beside a titled field, a control with no caption stands level
  with the field's box in a non-wrapping arrangement side by side (`Ends`, `UIForm.Row`, a stack running across or a grid row of your
  own; `Row` does it on every line, wrapped ones too, in cells) - the framework does it; never align it by hand. A scroller's bar room is
  `ContainerComponent.ScrollbarRoom`.
- `UIButtons` - `Primary`, `Accent`, `Danger`, `Ghost`, `Outline`, `Link` (words, or a `UIStandardAction` in the framework's words:
  `UIButtons.Primary(UIStandardAction.Save)`), `Icon` (a glyph and name the controller holds bound on the button it returns:
  `.BindIcon(path).BindTooltip(path)`, the written ones their fallback), `Pair` (a form's foot), `Toolbar`.
  `UIIconButtons.More()` takes bound entries: `.BindItems(path)`. A `Bound*` twin draws the controller's words plain (data, never
  markup) and takes `UIBindingScope scope` after the words' paths (a dialog's, at the view's root, takes none); content beyond words -
  a link, an emphasis - goes through a component overload (`UIMessage.Create(…, ParagraphComponent description)`,
  `UIDialogs.Confirm(…, ParagraphComponent description, …)`).
- `UIIconButtons` / `UIMenuItems` - the standard actions with their glyph and words: `Add`, `Attach`, `Back`, `Cancel`, `Close`,
  `Copy`, `Delete`, `Done`, `Download`, `Duplicate`, `Edit`, `Filter`, `Menu`, `More`, `New`, `Open`, `Pin`, `Redo`, `Refresh`, `Remove`,
  `Rename`, `Save`, `Search`, `Send`, `Settings`, `Share`, `SignOut`, `Stop`, `Undo`, `Unpin`, `Upload`. A `UIStandardAction` is a
  menu's entry by `ToMenuItem(id)` and a command bar's or button group's item by `ToButtonItem(id, variant, iconOnly)`, its danger by the
  one rule `ButtonVariant(variant)`/`ButtonInk(variant)` say (a filled button's fill, a bare one's ink); a button in a row's template sends
  the row's key with `OnClickWithItemKey(command)`.
- `UIText` - `Display`, `Title`, `Subtitle`, `Body`, `Caption`, `Label`, `Note`, `Paragraph` (words left out to bind after:
  `UIText.Note().BindDescription(path)`; never `string.Empty`), `Editable` (a text renamed in place by double click, F2 or `RenameItemEffect(target)` without changing its look or box while at rest; pair with `.BindRenamedTitle(...)`), `Quote` (a title and a description line, or
  `Quote(content)` round anything, the neutral stroke), `BoundQuote`, `Person` (`UISize.Small`, `Medium` or `Large`; or beside words of your own),
  `BoundPerson` (the avatar path optional), `WithBadges`, `BoundWithBadges`; and on any text `AsDisplay`, `AsTitle`, `AsSubtitle`,
  `AsBody`, `AsCaption`, `AsOverline`, `Muted`, `Editable` (`TextPresetExtensions`).
- `UIForm` - `Field(input, hint?)` (or a `ParagraphComponent` hint), `BoundField(input, hintPath)`, `Row(fields)`, `Composer(textArea, attachments?, banners)` (a messenger's calm composer panel: `SetWindowFoot`, optional shelf `FileInputComponent` wired to accept drops across the panel, optional quote banners above the field, and a ghost `TextAreaComponent` that grows to six rows, suppresses its focus halo and keeps its actions on one row beside the text by default — on a phone with many tools, either fold secondary tools into a `UIIconButtons.More()` `⋯` menu button or call `SetActionsBelow(UIResponsiveTier.Md)` without `inField` so the text takes the upper row and all buttons including Send stand on a row below it without a dividing hairline). `UIDetails` -
  `List` (bound rows: `.BindItems(path)` of `Row`s), `Row`, `Amount`/`BoundAmount`, `Total`/`BoundTotal` (names and values to read).
- `UICard` - `Create`/`BoundCreate` (a name and line the controller holds), `Centered` (one card alone: sign-in, refusal).
  Every end icon or quiet button of a band - a header, a card's header, `Ends`, a toolbar's start, a quote's or a message's × - stands
  its glyph or words on the edge, an icon by its own `IconSize`. `UIMessage` - `Create`, `BoundCreate` (words at paths),
  `Info`, `Success`, `Warning`, `Danger` (`UIColorStyle`): a message that stays while true; `dismissCommand` runs as its ×
  hides it, for one gone for good.
- `UIDialogs` - `Create`/`BoundCreate` (a `UIColumnWidth` keeps its content to a column, optional `trailing` stands in the header before the ×, and `content` is wrapped in a `ScrollContainerComponent` with `ScrollFade = true`, `2px` vertical bleed room and `8px` horizontal bleed room automatically — do not wrap normal scrolling content in an extra `ScrollContainerComponent`; `with { ... }` for the rest, `UIDialog`
  being a record), `Fill`/`BoundFill` (a full-height `Height = UILayoutLength.Fill()` dialog whose `Width` is `UILayoutLength.Fill()` unless a `UIColumnWidth` caps it, placing `Header` in an `Auto` row and self-scrolling `content` such as `CodeInputComponent`, `TextAreaComponent`, `TableComponent`, `DataGridComponent` or a `Graph` canvas directly in a `Star(1)` row with no outer `ScrollContainerComponent`), `Header`/`BoundHeader`, `Content`/`BoundContent`, `Form`/`BoundForm` (a real form: the key is its fields' form
  id and the primary its submit; the standard Cancel), `Confirm`, `BoundConfirm` (a written question, its words at a path), `CloseButton(key, action)` - the dialog's own
  Cancel, Close or Done, never written by hand. A dialog is named by the title it shows (`UIDialog.TitleId`; a hand-built one
  over a preset's header passes `UIDialogs.TitleId(key)`).
- `StatePresetExtensions` (`ShownWhen`, `HiddenWhen`, `EnabledWhen`, `DisabledWhen`), `ResponsivePresetExtensions` (`ShownFrom`, `ShownBelow`), and `FieldExpandExtensions` (`SetWidth(UIColumnWidth)` on `SetExpandable` builders).

## Built-in components

The whole catalogue with a link per page is [components.md](components.md). In short: layouts (`ContainerComponent`,
`StackPanelComponent`, `WrapPanelComponent`, `ScrollContainerComponent`, `SurfaceComponent`, `CardComponent`, `ExpanderComponent`,
`AccordionComponent`, `CollapsiblePanelComponent`, `FlyoutComponent`, `GridSplitterComponent`, `PaneContainerComponent`), contents
(`TextComponent`, `ParagraphComponent`, `IconComponent`, `ImageComponent`, `BadgeComponent`, `LinkComponent`, `StatusComponent`,
`TimestampComponent`, `FileTileComponent`, `KeyValueActionComponent`, `SeparatorComponent`), actions (`ButtonComponent`,
`ActionComponent`, `SplitButtonComponent`, `CommandBarComponent`, `ThemeSwitcherComponent`, `LanguageSwitcherComponent`), inputs
(`SetHeaderAction`/`SetHeaderActions` on the `16 px` caption line without raising `Title`; `text`, `area` — `SetExpandable(expand => ...)` modal editor —, `number`, `slider`, `switch`, `checkbox`, `radio`, `select` — `UISelectVariant.Field` or compact borderless `Quiet` (`Icon + Title`) —, `multi-select` — `Chips`, `Badges`, `Checkboxes`, or compact filter trigger `Button` — `search` — option picker or `SetAllowFreeText()` autocomplete; `select`/`multi-select`/`search` take in-field `AddLeadingAction`/`AddTrailingAction`/`SetTrailingAction` before the rightmost divided chevron cell —, `date`, `time`, `date-time`,
calendar, colour, file, image), items (`ItemsViewComponent`, `TableComponent`, `TreeComponent`, `PagerComponent`), navigation
(`MenuComponent`, `TabsComponent`, `TabsViewComponent`, `BreadcrumbsComponent`, `StepsComponent`, `ButtonGroupComponent`), indicators
(`ProgressComponent`, `SpinnerComponent`).

## Items, lists and windowed sources

[items.html](https://akievansdev.github.io/NE.Standard/items.html) | [references/items-and-windowing.md](references/items-and-windowing.md)

- `SetItems` (static) or `BindItems(path)` over a `RecursiveCollection<T>`; every item is keyed. Templates through
  `SetTemplate` / `AddTemplateVariant` with `Relative` bindings and `SetTemplateKeyProperty` (dotted paths or typed `<TRow>(r => r.Meta.Kind)` selectors); built-in models (`TextItem`, `MenuItem`, `TreeNode`, `TabItem`, `BadgeItem`,
  `OptionItem`, `FileItem`...) and default templates.
- Grouping, filtering and sorting rules (`FilterBy`, `SortBy`, `AddItemReads`, each with typed `<TRow>` lambda overloads), selection (`SelectedKey`, `SelectedKeys`), item abilities (`CanSelect`, `CanDrag`,
  `Renamable`...), moving rows (`OnItemMoveWithItemKey`, which passes the new index too), the row events as blocks
  (`IItemClickComponent`, `IItemOpenComponent`, `IItemRemoveComponent`, `IItemMoveComponent`, `IItemRenameComponent`,
  `IItemUnfoldComponent`, in `NE.Standard.UI.Components.Foundation.Items`), each in five forms (`OnItemOpen`, `OnItemOpenLiteral`,
  `OnItemOpenWithItem`, `OnItemOpenWithItemKey`, `OnItemOpenWith`) on the hosts that raise it, a composite host named by
  `SetAccessibleName`, drag and drop between lists, virtualized hosting, the empty template
  (`ConfigureDefaultEmptyTemplate` on every items host, putting the built-in one in where there is none,
  `ConfigureDefaultGroupTemplate`, `SetShowEmptyTemplate(false)` — collapses the host root when empty so nested tag or attachment lists leave no parent gap; not on a select or a search, whose open list always answers —, `UIItemsLayoutType.Accordion` on `ItemsViewComponent` (single-expand coordination and connected borders across visible `ExpanderComponent` rows), `SetRowBleed(true)` on `ItemsViewComponent` (bleeds hover/selection pills `-8px` into parent `Padding >= 8` so row content stands flush at `0px` with sibling labels/fields),
  or `SetEmptyTemplate(UIPage.Empty(...))`, centred in a list
  given the region's height), a
  navigation rail per breakpoint (`SetDisplay(UIMenuDisplay.Rail, xl: UIMenuDisplay.List)`: one menu, a list in a phone's drawer
  or the bottom bar).
- A collection too large to hold: `UIItemSourceBase<TItem>` with `GetWindowAsync(UIItemWindowRequest)` answering
  `UIItemWindow<TItem>` (`Offset`, `TotalCount`, `HasMoreBefore/After`); the subclass writes the window with its protected
  `Append`, `Prepend`, `Insert(item, sourceIndex)`, `Replace(item)` (a held row's new shape where the reader has it),
  `Move(item, old, new)`, `Remove(key[, sourceIndex])`, `Invalidate` (re-read from the host's edge) - never `Items` by hand -, and
  `LoadWindowAsync` reads one on the server; `UIItemsQuery` carries the host's filters and sorts; `UIComparisonEvaluator` for an in-memory scan;
  `SetLoadingLook(UIItemsLoadingLook.Indicator)` for rows of uneven height. `AnchorToEnd` for a conversation.

## Dialogs, notifications and failures

[dialogs-and-notifications.html](https://akievansdev.github.io/NE.Standard/dialogs-and-notifications.html)

- A dialog is declared by the view (`CreateDialogs`, or `UIDialogs.*`) and opened by key (`OpenDialogEffect`); `Context.Dialogs`
  (`ShowAsync`/`HideAsync`) for one that stands open while a command works.
- A toast is `ShowNotificationEffect(message or UIPhrase, UIColorStyle)` with an optional action; off screen,
  `ShowSystemNotificationEffect`. In-page messages are `UIMessage`/`UIPage.Banner`; a status on an item is a badge.
- A failed or refused command gets a toast by itself (`UIErrorHandlingOptions` through `ConfigureErrorHandling`:
  `CommandRefusedMessage`, `CommandFailedMessage`, `ErrorRoute`, `NotFoundRoute`, `IncludeExceptionDetail`): do not re-check a
  role in the command just to answer gracefully.

## Routing and navigation

[routing.html](https://akievansdev.github.io/NE.Standard/routing.html) | [references/hosting-security-and-testing.md](references/hosting-security-and-testing.md)

- `application.Route<TView>(path)`, `Route<TView, TController>(path, route => route.Require(rule).AllowAnonymous().Identity("id")
  .CompilationMode(UIViewCompilationMode.Lazy).FlushInterval(interval))`.
- Parameters arrive in `OnNavigatedAsync` (`navigation.TryGetParameter`), or declaratively via `[UIQueryParameter]` / `[UIQueryParameter("key")]` on `[RecursiveMember] partial` controller properties and `.SetAddressKey("tab")` on `TabsComponent` / `TabsViewComponent` (both keeping default state out of the URL and refusing collisions with `Identity(...)`); imperative address changes use `ReplaceAddressEffect`/`PushAddressEffect`; `Identity(...)` names the parameters that make another runtime.
- `IUIViewFilter` (`AddViewFilter`, runs twice per page load - test `context.Phase`), `IUICommandFilter` (`AddCommandFilter`);
  `NotFoundView`, `ErrorView`.

## Authorization and sessions

[security.html](https://akievansdev.github.io/NE.Standard/security.html) | [references/hosting-security-and-testing.md](references/hosting-security-and-testing.md)

- The framework keeps its own session (`UserSessionState`: `UserId`, `Roles`, `Permissions`, `Language`, `ThemeMode`,
  `TimeZone`) in `IUserSessionStore`; the default is in memory - `services.AddSignedInUserSessionStore<TStore>()` keeps signed-in
  sessions in the application's store, `AddUserSessionStore<TStore>()` all of them. `ConfigureSessions` (`IdleTimeout`,
  `ClientKeyLifetime`...).
- Sign in from the page's own command: `await Context.SignInAsync(userId, roles, permissions)`, then answer in place or navigate;
  `Context.SignOutAsync()` then a `NavigateEffect`. Read `returnUrl` once and accept it only if `UIRoutePath.IsLocal`.
- `[UIAuthorize("Admin,Support", Permissions = "billing.view", RolesMode = UIAccessMode.Any)]` and `[UIAllowAnonymous]` on a
  view, a controller or a command; `route.Require(new UIAccessRule { ... })` closes a route. Behind a login set
  `ConfigureSecurity(o => o.DefaultPolicy = UIAuthorizationDefault.Authenticated)` so a forgotten attribute closes a page.
- `SignInView<TView, TController>(route)` and `ForbiddenView<TView>(route)` route refusals (`UnauthorizedAccessException` to sign
  in with `returnUrl`, `UIForbiddenAccessException` to forbidden with `deniedUrl`). A command is checked against the store, so a
  revoked role holds from the next command.
- Ending others' sessions: `IUISessions.EndUserSessionsAsync`, `EndSessionAsync`, `UpdateUserSessionsAsync`. Host identity
  instead: `IdentitySource = UIIdentitySource.Claims`, `IUserClaimsMapper`, `HttpContext.EndUISessionAsync()` at the host's
  sign-out; the seam for custom rules is `IUIAuthorizationService`.

## Files

[files.html](https://akievansdev.github.io/NE.Standard/files.html)

- `FileInputComponent` (`UIFileInputVariant`: `Row`, `Tiles`, `Shelf`, binding `SelectionId` or `SelectionIds`) and `ImageInputComponent` (`UIImageInputVariant`: `Picture`, `Avatar`, `Inline`, plus `SetMultiple(true)` binding `SelectionIds`) upload on pick; read the bytes with `Context.Uploads.GetSelectionAsync`; limits in `ConfigureFiles`, enforced on the server. Give a
  picker the composer's `SetFormId`: the form's `OnSubmit` then waits for its uploads in flight, so the file is never missed.
- A download is `Context.Downloads.DownloadAsync(Context.Handle, name, type, bytes, stream, or writeAsync)` (single-use, sends a
  `DownloadFileEffect`, bounded by `UIFileOptions.MaxDownloadBytesPerSession` and `MaxDownloadBytesTotal`; `writeAsync` streams directly without a `%TEMP%` copy, e.g. `UIDataGridCsv.WriteAsync`); content kept around (avatars) is `IUIContentProvider` (`Immutable`, `ETag`, `LastModified`) with `IUIContentAddressResolver`.

## Words and languages

[localization.html](https://akievansdev.github.io/NE.Standard/localization.html)

- A value on a `[Translatable]` property is a key; content shown as written is marked so (`AsContent`, `IsContent` on items).
  Arguments and plurals are a `UIPhrase` (`UIPhrase.Of("key", ("count", n))`, `key.one`/`key.other`), never a string you build.
  Every words parameter takes one - a preset's, a table column's caption (`UITableColumn.HasCaption` says it has words), a `StatusComponent`'s, a `UIChoice`'s, a chart's
  series and axis captions, a grid's - and a string converts as the author's text. `UIPhrase.HasWords(words)` is the one test of
  words that say something (a key, or a text that is not blank); a check of your own calls it.
  A moment is a `UIMoment` argument and a file's size a `UIFileSize` one (`new UIFileSize(bytes).Phrase()` alone): the page writes
  each in the reader's zone and language, a size as a file tile does — never format either on the server.
- `application.AddLocalizationSource(dictionary or ITranslationSource)`, `ConfigureLocalization` (`DefaultLanguage`,
  `KeyPrefixes`, missing words), `Context.Translate`, `SetLanguageEffect`, `LanguageSwitcherComponent`; the framework's own words
  are `UIStrings`; dates and numbers through `ConfigureTemporal`, `Context.ToLocalTime`.

## Theme and design

[theming.html](https://akievansdev.github.io/NE.Standard/theming.html) and
[design.html](https://akievansdev.github.io/NE.Standard/design.html)

- `application.ConfigureTheme(theme => theme.ConfigureLightPalette(p => p with { Primary = new ColorVariant(ColorName.X) }) ...)`:
  `UITheme`, `UIColorPalette`, `UITypography`, `UIThemeShape`, `UseLoadingStyle(UILoadingStyle.Ring | UILoadingStyle.Dots)`; colours by role (`UIThemeColor.Primary`, `Accent`, `Success`,
  `Warning`, `Danger`, `Info`, `Muted`), never a raw colour for chrome. Reader's mode and colours: `SetThemeEffect`,
  `SetThemeColorsEffect`, `ThemeSwitcherComponent`.
- The design rules in short: start from the phone; one primary action per area; text by role (`TitleType`), not size; the
  container gives the air (`Spacing` 4/8/12/16/24); a card frames one thing; an empty region is `UIPage.Empty`; check both themes.

## Tests without a browser

[testing.html](https://akievansdev.github.io/NE.Standard/testing.html) | [references/hosting-security-and-testing.md](references/hosting-security-and-testing.md)

- `await using UITestApp app = UITestApp.Create<AppStartup>(configureServices: ..., configureApplication: ...)` (registers a default `/_ne/content` `IUIContentAddressResolver` unless overridden);
  `UITestPage page = await app.OpenAsync("/route", session => session.SignIn("id", roles: ["admin"]))`.
- Find with `page.Component(id)`, `page.Dialog(key)` (scopes `Component*` into a declared dialog), `ComponentBoundTo(path)` or `ComponentBoundTo<TSource>(c => ...)` (value, items/source, or property; `row.ComponentBoundTo<TItem>(x => ...)` inside a row), `ComponentNamed(name)` (unscoped `ComponentNamed` and `ComponentBoundTo` skip closed dialogs and prefer the active modal dialog or modal drawer over components behind it), `Rows`, `Row(key)` (`row.Slot(variantKey)` for composite slots, and `row.Rows` / `row.Row(key)` for menu sub-entries), `ContextMenu`, a split
  button's `Menu`; act with
  `SetValueAsync`, `ClickAsync` (`UITestCommandResult.Sent`), `RenameAsync(title)`, `page.RequestLeaveAsync(target)`, `page.OpenDrawerAsync(side)` / `page.CloseDrawer(side)` (`page.IsDrawerOpen(side)`), `page.PressNotificationActionAsync(notification)`; read `Value`, `Title`, `IsVisible`, `IsEnabled`, `IsExpanded` (`page.ExpandedField`, `page.ExpandedFieldId`, `page.IsFieldExpanded(id)`, `page.CloseExpandedField()`),
  `ValidationMessage` (including `ValidationInto`), `page.Session`, `page.Effects` (`ClearEffects()`), `EffectsOf<T>()`, `IsDialogOpen`, `Address`, `Downloads` (`ClearDownloads()`), `Controller<T>()`;
  `page.FlushAsync()` delivers what the runtime holds; `page.CloseAsync()` closes the page as a closed tab does; `page.DismissDialogAsync(key)` closes a dialog as Escape does;
  `page.SetResponsiveTier(tier)` / `page.SetViewportWidth(px)` resolve `UIResponsive<T>` properties; `page.GoBackAsync()` / `page.GoForwardAsync()` step through in-place address history (`CanGoBack`, `CanGoForward`);
  `component.RequestItemWindowAsync(anchor, count, mode)` loads windows on a `UIItemSourceBase` host; `page.Store` reads and writes `UIClientStore` preferences; plain hosts evaluate `FilterBy`, `SortBy` and `Query`, and row fields validate and submit `OnSubmit` values with their form.
- `OpenAsync` refuses a view whose binding or path names nothing (`page.CompileWarnings` lists every warning); an advisory one - an
  argument no parameter takes, a Root binding a row's item shadows - is logged only. `app.AllowsCompileWarnings = true` opts out.
  An argument a component of your own adds for its command, which the command may leave untaken, is `UIAction.Offered(arg)`.

## Add-ons

[addons.html](https://akievansdev.github.io/NE.Standard/addons.html). Each is a library half and a host half, registered in the
web startup next to `AddStandardRenderers()`; each README in the NuGet cache is its full reference.

- **Icons** - `NE.Standard.UI.Icons.Material` / `.Web.Icons.Material`: `MaterialIcons.Save`, `MaterialIcons.Outlined(...)`;
  host `services.AddMaterialWebIcons(names...)` (or with an explicit `MaterialIconStyle` mask) - only registered names
  draw, a misspelt one fails at startup; `MapUIGlyph` draws the framework's own glyphs from the set.
- **CodeInput** - `CodeInputComponent` (`SetLanguage(UICodeLanguages.Json)`, `SetRows`, `BindValue`, `SetHeaderAction`/`SetHeaderActions`, full-height modal editor via `SetExpandable(expand => ...)` — `UIExpandedCodeInputBuilder`: `SetLineNumbers`, `SetWrapLines`, `SetStatusBar`, `SetFormatBar`, `SetSearch`, `SetMultiCaret`, `SetCompletions`, `SetAppearance`, `SetWidth`, `SetShowButton` — and `ExpandFieldEffect`, inline completions via `AddCompletion`/`SetCompletionItems`/`SetCompletionTriggers`, custom Markdown/token styles via `SetMarkStyle`/`AddSpanStyle`/`AddTokenStyle`, Ctrl+S raises `code-save`:
  `OnSave`/`OnSaveLiteral`) and `MarkdownDisplayComponent` (`SetMarkStyle`, `AddSpanStyle`, `AddTokenStyle`); host `services.AddCodeInput()`.
- **DataGrid** - `DataGridComponent` (a `TableComponent` with `AddTextColumn`, `AddEnumColumn<T>`, `AddNumberColumn`,
  `AddMoneyColumn`, `AddDateColumn`, `AddBooleanColumn`, `AddColumn<TRow>` / `AddEditableColumn<TRow, TInput>`, `AddFilter<TRow>`, sorting, filters, editing, paging, totals, CSV export),
  `DataGridCellComponent`, `DataGridFilterComponent`; host `services.AddDataGrid()`.
- **Charts** - `LineChartComponent`, `AreaChartComponent`, `BarChartComponent`, `PieChartComponent`, `ShareBarComponent`,
  `ScatterChartComponent`, `RadarChartComponent`, `SparklineComponent`, `GaugeComponent` over keyed collections (`BindItems`,
  `SetX`, `SetXAxis(UIChartAxis.Time(...))`, `SetSeriesPath(path, translate)`, `SetValuePath`, `AddSeries`, `UIChartAxis.AsContent`, `UIChartSeries.AsContent`, `SetHideEmptySeries`, `SetLegendColumns`, typed `<TRow>` path selectors, `OnPointClick`, `OnWindowChange`, each with a `…Literal` form); host
  `services.AddCharts()`.
- **Graph** - `NodesComponent` (a node network whose kinds are C# classes, `SetCatalog`/`BindCatalog`, `UINodeCatalog.FromTypes`,
  `UINodeRuns` with static or `Func<UINodeCatalog>` / mutable `Catalog`, `UINodeKinds.Common` / `UINodeKinds.Files`, `SetPinChoices`/`BindPinChoices` for `[GraphInput(ChoicesKey = ...)]` dropdown pins — choice/enum/`ChoicesKey` inputs carry no pin unless `HasPin = true` is set —, `SetMaxImageSize`/`BindMaxImageSize` + `[GraphInput(MaxFileSize = ...)]` / `UINodePin.MaxFileSize` for picture pin size limits; unresolved plugin nodes preserve `values` and read-only wire endpoints on the canvas and fail cleanly with `RunMissingKind` if run while enabled; `OnSave`, `OnMenuEntry`, `OnNodeClick`, `OnStop`, each with a `…Literal` form),
  `NodesParametersComponent` (`SetCanvas(canvas)`), `LayeredGraphComponent`, `ProductionGraphComponent`; host `services.AddGraph()` (`AddGraphFiles(new UINodeFiles { BasePath = ... })` for file nodes);
  `NE.Standard.UI.Graph.Calculator` (`CalculatorNodes.Kinds`) and `NE.Standard.UI.Graph.Image` (`ImageNodes.Kinds` / `ImageNodes.FileKinds`,
  `AddGraphImages()`, `IUINodeImageStore`). Its own site: https://akievansdev.github.io/NE.Standard.UI.Graph.

## Traps worth knowing

- An item template binds `UIBindingScope.Relative`; the default `Root` inside a row is almost never meant.
- A view compiles once and is shared: per-request content goes through the controller, never by building the view differently.
- Don't keep a page's state anywhere but the controller; don't hand-roll a busy flag, a confirm dialog, a toast, a list/detail
  switch, a back button, an empty state, a title-row button stack above an input (`SetHeaderAction`), or a duplicate modal editor (`SetExpandable`) - the presets, slots and effects above are those.
- Change an item in place rather than rebuilding a collection, so a reader's selection and scroll survive a push.
- Found a gap or a bug in the framework? Write down the workaround in the application and report it upstream rather than
  patching around it silently.
