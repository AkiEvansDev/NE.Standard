using System.Globalization;
using NE.Standard.UI.Abstractions.Identity;

namespace NE.Standard.UI.Web.Abstractions.Rendering;

/// <summary>
/// Every <c>data-ui-*</c> attribute both halves of the platform read or write; a renderer writes one through
/// the constant, never as a literal.
/// </summary>
public static class WebAttributes
{
    /// <summary>A badge's text shown, "compact" while it fits a circle; the client writes it too for a count the page computes itself.</summary>
    public const string BadgeTitle = "data-ui-badge-title";

    /// <summary>A badge's icon shown; the chips of a multi-select's badges variant copy their option's badge by it with the rest of its look.</summary>
    public const string BadgeIcon = "data-ui-badge-icon";

    /// <summary>A badge's text given at all, blank included: an empty text is a badge with nothing to say, which a menu's icon corner draws as a dot.</summary>
    public const string BadgeSet = "data-ui-badge-set";

    /// <summary>
    /// On a text body's component root while its title, its description, its icon, its badge's icon or its badge's text shows
    /// (<c>TextContentRendererBase</c>, <c>BadgeRenderer</c>): one element says what the body shows, so a host lays out by it alone.
    /// </summary>
    public const string TextTitle = "data-ui-text-title";

    public const string TextDescription = "data-ui-text-description";

    /// <summary>
    /// On an element whose words are shown as written (<c>ITextComponent.DescriptionPlain</c>): a value pushed into it is written as
    /// text, never read as inline markup.
    /// </summary>
    public const string PlainText = "data-ui-plain-text";

    /// <summary>
    /// On an element whose inline markup reads a bare <c>http://</c> or <c>https://</c> address as a link
    /// (<c>ITextComponent.DescriptionAutolinks</c>): a value pushed into it is read the same way.
    /// </summary>
    public const string Autolinks = "data-ui-autolinks";

    public const string TextIcon = "data-ui-text-icon";

    // Two marks, not one both badge properties assert: the client's tally of one mark knows nothing of the first paint, so clearing
    // one of the two the first paint wrote would take the mark off.
    public const string TextBadgeIcon = "data-ui-text-badge-icon";

    public const string TextBadgeTitle = "data-ui-text-badge-title";

    /// <summary>On the element inline markup was written into while it holds a fold (<c>[caption]{text}</c>), which then wraps.</summary>
    public const string Folds = "data-ui-folds";

    /// <summary>The prefix a bound property's attribute carries; the rest is the property name in kebab-case.</summary>
    public const string BindingPrefix = "data-ui-bind-";

    /// <summary>
    /// The prefix on the element holding a property's validation target (<c>ValidationInto</c>); the rest is the property name
    /// in kebab-case. Without it, a patch lands on the root.
    /// </summary>
    public const string IntoPrefix = "data-ui-into-";

    public const string BindValue = "data-ui-bind-value";

    /// <summary>
    /// On a clear button: a press empties the component's field — the one <see cref="ClearTarget"/> marks, else its bound value — and
    /// dispatches <c>input</c> and <c>change</c>, as the reader's own edit.
    /// </summary>
    public const string Clear = "data-ui-clear";

    /// <summary>On a component root whose <c>ShowClearButton</c> is on: the stylesheet shows its clear while there is a value.</summary>
    public const string Clearable = "data-ui-clearable";

    /// <summary>On the field a clear empties, where the bound value is not the one the reader edits (a date's text).</summary>
    public const string ClearTarget = "data-ui-clear-target";

    public const string CollapseToggle = "data-ui-collapse-toggle";

    public const string Collapsed = "data-ui-collapsed";

    public const string ColorChannel = "data-ui-color-channel";

    public const string ColorFactor = "data-ui-color-factor";

    public const string ColorFormat = "data-ui-color-format";

    public const string ColorHex = "data-ui-color-hex";

    public const string ColorHue = "data-ui-color-hue";

    public const string ColorName = "data-ui-color-name";

    public const string ColorNoPalette = "data-ui-color-no-palette";

    public const string ColorNoOpacity = "data-ui-color-no-opacity";

    public const string ColorOpacity = "data-ui-color-opacity";

    public const string ColorPane = "data-ui-color-pane";

    /// <summary>A container's track bounds for a splitter's clamp: <c>index:min:max</c> per bounded track.</summary>
    public const string ColumnLimits = "data-ui-column-limits";

    public const string ColorSquare = "data-ui-color-square";

    public const string ColorTab = "data-ui-color-tab";

    public const string ColorToggle = "data-ui-color-toggle";

    public const string ContextMenu = "data-ui-context-menu";

    public const string ContextMenuOwner = "data-ui-context-menu-owner";

    /// <summary>On a menu's owner in a row: its menu is not drawn yet, and waits in a template the client draws it from when it is wanted.</summary>
    public const string ContextMenuLater = "data-ui-context-menu-later";

    /// <summary>On the template a row's menu waits in: the owner's component id, by which every row's owner finds it.</summary>
    public const string ContextMenuTemplate = "data-ui-context-menu-template";

    /// <summary>On a part inside a menu's owner: the name of the owner's menu a right press there opens, rather than its unnamed one.</summary>
    public const string ContextMenuUse = "data-ui-context-menu-use";

    /// <summary>On a menu entry template opting into an inline trailing <c>⋮</c> button that opens its context menu on click.</summary>
    public const string ContextMenuButton = "data-ui-context-menu-button";

    /// <summary>On the inline trailing <c>⋮</c> button that opens its row's or entry's context menu on click.</summary>
    public const string ContextMenuTrigger = "data-ui-context-menu-trigger";

    /// <summary>On a context menu's owner, or a part of it naming one of its menus: the action bar's alignment above it (<c>SetActionBar</c>).</summary>
    public const string ActionBar = "data-ui-action-bar";

    /// <summary>On an action bar's host: its "more" opens the menu without the entries the bar shows (<c>ActionBarRepeatInMore</c> off).</summary>
    public const string ActionBarRest = "data-ui-action-bar-rest";

    /// <summary>On a menu entry: it also stands in its owner's action bar (<c>InActionBar</c>).</summary>
    public const string InActionBar = "data-ui-in-action-bar";

    public const string Dialog = "data-ui-dialog";

    public const string DialogBackdrop = "data-ui-dialog-backdrop";

    public const string DialogCloseBackdrop = "data-ui-dialog-close-backdrop";

    public const string DialogCloseEscape = "data-ui-dialog-close-escape";

    public const string DialogModal = "data-ui-dialog-modal";

    /// <summary>The edge a dialog shown as a sheet stands against; a bottom sheet the viewer may dismiss is swiped down.</summary>
    public const string DialogPlacement = "data-ui-dialog-placement";

