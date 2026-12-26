---
name: ne-standard
description: The map of NE.Standard, the server-driven UI framework for .NET (packages NE.Standard.UI*), with modular references and links to the live documentation. Use it whenever you write or change an application built on NE.Standard (skip inside the NE.Standard framework repository itself, which has its own docs/) - a view (UIViewBase), a controller (UIControllerBase, [RecursiveMember], [UICommand]), a binding, a component, a preset (UIPage, UILayout, UIButtons, UIForm, UIDialogs...), an interaction or a client effect, a dialog or a toast, a list or a windowed item source, a route, sign-in and [UIAuthorize], uploads and downloads, localization, theming, a host (Web, Desktop, Server), an add-on (Icons, CodeInput, DataGrid, Charts, Graph), or a test with NE.Standard.UI.Testing. Read this router first, then open only the module for your task.
---

# NE.Standard: entry map and router

A second way to do something the framework already does is a defect: before writing a custom helper, layout, busy flag, dialog, or script, check the module for your task below.

> **Do not read every reference file upfront.** Open **only** the module(s) that match what you are changing. Inside the `NE.Standard` framework repository itself, use `docs/` instead of this skill.

## 1. Where the details live (open on demand)

| Task / area | Module to read |
| --- | --- |
| Views (`UIViewBase`), regions, drawers, dialogs, shortcuts, 24-column responsive grid, splitters, links, text markup, safe areas | [references/views-and-layout.md](references/views-and-layout.md) |
| Controllers (`UIControllerBase`), `[RecursiveMember]`, `[UIQueryParameter]`, `RecursiveCollection<T>`, `[UICommand]` & `UIAction.Arg*`, `UIContext`, bindings, scopes, validation, forms (`OnSubmit`) | [references/controllers-and-binding.md](references/controllers-and-binding.md) |
| Presets (`UIPage`, `UILayout`, `UIButtons`, `UIIconButtons`, `UIMenuItems`, `UIText`, `UIForm`, `UIDetails`, `UICard`, `UIMessage`, `UIDialogs`), browser-side `Interact*` rules (`ShownWhen`, `EnabledWhen`, `OnClickShowingLoading`), `ClientEffect`s | [references/presets-and-interactions.md](references/presets-and-interactions.md) |
| Lists, tables, trees (`ItemsViewComponent`, `TableComponent`, `TreeComponent`), templates, `FilterBy`/`SortBy`, selection, row events (`OnItem*`), windowed `UIItemSourceBase<TItem>` | [references/items-and-windowing.md](references/items-and-windowing.md) |
| Hosts (`UIStartupBase`, `WebStartupBase`, `DesktopStartupBase`, `UIServerStartupBase`), routing, `[UIAuthorize]` & sessions, uploads/downloads, localization (`UIPhrase`), theming, headless `UITestApp` / `UITestPage` | [references/hosting-security-and-testing.md](references/hosting-security-and-testing.md) |
| Full catalogue of built-in components, item models, default templates, and add-ons (`CodeInput`, `DataGrid`, `Charts`, `Graph`, `Icons`) | [components.md](components.md) |

### Exact signatures & full guides

- **Installed NuGet XML docs** (authoritative for the version in `Directory.Packages.props`): `~/.nuget/packages/<package-id-lowercase>/<version>/lib/net11.0/<Package.Id>.xml` and `.../<version>/README.md`. Grep the XML (`M:NE.Standard.UI.Extensions.UILayout.Panes`) instead of guessing overloads.
- **Live documentation site**: `https://akievansdev.github.io/NE.Standard/` (`getting-started.html`, `packages.html`, `views.html`, `controllers.html`, `binding.html`, `interactions-and-effects.html`, `extensions.html`, `items.html`, `dialogs-and-notifications.html`, `routing.html`, `security.html`, `files.html`, `localization.html`, `theming.html`, `design.html`, `web-hosting.html`, `testing.html`, `addons.html`), per-component pages at `https://akievansdev.github.io/NE.Standard/components/<kebab-name>.html` (`index.html` lists all), and Graph site at `https://akievansdev.github.io/NE.Standard.UI.Graph/`.

## 2. Core model and build invariants

