# Views and Layout Reference

Full guide: https://akievansdev.github.io/NE.Standard/views.html

## Defining a View

```csharp
public sealed class OrdersView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "orders";

    public override string Title => "Orders";

    public override UIViewOptions Options => new()
    {
        StickyHeader = true,
        ScrollContentOnly = true,
        ShellLayout = UIShellLayout.FullWidthBands
    };

    protected override IVisualComponent CreateContent() => ...;
}
```

- Regions (`protected virtual`, except `CreateContent` which is `protected abstract`): `CreateContent()` (required, returns `IVisualComponent`), `CreateHeader()`, `CreateFooter()`, `CreateLeftSide()`, `CreateRightSide()` (each returns `IVisualComponent?`; attach `.OnDrawerOpen(nameof(Controller.RefreshDrawer))` on the side root to run a command only when an unpinned drawer opens).
- `CreateDialogs()` (`protected virtual`) returns `IReadOnlyList<UIDialog>` (use `UIDialogs.Create`, `UIDialogs.Fill`, `UIDialogs.Form`, `UIDialogs.Confirm`, or `(new UIDialog { Key = key, Content = content, TitleId = ..., LoadingMode = UISurfaceLoadingMode.Subtle, CloseOnBackdrop = true, CloseOnEscape = true }).OnOpen(loadCommand).OnClose(command)` / `OnOpenLiteral(...)` / `OnCloseLiteral(...)` / `BindSurfaceLoading(...)`).
- `CreateShortcuts()` (`protected virtual`) returns `IReadOnlyList<UIShortcut>` (`new UIShortcut("Ctrl+S", nameof(OrdersController.Save))`).
- Container & visual helpers: `AddChild`/`AddChildren`, `SetDefaults<T>(Action<T>)` (applies subtree defaults unless overridden on a descendant), `SetContextMenu(menu)` (right-click / phone long-press; pair with `SetShowContextMenuButton(true)` on `MenuItemComponent`, `TreeNodeComponent`, `DefaultTextTemplate`, or `DefaultRowTemplate` to render an always-visible trailing `⋮` button that opens the row's `ContextMenu` on click), `SetTooltip` / `BindTooltip` + `SetTooltipTitle` / `BindTooltipTitle` + `SetTooltipImage` / `BindTooltipImage` + `SetTooltipImagePlacement(UITooltipImagePlacement.Start | Top)` / `BindTooltipImagePlacement` (switches the tooltip into a cover-fitted `64 × 64 px` rounded-square thumbnail + title + markup body card — `Start` side-by-side up to `24rem`, or `Top` centered stacked up to `18rem`), `SetVisibility`, `SetTheme`, `TextSelectable`, `SetTooltipPlain(true)`, `ContainerComponent.ScrollbarRoom`.
- Authored IDs (`new StackPanelComponent("sidebar")`) persist reader state (splitter share, collapsed state, pane layout) across reloads.

## 24-Column Grid & Responsive Values

- Every `ContainerComponent` is a 24-column CSS grid:
  - `SetPlacement(column, row, columnSpan = 1, rowSpan = 1)` (1-based column and row indices; responsive overloads take `sm:`, `md:`, `xl:`, `xxl:`).
  - `SetColumn(index, UIGridUnit.Star(1))` / `SetRow(index, UIGridUnit.Auto())` / `AddRow(UIGridUnit.Star(1))`.
- Responsive values are phone-first (`base`, then `sm` ≥ 640 px, `md` ≥ 768 px, `xl` ≥ 1280 px, `xxl` ≥ 1536 px):
  `UIResponsive<T>.Create(baseValue, sm: ..., md: ..., xl: ..., xxl: ...)`.
- `StackPanelComponent`: `SetOrientation(UIOrientation.Vertical, md: UIOrientation.Horizontal)`, `SetSpacing(12)`.
- `GridSplitterComponent`: `BindPosition(c => c.SplitShare)` divides adjacent grid tracks and persists the reader's drag; `SetOrientation(UIOrientation.Horizontal, md: UIOrientation.Vertical)` switches axes across breakpoints when paired with responsive `SetPlacement` and per-tier `SetColumn(index, unit, md: ...)` / `SetRow(...)`.
- `PaneContainerComponent`: `AddPane(name, place, content, keepsSize: false)`, `BindLayout(c => c.Layout)` lets the reader rearrange panes.

## Links, Clickable Surfaces, and Markup

- **Surface/Card as a button**: `.OnClick(nameof(Controller.Open))` or `.OnClickWithItemKey(nameof(Controller.OpenRow))` makes `SurfaceComponent` or `CardComponent` interactive automatically (`SetClickable` is not needed unless turning it off).
- **Surface/Card/Button/Action/FileTile as a link**: `.SetUrl("/path")` or `.BindUrl(c => c.Href)`.
  - A linked surface/card **cannot** also have a click command or contain interactive controls inside it (buttons, inputs, tabs, pagers, switchers, expanders, trees, selectable tables, steps, data grids, interactive charts, or custom `IPressablePartsComponent` controls).
- **Text markup**:
  - `TextComponent.Description` and `ParagraphComponent.Description` support inline emphasis/code/links unless `SetDescriptionPlain(true)` is set (or `Bound*` presets are used, which always render data plain).
  - `SetDescriptionAutolinks(true)` turns bare `http(s)://` URLs into links (ideal for chat messages).
  - `SetHeadingLevel(1..6)` renders `.ui-text__title` as semantic `<h1>`–`<h6>`.
- **Phone system bars**: Mark a full-width bottom composer or bar with `.SetWindowFoot(true)` (`UIForm.Composer` does this by default) so the phone's system bar matches its background, automatically dimmed by `var(--ui-color-overlay)` while a modal side drawer or modal dialog is open; unpinned slide-out drawers stop at `bottom: env(safe-area-inset-bottom, 0px)` on a `1px solid var(--ui-color-border)` bottom hairline.