    /// <summary>On the inert template holding a closed dialog's content until the dialog is opened for the first time.</summary>
    public const string DialogTemplate = "data-ui-dialog-template";

    /// <summary>On the inert template holding a closed flyout's content until the flyout is opened for the first time.</summary>
    public const string FlyoutTemplate = "data-ui-flyout-template";

    public const string EmptyPlaceholder = "data-ui-empty-placeholder";

    public const string EmptyTemplate = "data-ui-empty-template";

    /// <summary>An element no event crosses outward: a component above it never takes an event raised inside it.</summary>
    public const string EventBoundary = "data-ui-event-boundary";

    /// <summary>The attribute that says "not me, keep walking" for one event; the client's twin is <c>eventSuppressAttribute</c>.</summary>
    public static string EventSuppress(string eventName)
        => $"data-ui-no-{eventName}";

    /// <summary>The script element that carries the page's words.</summary>
    public const string Strings = "data-ui-strings";

    /// <summary>
    /// On an element whose text or attribute a phrase holding values the page writes itself was painted into — moments, file sizes —
    /// those values, as JSON, whose first paint the boot script writes in the reader's zone and language before the body paints
    /// (<see cref="WebWords.PageWritten"/>).
    /// </summary>
    public const string PageWritten = "data-ui-page-written";

    /// <summary>The head's script element that carries the page's language's names and patterns for dates and times.</summary>
    public const string Temporal = "data-ui-temporal";

    /// <summary>
    /// On an element the server leaves for a package's engine to draw (a Markdown display holding a document): the boot script marks
    /// its region with it as parsed, and the stylesheet holds that region out of sight until the engines have started.
    /// </summary>
    public const string AwaitsDraw = "data-ui-awaits-draw";

    /// <summary>The script element that carries the hydration payload.</summary>
    public const string Hydration = "data-ui-hydration";

    /// <summary>A link's address, kept while the link is disabled or loading and has no <c>href</c> to open from the browser's own menu.</summary>
    public const string Href = "data-ui-href";

    /// <summary>The shell's root element, which the page's content sits in.</summary>
    public const string Root = "data-ui-root";

    /// <summary>
    /// On the shell's root when the page stands in for the one asked for (a sign-in, not-found or error page at the address
    /// that led there): the route and parameters it was rendered for, which the runtime attaches to instead of the address.
    /// </summary>
    public const string Navigation = "data-ui-navigation";

    /// <summary>The script element that carries the render metadata.</summary>
    public const string Metadata = "data-ui-metadata";

    /// <summary>On the metadata script element: the immutable URL of the view's shared baseline metadata (<c>/_ne/views/{hash}.meta.json</c>).</summary>
    public const string MetadataRef = "data-ui-metadata-ref";

    /// <summary>The script element listing scoped add-on CSS and module URLs used only inside deferred templates on the page.</summary>
    public const string DeferredAssets = "data-ui-deferred-assets";


    public const string FallbackSrc = "data-ui-fallback-src";

    /// <summary>On a round picture or picture icon: the glyph it shows while it has no picture, where the author named one; else <c>UIGlyphs.Person</c>.</summary>
    public const string IconFallback = "data-ui-icon-fallback";

    /// <summary>On a picture (<c>.ui-image</c>) showing the framework's stand-in: its source, and any fallback source, missing or failed.</summary>
    public const string ImageFailed = "data-ui-image-failed";

    /// <summary>On a round picture icon showing its fallback glyph: no picture given, or one that failed to load.</summary>
    public const string IconFailed = "data-ui-icon-failed";

    public const string FileMaxSize = "data-ui-file-max-size";

    public const string FilePick = "data-ui-file-pick";

    /// <summary>On a file or image input: the component id whose dropped and pasted files the input takes (<c>DropTargetId</c>).</summary>
    public const string FileDropTargetId = "data-ui-file-drop-target-id";

    /// <summary>On a file tile: its file's name, MIME type, size in bytes and the author's glyph, which <c>file-tile-engine.ts</c> draws its glyph and size from.</summary>
    public const string FileTileName = "data-ui-file-name";

    public const string FileTileType = "data-ui-file-type";

    public const string FileTileSize = "data-ui-file-size";

    public const string FileTileIcon = "data-ui-file-icon";

    public const string PressRipple = "data-ui-press-ripple";

    /// <summary>On <c>&lt;html&gt;</c>: the theme draws its scrollbars over the content (<c>UITheme.OverlayScrollbars</c>).</summary>
    public const string OverlayScrollbars = "data-ui-overlay-scrollbars";

    /// <summary>On <c>&lt;html&gt;</c>: the framework's service worker's address, where the application turned system notifications on.</summary>
    public const string ServiceWorker = "data-ui-service-worker";

    /// <summary>On <c>&lt;html&gt;</c>: the application's own worker imports the framework's, so the page waits for it instead of registering.</summary>
    public const string ServiceWorkerImported = "data-ui-service-worker-imported";

    public const string FlyoutNoBackdropClose = "data-ui-flyout-no-backdrop-close";

    public const string FlyoutNoEscapeClose = "data-ui-flyout-no-escape-close";

    /// <summary>On a flyout's root: below the small breakpoint, the panel opens from the bottom as a modal sheet.</summary>
    public const string FlyoutSheet = "data-ui-flyout-sheet";

    /// <summary>
    /// On a focusable layer that takes the keyboard back from a field in it as Enter or Escape leaves the field (a canvas, a panel
    /// over it), as a dialog's surface and a flyout's panel do.
    /// </summary>
    public const string FocusHolder = "data-ui-focus-holder";

    public const string FormId = "data-ui-form-id";

    /// <summary>The hidden holder of the page's <c>FormId</c> forms (<see cref="WebForms"/>), beside the root rather than in it.</summary>
    public const string FormsHolder = "data-ui-forms";

    public const string Group = "data-ui-group";

    public const string HostMode = "data-ui-host-mode";

    /// <summary>On an items host that does not scroll itself: the element the rows are seen through is its parent, which the engines read the scroll of.</summary>
    public const string HostViewport = "data-ui-host-viewport";

    public const string GroupHeader = "data-ui-group-header";

    public const string GroupStart = "data-ui-group-start";

    public const string GroupEnd = "data-ui-group-end";

    /// <summary>On a group header: the key of the row it is drawn from, which its components stand in as a row's stand in its key.</summary>
    public const string GroupAnchor = "data-ui-group-anchor";

    public const string GroupTemplate = "data-ui-group-template";

    public const string Icon = "data-ui-icon";

    public const string Id = "data-ui-id";

    /// <summary>An image input's picture, the URL its Value holds; the engine paints it unless a local preview stands in.</summary>
    public const string ImageSource = "data-ui-image-source";

    /// <summary>
    /// A key-value row while it is being edited: its value is the input and its action the save/cancel pair.
    /// </summary>
    public const string RowEditing = "data-ui-row-editing";

