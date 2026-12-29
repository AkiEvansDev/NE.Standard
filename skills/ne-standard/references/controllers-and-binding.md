# Controllers, Binding, Validation, and Forms Reference

Full guides:
- https://akievansdev.github.io/NE.Standard/controllers.html
- https://akievansdev.github.io/NE.Standard/binding.html

## Controllers and Observable State

```csharp
public sealed partial class OrdersController : UIControllerBase
{
    [RecursiveMember]
    public partial string Filter { get; set; } = string.Empty;

    [RecursiveMember(false)]
    public RecursiveCollection<OrderItem> Orders { get; } = [];
}
```

- `[RecursiveMember]` on a `partial` property generates change notifications and path segments.
- **`[UIQueryParameter]` / `[UIQueryParameter("q")]`**: attach to a `[RecursiveMember] public partial` property (`string`, `string[]`, `IReadOnlyList<string>`, `bool`, numbers, enums, `Guid`, `TimeSpan`, `DateOnly`, `TimeOnly`, `DateTime`, `DateTimeOffset`, or `Nullable<T>`) to bind it two-way to a non-`Identity` URL query parameter. Hydrates before `OnNavigatedAsync` (on open and same-route Back/Forward) and merges writes into the URL while omitting the post-`OnInitializeAsync` default value.
- Nested `RecursiveObservable` properties form dotted paths (`Filter.Status`).
- **Collections**: always `RecursiveCollection<T>` with `[RecursiveMember(false)]` and `{ get; } = []`. Never replace the collection instance; mutate in place (`Add`, `AddRange`, `Remove(key)`, `Move(key, index)`, `TryGet(key, out item)`, `ReplaceAll(items)`, `Sync(desired, update?)`, `Sync(desired, keySelector, create, update)`, `Clear`).
- **Collection items**: inherit `RecursiveObservable, IBindableItem`. `Id` must be `[RecursiveMember(false)]` and init-only (`public string Id { get; init; }`). Never change an item's `Id`.

## Commands and Arguments