- **Server-driven pair**: a **view** (`sealed class XView : UIViewBase, IUIViewDefinition` in fluent C#) + a **controller** (`sealed partial class XController : UIControllerBase` observable graph with `[UICommand]` methods). The view compiles once and is shared across all users; the client holds no application state, and state survives a reload only when held in the controller.
- **Global usings (`IDE0005` fails the build)**: every `NE.Standard.UI*` application package exports its namespaces as global usings — writing an explicit `using NE.Standard.UI...;` triggers `IDE0005` under warnings-as-errors (`NEStandardUIImplicitUsings=false` opts out; low-level renderer/compiled-view author namespaces are not global).
- **Package split**:
  - Platform-free application library: `NE.Standard.UI`, optional `NE.Standard.UI.Extensions` (presets) and add-on core packages (`NE.Standard.UI.DataGrid`, `.Charts`, `.CodeInput`, `.Graph`, `.Icons.Material`). Must **never** reference `NE.Standard.UI.Web*` (`dotnet list <AppLib> package --include-transitive`).
  - Host project: `NE.Standard.UI.Web` + `NE.Standard.UI.Web.Renderers` (or `NE.Standard.UI.Desktop` + `.Web.Renderers`, or API-only `NE.Standard.UI.Server`) plus each add-on's `.Web*` package.
  - Test project: `NE.Standard.UI.Testing` (`UITestApp`, `UITestPage` — runs views and controllers end-to-end without a browser and fails on any view compile/binding warning).
- **Fluent naming**: `Set*` fixes an authored value, `Bind*` binds a controller path (prefer typed lambdas `c => c.Prop`), `On*` wires an event to a command or interaction effect, `AddChild`/`AddChildren` and `SetDefaults<T>(...)` compose subtrees.

## 3. Traps that bite immediately

- **Row bindings need `UIBindingScope.Relative`**: inside `SetTemplate` / `AddTemplateVariant`, default `Bind*` scope is still `Root` (except row-ability/tree/tab/rename properties). Always pass `UIBindingScope.Relative` for item properties.
- **Mutate collections and items in place**: `RecursiveCollection<T>` is `[RecursiveMember(false)] public RecursiveCollection<T> Items { get; } = [];` over `RecursiveObservable, IBindableItem` items with init-only `[RecursiveMember(false)] Id`. Never replace the collection or re-key an item; look up/mutate by key (`TryGet`, `Remove(key)`, `Move(key, index)`, `ReplaceAll`, `Sync`).
- **Never hand-roll what presets and interactions already provide**:
  - Layout, headers, drawers, columns, empty/status states, master/detail panes (`UIPage`, `UILayout.Panes` + `UIPanesState`), dialogs (`UIDialogs.Create` / `Fill` / `Form` / `Confirm` / `CloseButton`), forms/composers (`UIForm.Field` / `Row` / `Composer`), standard buttons/menus (`UIButtons`, `UIIconButtons`, `UIMenuItems`), typography (`UIText`).
  - Single-command loading (`OnClickShowingLoading`, `OnSubmitShowingLoading`, `ShowLoadingDuring` — never a manual `IsBusy` property), client-only toggles (`ShownWhen`, `HiddenWhen`, `EnabledWhen`, `DisabledWhen`), built-in field copy (`SetCopyable()` on `TextInputComponent` / `TextAreaComponent` / `CodeInputComponent`, `UIIconButtons.CopyValue` / `CopyLiteral`, `CopyToClipboardEffect.*.WithNotification()`), notification permission denied toast (`RequestNotificationPermissionEffect().WithDeniedNotification(...)`), caption-line field buttons (`SetHeaderAction`), modal field expansion (`SetExpandable` + `ExpandFieldEffect`), inline rename (`Editable` / `SetRenamable` + required writable `BindRenamedTitle`), URL query sync (`[UIQueryParameter]`, `TabsComponent.SetAddressKey`).
- **Interactions call on the target and name the source**: `target.EnabledWhen(sourceInput)` — reversed, it compiles and does nothing.
- **Framework gaps**: if you hit a framework bug or missing capability, record the workaround in the app's `docs/PLAN.md` (`Framework findings`) and report it rather than silently hacking around it.