    /// <summary>
    /// An item's row whose template root — its child, or its grandchild through a wrapper — renders disabled or loading: the row answers
    /// no pointer. The client keeps it as the root's state changes (<c>row-idle.ts</c>).
    /// </summary>
    public const string RowIdle = "data-ui-row-idle";

    /// <summary>
    /// An item's row in an items view, table, tree or key-value list whose press raises <c>click</c>: the stylesheet gives it a pointer
    /// cursor even when <c>SelectionMode</c> is <c>None</c>. The client stamps the same mark on rows it builds (<c>items-row-renderer.ts</c>).
    /// </summary>
    public const string RowClick = "data-ui-row-click";

    /// <summary>On a breadcrumbs step's wrapper: the tiers its step is collapsed in — <c>base sm md xl xxl</c> — where the wrapper goes too.</summary>
    public const string StepCollapsed = "data-ui-step-collapsed";

    /// <summary>
    /// On a breadcrumbs step's wrapper: the tiers in which no shown step follows it, where it draws no separator. The client keeps both
    /// marks as steps come, go and change Visibility (<c>breadcrumbs-engine.ts</c>).
    /// </summary>
    public const string StepEnd = "data-ui-step-end";

    /// <summary>On a wizard step's wrapper: the step stands before the current one and is completed.</summary>
    public const string StepCompleted = "data-ui-step-completed";

    public const string InputDebounce = "data-ui-input-debounce";

    public const string Selection = "data-ui-selection";
    public const string Selected = "data-ui-selected";
    public const string SelectedKey = "data-ui-selected-key";
    public const string SelectedKeys = "data-ui-selected-keys";

    public const string ItemsHost = "data-ui-items-host";

    /// <summary>On an items host while it shows its empty state: the stylesheet gives the placeholder the host's whole box.</summary>
    public const string ItemsEmpty = "data-ui-items-empty";

    /// <summary>On a component's root: its bound collection goes to the client sink of this kind as values, not into an items host as rows.</summary>
    public const string CollectionSink = "data-ui-collection-sink";

    /// <summary>On an items component's query element: the viewer's filter and sort terms as JSON, the same text pushed and chosen.</summary>
    public const string ItemsQuery = "data-ui-items-query";

    /// <summary>On an items view's first-visible element: the key of the row at the view's top, as the page last wrote it back.</summary>
    public const string FirstVisibleKey = "data-ui-first-visible-key";

    /// <summary>On an items view's last-visible element: the key of the row at the view's foot, as the page last wrote it back.</summary>
    public const string LastVisibleKey = "data-ui-last-visible-key";

    /// <summary>The number culture pack as JSON; an engine formats by the nearest one above the element.</summary>
    public const string NumberCulture = "data-ui-number-culture";

    /// <summary>
    /// On an element whose number and temporal culture packs are the page's: a language switch writes them again from the words
    /// table, and what formats by them draws again — a number field, a grid's cells.
    /// </summary>
    public const string PageCulture = "data-ui-page-culture";

    /// <summary>On a pager's root: the compiled id of the host whose pages it turns (<c>PagerComponent.Target</c>).</summary>
    public const string PagerTarget = "data-ui-pager-target";

    /// <summary>On a pager's button: the page it turns to — <c>first</c>, <c>previous</c>, <c>next</c>, <c>last</c>, or a page's number.</summary>
    public const string PagerPage = "data-ui-pager-page";

    /// <summary>On a pager's page-size choice: the rows a page holds with it.</summary>
    public const string PagerSize = "data-ui-pager-size";

    /// <summary>On a number input's root: the author's display format (a .NET numeric format such as <c>N2</c>) the client writes the value in.</summary>
    public const string NumberFormat = "data-ui-number-format";

    public const string Key = "data-ui-key";

    /// <summary>On an item's row: the item refuses to be chosen, dragged, removed or renamed (<c>IItemAbilitiesModel</c>).</summary>
    public const string Unselectable = "data-ui-unselectable";
    public const string Undraggable = "data-ui-undraggable";
    public const string Unremovable = "data-ui-unremovable";
    public const string Unrenamable = "data-ui-unrenamable";

    /// <summary>On a component, an item's row or a host with rows: the context menu inside is not opened (<c>ShowContextMenu</c>, <c>CanShowContextMenu</c>).</summary>
    public const string NoContextMenu = "data-ui-no-context-menu";

    /// <summary>
    /// On an element inside a row: a double click there is the element's own (a cell that opens its editor), not the row's open, and a
    /// control in it (a grid's chevron) never stands for the row the keyboard presses.
    /// </summary>
    public const string NoRowOpen = "data-ui-no-row-open";

    /// <summary>On a host with rows whose choosing is something of its own — a grid's checkboxes: a click on a row chooses nothing, the keyboard still does.</summary>
    public const string NoRowSelect = "data-ui-no-row-select";

    /// <summary>The inline image input's text for the controller's picture, read by image-input-engine.ts.</summary>
    public const string ImageCaption = "data-ui-image-caption";

    /// <summary>On an image input's root: the frame a chosen picture is cropped to before it uploads, <c>square</c> or <c>circle</c>.</summary>
    public const string ImageCrop = "data-ui-image-crop";

    /// <summary>On an image input's root beside <see cref="ImageCrop"/>: the side, in pixels, the cropped picture is written at.</summary>
    public const string ImageCropSize = "data-ui-image-crop-size";

    /// <summary>
    /// On a surface whose background picture is blurred: it draws the blur's layer and isolates its stacking
    /// (<c>mixins/surface-image.less</c>), and a popup inside it is lifted into the top layer (<c>anchored-popup.ts</c>).
    /// </summary>
    public const string SurfaceImageBlur = "data-ui-surface-image-blur";

    public const string MenuGroup = "data-ui-menu-group";

    /// <summary>On a page-standing menu entry that acts (an Item or a Select): the client gives it the button's role while its row
    /// holds no address, since an anchor without one has no role of its own. A popup entry takes the mark never.</summary>
    public const string MenuEntryActing = "data-ui-menu-entry-acting";

    public const string MenuItemKind = "data-ui-menu-item-kind";

    public const string MenuOpen = "data-ui-menu-open";

    /// <summary>
    /// On a group wrapper holding the current entry, its own or one below: a folded group wears the mark of a current page inside. The
    /// client keeps it as an entry's Selected changes and as rows come and go (<c>menu-current.ts</c>).
    /// </summary>
    public const string MenuHoldsCurrent = "data-ui-menu-holds-current";

    /// <summary>
    /// On a menu's host where an entry of its own carries an icon: an entry without one keeps the icon's room, so the words line up. The
    /// client keeps it as an entry's icon changes and as rows come and go (<c>menu-icons.ts</c>).
    /// </summary>
    public const string MenuIcons = "data-ui-menu-icons";