- Mark methods with `[UICommand]` (options: `ConcurrencyMode = UICommandConcurrencyMode.Exclusive | Background`, `MaxConcurrent = n`).
- Allowed return types: `void`, `Task`, `UICommandResult`, `Task<UICommandResult>`.
- Return effects via `UICommandResult.Ok([new ShowNotificationEffect(...)])` or `UICommandResult.Fail("error", [...])`.
- **Passing arguments from the view** (first parameter is the command parameter's `string name`):
  - Literal: `UIAction.Arg("mode", "literal")` (or `.OnClickLiteral(nameof(Controller.Run), KeyValuePair.Create<string, object?>("mode", "literal"))`).
  - Current row key / item / group: `UIAction.ArgCurrentItemKey("id")`, `UIAction.ArgCurrentItem("item")`, `UIAction.ArgGroupKey("group")`, or shorthand `.OnClickWithItemKey(nameof(Controller.Delete))`.
  - Bound value from scope: `UIAction.ArgRoot<OrdersController>("filter", c => c.Filter)`, `UIAction.ArgRelative<OrderItem>("status", x => x.Status)`, `UIAction.ArgParent<OrderGroup>("groupId", g => g.Id)`.
  - Event payload: `UIAction.ArgEventValue("value", index: 0)`.
- **Compile-time verification**: the view compiler rejects paths that do not exist on the target type, row arguments used outside an item template, or missing required value-type parameters.

## Lifecycle Hooks & Runtime Access

- Hooks: `OnInitializeAsync`, `OnNavigatedAsync(UINavigationRequest)`, `OnAttachedAsync`, `OnDetachedAsync`, `OnVisibilityChangedAsync`, `OnLanguageChangedAsync`, `OnThemeChangedAsync`, `OnNotificationPermissionChangedAsync`, `OnLeaveRequestedAsync` (with `HoldsUnsavedWork`), `OnNotify(RecursiveChange)`.
- `Context` (`UIContext`): `Dialogs` (`ShowAsync`/`HideAsync`), `Downloads`, `Uploads`, `Translate`, `Services` (scoped per page — resolve `IDbContextFactory<T>` and create a context per command), `Logger`, `Route`, `Handle`, `Connection`, `TimeZone`, `ToLocalTime`, `StartOfDayUtc`, `GetSessionAsync`, `SignInAsync`, `SignOutAsync`, `UpdateSessionAsync`, `SendEffectsAsync`, `SendEffectsToAllAsync`, `Subscribe`/`Unsubscribe(topic)`, `Runtime`.
- `Context.Runtime` (`IUIRuntimeAccess`):
  - `InvokeAsync(Action)` / `InvokeAsync(Func<CancellationToken, Task>)`: acquire the runtime lock and schedule changes for the next flush (throws if nested inside another `InvokeAsync` action).
  - `Post(Func<CancellationToken, Task>)`: queue work between exclusive commands.
  - `Start(Func<CancellationToken, Task>)`: start a background task owned by the runtime; `SendEffectsToAllAsync`, `SendEffectsToAsync`.
- Cross-session pub/sub: `Context.Subscribe("topic")` + `IUIBroadcast.PostAsync<OrdersController>("topic", c => ...)` / `PostToUserAsync<OrdersController>(userId, c => ...)`.
- Runtime tuning: `[UIControllerRuntime(FlushIntervalMilliseconds = n)]`; lifetime `UIPersistenceOptions.Lifetime` (`PerPage`, `PerWindow` default, `PerClient`) in `ConfigurePersistence`.

## Binding Modes and Scopes

- Prefer typed lambdas: `.BindValue<OrdersController>(c => c.Filter)` or inside a row `.BindTitle<OrderItem>(x => x.Name, scope: UIBindingScope.Relative)`.
- Scopes:
  - `UIBindingScope.Root` (default for almost all properties).
  - `UIBindingScope.Relative` (required inside item templates for row properties, except row-owned properties like `CanSelect`/`CanDrag`/`CanRemove`/`CanRename`/`CanShowContextMenu`, tree node `ParentId`/`HasChildren`/`IsFolder`/`Expanded`/`DropTarget`, tab `Order`/`Pinned`, and `IRenamableComponent.RenamedTitle`, which default to `Relative`).
  - `UIBindingScope.Parent` (steps out one `BindContext` or item template level).
- Modes: `OneWay`, `TwoWay` (default for input `Value`), `OneWayToSource`, `OnSubmit` (buffered in browser until form submit, or until the component's own `OnSave` event on self-submitting editors such as `CodeInputComponent` and `Graph` canvases even without `FormId`).
- Inline rename (`.Editable(titlePath)`, `.SetRenamable(true)` / `.BindRenamable(...)`, `OnRename*`, `OnItemRename*`, `UITabMenuEntries.Rename`, or `RenameItemEffect`) always requires a writable (`TwoWay`, `OneWayToSource`, or `OnSubmit`) `.BindRenamedTitle(...)` on the renamed component or item host, or view compilation fails.

## Validation and Forms

- Input validation rules (evaluated in browser; server enforces structural `Min`/`Max`/`Step`/`MaxLength`/option gates, while business rules run in the command):
  - `.Required(message)`, `.MinLength(min, message?)`, `.MaxLength(max, message?)`, `.Range(min, max, message?)`, `.Regex(pattern, message)`, `.RegexEach(pattern, message)`
  - `.Validate(UIValidationTrigger, UIComparisonOperator, value, message, UIValidationSeverity)`
  - `.ValidateAgainst(otherInputOrId, UIComparisonOperator.Equal, message)` (cross-field validation, e.g. password confirmation)
  - `.ValidationInto(targetComponentOrId, ParagraphComponent.DescriptionProperty)` routes validation display to another component's text/description property.
  - `.BindValidation(c => c.FieldValidation)` pushes server-side `UIValidationMessage` state.
- **Forms**:
  - Give inputs `.SetFormId("edit")` (or use `UIDialogs.Form("edit", ...)` which sets the form ID automatically); self-submitting editors (`CodeInputComponent`, `NodesComponent`, `LayeredGraphComponent`, `ProductionGraphComponent`) bound `UIBindingMode.OnSubmit` with `.OnSave(...)` may omit `FormId` when standalone.
  - Submit with `ButtonComponent.OnSubmit("edit", nameof(Controller.Save))` or `OnSubmitShowingLoading("edit", nameof(Controller.Save))` (or the editor's own `OnSave`).
  - Discard buffered `OnSubmit` edits with `new DiscardFormEffect("edit")`.
  - Every `formId` referenced by inputs must have a submitting button or event in the view, or compilation fails.