    /// <summary>On a menu row whose entry is a caption or a rule: along a bar it takes its own width, not an entry's.</summary>
    public const string MenuPassiveRow = "data-ui-menu-passive";

    /// <summary>On a menu entry showing its chord at its end; <c>shortcut-engine.ts</c> keeps it as it writes the words.</summary>
    public const string MenuItemShortcut = "data-ui-menu-item-shortcut";

    /// <summary>
    /// On a right-click menu's host or a split button's list whose menu has a Surface: that surface (<c>background</c>, <c>raised</c>,
    /// <c>tinted</c>), which names the popup's ground. The client keeps it as the Surface changes (<c>menu-surface.ts</c>).
    /// </summary>
    public const string MenuSurface = "data-ui-menu-surface";

    /// <summary>
    /// On a button or a menu entry: the key chord that presses it, read by the page's shortcut registry (<c>shortcut-engine.ts</c>).
    /// </summary>
    public const string Shortcut = "data-ui-shortcut";

    /// <summary>On a range slider: the least distance between its two handles, which neither passes (range-value-engine.ts).</summary>
    public const string SliderMinDistance = "data-ui-slider-min-distance";

    /// <summary>On a slider's value readout (<c>.ui-slider__value</c>): the widest reading its bounds and step can produce, holding its box still during a drag.</summary>
    public const string SliderValueSizer = "data-ui-slider-value-sizer";

    /// <summary>On a group wrapper whose entry is a select: its choices fly out beside it whatever the menu's fold (menu-group-engine.ts).</summary>
    public const string MenuSelect = "data-ui-menu-select";

    /// <summary>On a menu with a search beside its switch, which menu-search-engine.ts narrows the entries by.</summary>
    public const string MenuSearch = "data-ui-menu-search";

    /// <summary>On the button that opens a side as a drawer, naming the side's region; and on the root while one is open (side-drawer-engine.ts).</summary>
    public const string DrawerToggle = "data-ui-drawer-toggle";

    /// <summary>The id a side's region carries where it is a drawer, which the buttons opening it name in <c>aria-controls</c>.</summary>
    public static string DrawerId(string side)
        => "ui-" + side;

    /// <summary>The id a dialog's title carries, which the dialog's panel names in <c>aria-labelledby</c>.</summary>
    public static string DialogTitleId(UIComponentId titleComponentId)
        => string.Create(CultureInfo.InvariantCulture, $"ui-{titleComponentId.Value}-dialog-title");

    /// <summary>The id a named menu standing in the page carries, which the side holding it names in <c>aria-labelledby</c>.</summary>
    public static string MenuNameId(UIComponentId menuComponentId)
        => string.Create(CultureInfo.InvariantCulture, $"ui-{menuComponentId.Value}-menu");

    /// <summary>On each band of the page — header, sides, content, footer — naming it; a side's drawer is found by it.</summary>
    public const string Region = "data-ui-region";
    public const string DrawerOpen = "data-ui-drawer-open";

    /// <summary>On what an open drawer dims the page under; a press on it closes the drawer.</summary>
    public const string DrawerBackdrop = "data-ui-drawer-backdrop";

    /// <summary>
    /// On the root: the width below which the view's sides are drawers (<c>UIViewOptions.SideDrawers</c>) — <c>md</c>, <c>xl</c>,
    /// <c>xxl</c> or <c>always</c> — read by the stylesheet's bands and the drawers' engine; none where they never are.
    /// </summary>
    public const string SideDrawers = "data-ui-side-drawers";

    /// <summary>On the root: the sides whose open drawer leaves the page working beside it, no veil over it (<c>UIViewOptions.LeftDrawerModal</c>).</summary>
    public const string DrawerModeless = "data-ui-drawer-modeless";

    /// <summary>
    /// On a button that pins a side's drawer and unpins it (<c>ButtonComponent.PinsDrawer</c>, <c>MenuComponent.DrawerPin</c>): the side,
    /// as <see cref="DrawerToggle"/> names it.
    /// </summary>
    public const string DrawerPin = "data-ui-drawer-pin";

    /// <summary>
    /// On a left side that is a rail alone (<c>UIMenuDisplay.Rail</c>): where the view's sides are drawers it is a bar along the page's
    /// bottom rather than a drawer, and its groups fly out upward (menu-group-engine.ts).
    /// </summary>
    public const string BottomBar = "data-ui-bottom-bar";

    /// <summary>
    /// On a component root that is the window's foot (<c>WindowFoot</c>): where it stands at the window's bottom edge the phone's
    /// system bar takes its colour (window-foot.ts), and it keeps clear of the bar where the page runs under it.
    /// </summary>
    public const string WindowFoot = "data-ui-window-foot";

    /// <summary>
    /// On a left side that is a rail alone where the view keeps it a drawer (<c>UIViewOptions.RailBottomBar</c> off): where the view's
    /// sides are drawers its rail is drawn as a list (menu-group-engine.ts).
    /// </summary>
    public const string RailDrawer = "data-ui-rail-drawer";

    /// <summary>
    /// On a menu whose display differs by breakpoint (<c>MenuComponent.Display</c>): the tiers it is a rail in — <c>base sm md xl
    /// xxl</c> — the rest a list; the render draws the base tier's shape and the client the width's (menu-shape.ts).
    /// </summary>
    public const string MenuRailTiers = "data-ui-menu-rail-tiers";

    /// <summary>
    /// On a component whose orientation, size or list layout differs by breakpoint: that family's class at every tier, narrowest first;
    /// the render draws the base tier's and the client the width's (tier-class.ts).
    /// </summary>
    public const string TierOrientation = "data-ui-tier-orientation";

    /// <inheritdoc cref="TierOrientation"/>
    public const string TierSize = "data-ui-tier-size";

    /// <inheritdoc cref="TierOrientation"/>
    public const string TierLayout = "data-ui-tier-layout";

    /// <summary>
    /// On the root where the content region's root fills the height, which keeps the regions' own scroll on a phone: the shell writes
    /// it from the first value, <c>content-fills.ts</c> as that root's <c>Height</c> changes.
    /// </summary>
    public const string ContentFills = "data-ui-content-fills";

    public const string Name = "data-ui-name";

    public const string NumberMax = "data-ui-number-max";

    public const string NumberMin = "data-ui-number-min";

    public const string NumberNoDecimals = "data-ui-number-no-decimals";

    public const string NumberNoNegative = "data-ui-number-no-negative";

    /// <summary>A number field that never groups its thousands; with neither this nor <see cref="NumberThousands"/> its format says.</summary>
    public const string NumberNoThousands = "data-ui-number-no-thousands";

    public const string NumberStep = "data-ui-number-step";

    public const string NumberStepDirection = "data-ui-number-step-direction";

    /// <summary>A number field that groups its thousands whatever its format.</summary>
    public const string NumberThousands = "data-ui-number-thousands";

    public const string NumberTrimZeros = "data-ui-number-trim-zeros";

    public const string Pc = "data-ui-pc";

    public const string RadioBindValueId = "data-ui-radio-bind-value-id";

    public const string RadioGroupName = "data-ui-radio-group-name";

    public const string RadioValue = "data-ui-radio-value";

    public const string RowLimits = "data-ui-row-limits";

    public const string ScrollAnchor = "data-ui-scroll-anchor";
    /// <summary>On an end-anchored scrolling viewport: glides smoothly as trailing content grows rather than jumping immediately.</summary>
    public const string ScrollAnchorSmooth = "data-ui-scroll-anchor-smooth";
    /// <summary>On a scrolling viewport: its top and bottom edges softly fade while content is scrolled beneath them.</summary>
    public const string ScrollFade = "data-ui-scroll-fade";
    /// <summary>On a component root: the scroll group it scrolls with.</summary>
    public const string ScrollGroup = "data-ui-scroll-group";
    /// <summary>On the element a component scrolls, when that is not its root and not an items host's viewport.</summary>
    public const string ScrollViewport = "data-ui-scroll-viewport";
    /// <summary>On an element whose children are the source's lines in order, the first child line 1 — a code field's text.</summary>
    public const string ScrollLines = "data-ui-scroll-lines";
    /// <summary>On an element drawn from a source line: the line's number, from 1 — a Markdown display's block.</summary>
    public const string SourceLine = "data-ui-source-line";

    public const string SearchDebounce = "data-ui-search-debounce";

    public const string SearchManual = "data-ui-search-manual";

    public const string SearchMinLength = "data-ui-search-min-length";

    /// <summary>On a search's field whose list is the server's answer to <c>OnSearch</c>: the client narrows nothing and shows that answer.</summary>
    public const string SearchAnswered = "data-ui-search-answered";

    public const string SelectClear = "data-ui-select-clear";

    /// <summary>On a multi-select's chip: the key of the option it stands for.</summary>
    public const string SelectChip = "data-ui-select-chip";

    /// <summary>On a multi-select's chips host while a chip stands: the render's first paint, the client's after each change.</summary>
    public const string SelectChips = "data-ui-select-chips";

    /// <summary>On a multi-select's root: how many options it takes at most.</summary>
    public const string SelectMax = "data-ui-select-max";

    /// <summary>On a multi-select's root that takes the reader's own text as chips: its entry is the control the reader types in.</summary>
    public const string SelectFreeText = "data-ui-select-free-text";

    /// <summary>On a free-text multi-select whose first suggestion Enter takes: <c>first-suggestion</c>; absent, the typed text.</summary>
    public const string SelectTagEntry = "data-ui-select-tag-entry";

    /// <summary>On a multi-select whose chips keep the order they were picked in: <c>chosen</c>; absent, option order.</summary>
    public const string SelectOrder = "data-ui-select-order";

    public const string SelectContent = "data-ui-select-content";

    public const string SelectValue = "data-ui-select-value";

    /// <summary>On a single-value select's root while it has no selectable options or only its already-chosen one: the trigger text and chevron dim and the trigger opens no list (<c>select-dom.ts</c> keeps it).</summary>
    public const string SelectLocked = "data-ui-select-locked";

    /// <summary>On a select-shaped root whose list opens anywhere but below from the start edge: the placement's token.</summary>
    public const string SelectPlacement = "data-ui-select-placement";

    public const string SubmitFormId = "data-ui-submit-form-id";

    /// <summary>On a text area whose Enter presses its form's submit button, Shift+Enter breaking the line.</summary>
    public const string SubmitOnEnter = "data-ui-submit-on-enter";

    /// <summary>On a one-line field with <c>OnEnter</c>: Enter commits the value and raises <c>enter</c>, and the field keeps the focus.</summary>
    public const string RunsOnEnter = "data-ui-runs-on-enter";

    /// <summary>On a text field with <c>OnEscape</c>: Escape puts back its last committed value, leaves it and raises <c>escape</c>.</summary>
    public const string RunsOnEscape = "data-ui-runs-on-escape";

    /// <summary>A split button's mode — <c>split</c> or <c>menu</c> — which says whether the main part opens the menu too.</summary>
    public const string SplitMode = "data-ui-split-mode";

    /// <summary>On a split button whose menu opens anywhere but below from its end: the placement's token.</summary>
    public const string SplitPlacement = "data-ui-split-placement";

    /// <summary>On a split button in a row or inside a link: its menu waits in a template the client draws when it is opened.</summary>
    public const string SplitMenuLater = "data-ui-split-menu-later";

    /// <summary>On the template a row's split button menu waits in: the button's component id.</summary>
    public const string SplitMenuTemplate = "data-ui-split-menu-template";

    /// <summary>The pixels a splitter moves per arrow press.</summary>
    public const string SplitterStep = "data-ui-splitter-step";

    /// <summary>On a splitter: the share of the room it divides that the tracks before it hold, 0 to 1 (<c>GridSplitterComponent.Position</c>).</summary>
    public const string SplitterPosition = "data-ui-splitter-position";

    /// <summary>On a pane container: its layout as the controller wrote it, the panes' names in the order of their places.</summary>
    public const string PaneLayout = "data-ui-pane-layout";

    /// <summary>On a pane container's place: the name of the pane added at it, which names the place.</summary>
    public const string PanePlace = "data-ui-pane-place";

    /// <summary>On a pane: its name, as the layout lists it.</summary>
    public const string Pane = "data-ui-pane";

    /// <summary>On a pane that keeps its size wherever it lands (<c>AddPane(…, keepsSize: true)</c>).</summary>
    public const string PaneKeepsSize = "data-ui-pane-keeps-size";

    /// <summary>On a place of a container with such a pane: the cells it was added at, per tier, as JSON (<c>[column, row, columnSpan, rowSpan]</c> or null).</summary>
    public const string PaneCells = "data-ui-pane-cells";

    /// <summary>On such a container: its columns as CSS tracks, as JSON, where a pane may carry its own along them (no splitter sizes them).</summary>
    public const string PaneColumns = "data-ui-pane-columns";

    /// <summary>On such a container: its rows as CSS tracks, as JSON, where a pane may carry its own along them.</summary>
    public const string PaneRows = "data-ui-pane-rows";

    /// <summary>On a table's header cell: the column's key, for the columns engine.</summary>
    public const string TableColumnKey = "data-ui-table-column-key";

    /// <summary>On a table's header cell: the viewport tier below which the column hides.</summary>
    public const string TableHideBelow = "data-ui-table-hide-below";

    /// <summary>On a table's header cell: the author starts the column hidden at every width, which the viewer's own word outranks.</summary>
    public const string TableStartsHidden = "data-ui-table-starts-hidden";

    /// <summary>
    /// On a table's root: the indices of the columns hidden now, which the stylesheet puts out of sight — the author's hidden ones at
    /// render, then the columns engine's reading of them, the tiers and the viewer's word.
    /// </summary>
    public const string TableHidden = "data-ui-table-hidden";

    /// <summary>On a table header's resize handle and on every cell: the 0-based column it belongs to.</summary>
    public const string TableColumn = "data-ui-table-column";

    /// <summary>On the header cell of a column the control owns: the viewer neither sizes it nor moves it.</summary>
    public const string TableFixed = "data-ui-table-fixed";

    /// <summary>On the cells of a table's column of checkboxes.</summary>
    public const string TableSelect = "data-ui-table-select";

    /// <summary>On that column's header cell, which carries the box over the rows the table has drawn.</summary>
    public const string TableSelectAll = "data-ui-table-select-all";

    public const string TabCaption = "data-ui-tab-caption";

    /// <summary>On a tree node's root: the key of the node above it.</summary>
    public const string TreeParent = "data-ui-tree-parent";

    /// <summary>On a tree node's root: the node has children even when none are in the list.</summary>
    public const string TreeChildren = "data-ui-tree-children";

    /// <summary>On a tree node's root: <c>true</c> for a folder a drag drops onto even while empty, <c>false</c> for a node that takes none.</summary>
    public const string TreeFolder = "data-ui-tree-folder";

    /// <summary>On a tree node's root: the node starts unfolded.</summary>
    public const string TreeExpanded = "data-ui-tree-expanded";

    /// <summary>On a tree node's root: the title a rename wrote back.</summary>
    public const string TreeTitle = "data-ui-tree-title";

    /// <summary>On a tree's root: its nodes may be renamed in place.</summary>
    public const string TreeRenamable = "data-ui-tree-renamable";

    /// <summary>On a tree's row: the node was unfolded and its children are being asked for.</summary>
    public const string TreeLoading = "data-ui-tree-loading";

    /// <summary>On a tree node's text: the key of the node it was dropped on.</summary>
    public const string TreeDropTarget = "data-ui-tree-drop-target";

    /// <summary>On a tree's root: its nodes may be dragged onto one another.</summary>
    public const string TreeDraggable = "data-ui-tree-draggable";

    /// <summary>
    /// On an items view's or a table's root: its rows may be dragged to another place among them, or moved by Alt with an arrow along
    /// the way they lie.
    /// </summary>
    public const string RowsDraggable = "data-ui-rows-draggable";

    /// <summary>On an items view's, a table's or a tree's root: a row's removal raises a command, so the Delete key raises it.</summary>
    public const string RowsRemove = "data-ui-rows-remove";

    /// <summary>On an items view's or a table's root: a row is dragged only by its grip (<c>DragHandle</c>), at whichever edge it stands.</summary>
    public const string RowsDragHandle = "data-ui-rows-drag-handle";

    /// <summary>On a drag source's root (<c>DragKind</c>): the kind its rows are offered as, dragged or cut out of it.</summary>
    public const string DragKind = "data-ui-drag-kind";

    /// <summary>On a drag source's root: what a drop may do with its rows, <c>move</c>, <c>copy</c> or both, space-separated.</summary>
    public const string DragEffects = "data-ui-drag-effects";

    /// <summary>On a drag source's root: the id the view gave it, which a drop names as its source; absent for a host given none.</summary>
    public const string DragSource = "data-ui-drag-source";

    /// <summary>On a part inside a row that is not the row's to lift — a grid's open detail: a press there never drags the row.</summary>
    public const string NoRowDrag = "data-ui-no-row-drag";

    /// <summary>On a tree's root: a double click renames rather than opens.</summary>
    public const string TreeRenameOnDoubleClick = "data-ui-tree-rename-dblclick";

    /// <summary>On a tree's root: the Delete key raises nothing, whatever a node says.</summary>
    public const string TreeUnremovable = "data-ui-tree-unremovable";

    public const string TabKey = "data-ui-tab-key";

    /// <summary>On a pinned tab's root: the strip draws its pin, hides its close and refuses to drag it.</summary>
    public const string TabPinned = "data-ui-tab-pinned";

    public const string TabPage = "data-ui-tab-page";

    /// <summary>On a group of actions at a tabs strip's end: the tab they are shown for, while it is in front.</summary>
    public const string TabActions = "data-ui-tab-actions";

    public const string TabsRenamable = "data-ui-tabs-renamable";

    /// <summary>On a tabs view's root: its tabs may be reordered by dragging.</summary>
    public const string TabsDraggable = "data-ui-tabs-draggable";

    /// <summary>On a tabs view's root: the built-in entries its tab menu offers, as space-separated tokens — <c>rename pin delete</c>.</summary>
    public const string TabsMenu = "data-ui-tabs-menu";

    /// <summary>On a tabs view's root: a tab's close raises a command, so its tab menu may offer the remove entry.</summary>
    public const string TabsRemoves = "data-ui-tabs-removes";

    /// <summary>On a tabs view's root: its tabs cannot be closed at all: no caption shows a close, and the strip keeps no room for one.</summary>
    public const string TabsUnremovable = "data-ui-tabs-unremovable";

    /// <summary>On a tabs view's root while none of its tabs can be closed: the strip keeps no room for a close (<c>tabs-view-engine.ts</c> keeps it).</summary>
    public const string TabsNoneRemovable = "data-ui-tabs-none-removable";

    public const string TabsSelected = "data-ui-tabs-selected";

    public const string Template = "data-ui-template";

    public const string TemporalAm = "data-ui-temporal-am";

    /// <summary>The temporal culture pack as JSON; an engine formats a date by the nearest one above the element.</summary>
    public const string TemporalCulture = "data-ui-temporal-culture";

    public const string TemporalDaynames = "data-ui-temporal-daynames";

    /// <summary>On a temporal input editing a period; on the second of its two fields, which holds the period's end.</summary>
    public const string TemporalRange = "data-ui-temporal-range";

    public const string TemporalEnd = "data-ui-temporal-end";

    public const string TemporalDefaultFormat = "data-ui-temporal-default-format";

    public const string TemporalFirstDay = "data-ui-temporal-first-day";

    public const string TemporalFormat = "data-ui-temporal-format";

    /// <summary>A day input's marked days, each <c>yyyy-MM-dd</c>, separated by spaces.</summary>
    public const string TemporalMarkedDays = "data-ui-temporal-marked-days";

    /// <summary>On a day input that offers only its marked days: every other day is disabled.</summary>
    public const string TemporalMarkedOnly = "data-ui-temporal-marked-only";

    public const string TemporalMax = "data-ui-temporal-max";

    /// <summary>On a period: the least distance between its two ends, as a <see cref="System.TimeSpan"/>'s invariant <c>c</c> text, the wire's.</summary>
    public const string TemporalMinDistance = "data-ui-temporal-min-distance";

    public const string TemporalMin = "data-ui-temporal-min";

    public const string TemporalMode = "data-ui-temporal-mode";

    public const string TemporalMonths = "data-ui-temporal-months";

    public const string TemporalMonthsGenitive = "data-ui-temporal-months-genitive";

    public const string TemporalMonthsShort = "data-ui-temporal-months-short";

    /// <summary>On a temporal input whose culture is the page's: a language switch writes its names and default format again.</summary>
    public const string TemporalPageCulture = "data-ui-temporal-page-culture";

    public const string TemporalPm = "data-ui-temporal-pm";

    public const string TemporalStep = "data-ui-temporal-step";

    public const string TemporalStepDirection = "data-ui-temporal-step-direction";

    public const string TemporalStepUnit = "data-ui-temporal-step-unit";

    public const string TemporalToggle = "data-ui-temporal-toggle";

    public const string TemporalWeekdays = "data-ui-temporal-weekdays";

    /// <summary>On a timestamp: how the page writes its instant — <c>date-time</c>, <c>date</c>, <c>time</c> or <c>relative</c>.</summary>
    public const string TimestampFormat = "data-ui-timestamp-format";

    public const string Theme = "data-ui-theme";

    /// <summary>On the <c>style</c> in the head that holds the reader's own colours (<c>WebThemeCssBuilder.BuildColors</c>), after the theme's.</summary>
    public const string ThemeColors = "data-ui-theme-colors";

    /// <summary>On the head's <c>link</c> to the theme's stylesheet, which the reader's own colours stand right after.</summary>
    public const string ThemeStylesheet = "data-ui-theme-sheet";

    /// <summary>The hook the theme switcher's engine finds its root by; a class would be styling. <c>field</c> on the field, empty on the button.</summary>
    public const string ThemeSwitcher = "data-ui-theme-switcher";

    /// <summary>On a theme field's choice and its words in the box: the theme it stands for, as <see cref="Theme"/> spells it.</summary>
    public const string ThemeChoice = "data-ui-theme-choice";

    public const string Tooltip = "data-ui-tooltip";

    public const string TooltipTitle = "data-ui-tooltip-title";

    public const string TooltipImage = "data-ui-tooltip-image";

    public const string TooltipImagePlacement = "data-ui-tooltip-image-placement";

    public const string TooltipPlacement = "data-ui-tooltip-placement";

    /// <summary>On a control speaking through the tooltip of a part inside it: the client shows that part's tooltip, drawn against the part.</summary>
    public const string TooltipMark = "data-ui-tooltip-mark";

    /// <summary>
    /// On an element whose tooltip is shown as written (<c>ITooltipComponent.TooltipPlain</c>): its words, written and pushed, are text,
    /// never read as inline markup.
    /// </summary>
    public const string TooltipPlain = "data-ui-tooltip-plain";

    /// <summary>On a control whose tooltip is all it has to say (a caption's badge): a press shows the tooltip, and the next press hides it.</summary>
    public const string TooltipPress = "data-ui-tooltip-press";

    /// <summary>
    /// On a field rendered as a password: what it holds is a secret whatever its type is switched to later (a value shown in the
    /// clear), so a reload never carries it over in the tab's storage.
    /// </summary>
    public const string SecretField = "data-ui-secret";

    /// <summary>On a text area that grows with its text up to its most rows; the stylesheet's, and the engine's where the browser cannot size a field to its content.</summary>
    public const string TextAreaGrow = "data-ui-text-area-grow";

    /// <summary>On a text component's root: the title an inline rename wrote (<c>IRenamableComponent.RenamedTitle</c>).</summary>
    public const string TextRenamedTitle = "data-ui-text-renamed-title";

    /// <summary>On a text component's root or input header while its title may be renamed in place (<c>IRenamableItemsComponent.Renamable</c>).</summary>
    public const string TextRenamable = "data-ui-text-renamable";

    /// <summary>On the quiet pencil button beside a renamable input header that opens its inline rename field.</summary>
    public const string TextRenameTrigger = "data-ui-text-rename";

    public const string TrimInput = "data-ui-trim-input";

    public const string Triggers = "data-ui-triggers";

    public const string TriggerItems = "data-ui-trigger-items";

    public const string TriggerSearch = "data-ui-trigger-search";

    public const string TriggerClick = "data-ui-trigger-click";

    public const string ValidationMessage = "data-ui-validation-message";

    /// <summary>Marks the one element a component keeps its value on, where that is not the element the reader starts from.</summary>
    public const string ValueHolder = "data-ui-value-holder";

    /// <summary>On the field holding a period's end (<c>EndValue</c>), not its <c>Value</c>: a temporal input's second field, a range slider's end handle.</summary>
    public const string ValueEnd = "data-ui-value-end";

    /// <summary>Names the reader that reads a written value off this element; the names are <see cref="WebValueKinds"/>.</summary>
    public const string ValueKind = "data-ui-value-kind";

    public const string Visibility = "data-ui-visibility";

    public const string VisibilityMd = "data-ui-visibility-md";

    public const string VisibilitySm = "data-ui-visibility-sm";

    public const string VisibilityXl = "data-ui-visibility-xl";

    public const string VisibilityXxl = "data-ui-visibility-xxl";

    public const string WindowMoreAfter = "data-ui-window-more-after";

    public const string WindowMoreBefore = "data-ui-window-more-before";

    /// <summary>On a windowed host: the group of the item just before the window, which the window's first row is headed against.</summary>
    public const string WindowGroupBefore = "data-ui-window-group-before";

    public const string WindowOffset = "data-ui-window-offset";

    public const string WindowSize = "data-ui-window-size";

    /// <summary>On a windowed host: what the source computed over every item the query leaves, by property, as JSON.</summary>
    public const string WindowAggregates = "data-ui-window-aggregates";

    /// <summary>On a windowed host whose window is a page (<c>Paging</c>): the scroll asks for nothing, and a pager asks for a window by offset.</summary>
    public const string WindowPaged = "data-ui-window-paged";

    public const string WindowTotal = "data-ui-window-total";

    /// <summary>On a field with no caption and no <c>AccessibleName</c>: its placeholder names the control as the page translates or patches it.</summary>
    public const string PlaceholderNames = "data-ui-placeholder-names";

    /// <summary>An element's chrome words with their keys (<c>WebWords</c>, <c>strings.write</c>), which a language switch writes again.</summary>
    public const string Words = "data-ui-words";

    /// <summary>
    /// The hook the language switcher's engine finds its root by; a class would be styling. Its value is what the button shows for a
    /// language, <c>code</c> or <c>name</c>, or <c>field</c> on the field.
    /// </summary>
    public const string LanguageSwitcher = "data-ui-language-switcher";

    /// <summary>On a language switcher's choice: the language it switches to.</summary>
    public const string Language = "data-ui-language";

    /// <summary>Marks an input root whose value can be edited in a client-side full-height modal dialog (<c>SetExpandable</c>).</summary>
    public const string FieldExpandable = "data-ui-field-expandable";

    /// <summary>Marks the caption-row button that opens an expandable field's modal dialog.</summary>
    public const string FieldExpand = "data-ui-field-expand";

    /// <summary>JSON map of boolean DOM attributes toggled on an expandable field root while its modal dialog is open.</summary>
    public const string FieldExpandAttrs = "data-ui-field-expand-attrs";

    /// <summary>Appearance modifier class applied to an expandable field root while its modal dialog is open.</summary>
    public const string FieldExpandAppearance = "data-ui-field-expand-appearance";

    /// <summary>Responsive CSS width custom properties applied to an expandable field's modal dialog surface.</summary>
    public const string FieldExpandWidth = "data-ui-field-expand-width";

    /// <summary>On a tabs host: the query parameter key in the page's address that mirrors its selected tab (<c>SetAddressKey</c>).</summary>
    public const string AddressKey = "data-ui-address-key";

    /// <summary>On a tabs host carrying <see cref="AddressKey"/>: its authored static <c>SelectedKey</c>, when set, so returning to it clears the query parameter.</summary>
    public const string TabsDefault = "data-ui-tabs-default";

    /// <summary>On a dialog surface or flyout content panel: the authored surface loading mode (<c>fresh</c>); omitted when <c>subtle</c>.</summary>
    public const string SurfaceLoadingMode = "data-ui-surface-loading-mode";

    /// <summary>On an overlay surface's root component: marks that a controller-bound background refresh is active for the surface's top-center three-dot wave.</summary>
    public const string SurfaceBusy = "data-ui-surface-busy";

    /// <summary>Marks the inert <c>&lt;template&gt;</c> wrapping an unselected tab page's content until first selected.</summary>
    public const string TabTemplate = "data-ui-tab-template";

    /// <summary>Marks the inert <c>&lt;template&gt;</c> wrapping a closed <c>UISideDrawers.Always</c> side drawer until first opened or pinned.</summary>
    public const string DrawerTemplate = "data-ui-drawer-template";

    /// <summary>On the shell root: marks a left side that stands as the bottom bar when <c>UIViewOptions.RailBottomBar</c> is enabled.</summary>
    public const string LeftBar = "data-ui-left-bar";

    /// <summary>On a flyout root anchored by a quiet icon button or switcher: names the anchor's glyph-edge size token.</summary>
    public const string GlyphHung = "data-ui-glyph-hung";

    /// <summary>Marks an element carrying at least one responsive breakpoint custom property (<c>-sm</c>, <c>-md</c>, <c>-xl</c>, <c>-xxl</c>).</summary>
    public const string Responsive = "data-ui-r";

    /// <summary>Marks an element carrying an inline <c>--ui-border-thickness</c> custom property at any tier.</summary>
    public const string HasBorder = "data-ui-has-border";

    /// <summary>Marks an element carrying an inline <c>--ui-border-radius</c> custom property at any tier.</summary>
    public const string HasRadius = "data-ui-has-radius";

    /// <summary>Space-separated corner-shape tokens (<c>pill</c>, <c>md-pill</c>, <c>md-box</c>, …) when any <c>--ui-border-radius</c> tier uses <c>999px</c>.</summary>
    public const string RadiusShape = "data-ui-radius-shape";

    /// <summary>Space-separated horizontal alignment tokens (<c>center</c>, <c>md</c>, <c>md-center</c>, …) mirroring <c>--ui-align-h*</c>.</summary>
    public const string AlignH = "data-ui-align-h";

    /// <summary>Space-separated vertical alignment tokens (<c>center</c>, <c>stretch</c>, <c>md</c>, <c>md-stretch</c>, …) mirroring <c>--ui-align-v*</c>.</summary>
    public const string AlignV = "data-ui-align-v";

    /// <summary>Marks an element carrying an inline <c>--ui-surface-color</c> custom property.</summary>
    public const string HasSurfaceColor = "data-ui-has-surface-color";

    /// <summary>Marks an element carrying an inline <c>--ui-height</c> custom property at any tier.</summary>
    public const string HasHeight = "data-ui-has-height";

    /// <summary>Marks an element whose base <c>--ui-height</c> resolves to <c>var(--ui-fill-height…)</c>.</summary>
    public const string HeightFill = "data-ui-height-fill";

    /// <summary>Marks an element carrying an inline <c>--ui-max-height</c> custom property at any tier.</summary>
    public const string HasMaxHeight = "data-ui-has-max-height";

    /// <summary>Marks an element carrying an inline <c>--ui-padding</c> custom property at any tier.</summary>
    public const string HasPadding = "data-ui-has-padding";

    /// <summary>Marks an element carrying an inline <c>--ui-aspect-ratio</c> custom property at any tier.</summary>
    public const string HasAspect = "data-ui-has-aspect";

    /// <summary>Marks an element carrying an inline <c>--ui-scrollbar-air</c> custom property at any tier.</summary>
    public const string ScrollbarAir = "data-ui-scrollbar-air";

    /// <summary>Marks a container carrying an inline <c>--ui-container-spacing</c> custom property at any tier.</summary>
    public const string HasContainerSpacing = "data-ui-has-container-spacing";

    /// <summary>Marks an items host carrying an inline <c>--ui-items-view-padding</c> custom property at any tier.</summary>
    public const string HasItemsPadding = "data-ui-has-items-padding";

    /// <summary>Marks a slider row carrying an inline <c>--ui-slider-row-box</c> custom property at any tier.</summary>
    public const string HasRowBox = "data-ui-has-row-box";

    /// <summary>Marks an element carrying an explicit inline <c>color</c> declaration.</summary>
    public const string HasColor = "data-ui-has-color";

    /// <summary>Names the active <c>--ui-selected-mark</c> edge (<c>start</c>, <c>none</c>, <c>end</c>, <c>top</c>, <c>bottom</c>).</summary>
    public const string SelectedMark = "data-ui-selected-mark";

    /// <summary>Marks a two-part leading/trailing host that wraps its trailing block onto a second line at the far edge when short of horizontal room.</summary>
    public const string EndsWrap = "data-ui-ends-wrap";

    /// <summary>Marks a field's built-in copy button (<c>ICopyableInputComponent.Copyable</c>).</summary>
    public const string FieldCopy = "data-ui-field-copy";

    /// <summary>Marks a built-in copy button that suppresses the localized "Copied." toast (<c>ICopyableInputComponent.CopyNotification == false</c>).</summary>
    public const string FieldCopySilent = "data-ui-field-copy-silent";
}
