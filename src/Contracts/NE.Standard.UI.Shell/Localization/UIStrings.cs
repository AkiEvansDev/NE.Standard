using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text;
using NE.Colors;
using NE.Standard.UI.Primitives.Localization;

namespace NE.Standard.UI.Shell.Localization;

/// <summary>
/// The framework's own chrome words (a picker's "Today", a strip's "More tabs") as translation keys with their English
/// text; an application translates or overrides one the same way, via its own <see cref="ITranslationSource"/>.
/// </summary>
public static partial class UIStrings
{
    public const string PickerToday = "ui.picker.today";
    public const string PickerNow = "ui.picker.now";
    public const string PickerClear = "ui.picker.clear";
    public const string PickerDone = "ui.picker.done";
    public const string PickerHours = "ui.picker.hours";
    public const string PickerMinutes = "ui.picker.minutes";
    public const string PickerSeconds = "ui.picker.seconds";
    public const string PickerMeridiem = "ui.picker.meridiem";
    public const string PickerStart = "ui.picker.start";
    public const string PickerEnd = "ui.picker.end";
    public const string SliderFrom = "ui.slider.from";
    public const string SliderTo = "ui.slider.to";

    /// <summary>A calendar's arrows, by the page they turn: a month in the days, a year in the months, a decade in the years.</summary>
    public const string PickerPreviousMonth = "ui.picker.month.previous";
    public const string PickerNextMonth = "ui.picker.month.next";
    public const string PickerPreviousYear = "ui.picker.year.previous";
    public const string PickerNextYear = "ui.picker.year.next";
    public const string PickerPreviousDecade = "ui.picker.decade.previous";
    public const string PickerNextDecade = "ui.picker.decade.next";

    /// <summary>The letter a year's digits read as in a date field's placeholder: <c>yyyy</c>, <c>гггг</c>.</summary>
    public const string PickerLetterYear = "ui.picker.letter.year";
    public const string PickerLetterMonth = "ui.picker.letter.month";
    public const string PickerLetterDay = "ui.picker.letter.day";
    public const string PickerLetterHour = "ui.picker.letter.hour";
    public const string PickerLetterMinute = "ui.picker.letter.minute";
    public const string PickerLetterSecond = "ui.picker.letter.second";

    /// <summary>The fallback toast's button that leads to a system notification's address, where the effect names no words.</summary>
    public const string NotificationOpen = "ui.notification.open";

    /// <summary>The toast shown after a value or snippet is copied to the clipboard.</summary>
    public const string NotificationCopied = "ui.notification.copied";

    /// <summary>The name of a message's ×, which hides it where it stands (the <c>UIMessage</c> preset).</summary>
    public const string MessageDismiss = "ui.message.dismiss";

    // The standard actions' names (UIStandardAction): a built-in menu's entry, a row's button, a dialog's × and the Extensions
    // presets alike.
    public const string ActionPin = "ui.action.pin";
    public const string ActionUnpin = "ui.action.unpin";
    public const string ActionOpen = "ui.action.open";
    public const string ActionEdit = "ui.action.edit";
    public const string ActionCopy = "ui.action.copy";
    public const string ActionDuplicate = "ui.action.duplicate";
    public const string ActionSave = "ui.action.save";
    public const string ActionDone = "ui.action.done";
    public const string ActionCancel = "ui.action.cancel";
    public const string ActionClose = "ui.action.close";
    public const string ActionBack = "ui.action.back";
    public const string ActionNew = "ui.action.new";
    public const string ActionDelete = "ui.action.delete";
    public const string ActionMore = "ui.action.more";
    public const string ActionRefresh = "ui.action.refresh";
    public const string ActionSearch = "ui.action.search";
    public const string ActionFilter = "ui.action.filter";
    public const string ActionSettings = "ui.action.settings";
    public const string ActionShare = "ui.action.share";
    public const string ActionDownload = "ui.action.download";
    public const string ActionUpload = "ui.action.upload";
    public const string ActionRename = "ui.action.rename";
    public const string ActionAdd = "ui.action.add";
    public const string ActionRemove = "ui.action.remove";
    public const string ActionSend = "ui.action.send";
    public const string ActionAttach = "ui.action.attach";
    public const string ActionMenu = "ui.action.menu";
    public const string ActionStop = "ui.action.stop";
    public const string ActionUndo = "ui.action.undo";
    public const string ActionRedo = "ui.action.redo";
    public const string ActionSignOut = "ui.action.signout";
    public const string TabsMore = "ui.tabs.more";
    public const string CommandBarMore = "ui.commandbar.more";
    public const string SelectClear = "ui.select.clear";
    public const string SelectPlaceholder = "ui.select.placeholder";
    public const string SelectRemove = "ui.select.remove";

    /// <summary>A tag typed into a full multi-select, refused: <c>{max}</c>.</summary>
    public const string SelectFull = "ui.select.full";

    /// <summary>Every search field's hint: a search's list field, a text input's <c>SetSearch</c>, a menu's search.</summary>
    public const string SearchField = "ui.search.field";
    public const string InputClear = "ui.input.clear";
    public const string BreadcrumbsName = "ui.breadcrumbs.name";

    /// <summary>A pager's name, its four buttons, and a page's number button: <c>{page}</c>.</summary>
    public const string PagerName = "ui.pager.name";
    public const string PagerFirst = "ui.pager.first";
    public const string PagerPrevious = "ui.pager.previous";
    public const string PagerNext = "ui.pager.next";
    public const string PagerLast = "ui.pager.last";
    public const string PagerPage = "ui.pager.page";

    /// <summary>The rows a page holds: <c>{from}</c>, <c>{to}</c> and <c>{total}</c>, or, from a source that does not count, without the total.</summary>
    public const string PagerRange = "ui.pager.range";
    public const string PagerRows = "ui.pager.rows";

    /// <summary>The page-size choice: its button's words, <c>{size}</c> rows a page, and its list's name.</summary>
    public const string PagerSize = "ui.pager.size";
    public const string PagerSizes = "ui.pager.sizes";

    public const string FileUploading = "ui.file.uploading";
    public const string FileCount = "ui.file.count";
    public const string FileFailed = "ui.file.failed";
    public const string FileOversized = "ui.file.oversized";

    /// <summary>The files a multi-file input left out for their size, named: <c>{limit}</c> and <c>{names}</c>.</summary>
    public const string FileLeftOut = "ui.file.leftout";

    /// <summary>The files a shelf took off as their upload failed, named: <c>{names}</c>.</summary>
    public const string FileNotUploaded = "ui.file.notuploaded";

    /// <summary>The cross over a shelf's square that holds a file rather than a picture.</summary>
    public const string FileRemove = "ui.file.remove";

    /// <summary>A file's size with nothing around it: <c>{size}</c>, a <see cref="UIFileSize"/> (<see cref="UIFileSize.Phrase"/>).</summary>
    public const string FileSize = "ui.file.size";
    public const string ColorPicker = "ui.color.picker";
    public const string ColorPalette = "ui.color.palette";
    public const string ColorHex = "ui.color.hex";
    public const string ColorRed = "ui.color.red";
    public const string ColorGreen = "ui.color.green";
    public const string ColorBlue = "ui.color.blue";
    public const string ColorFactor = "ui.color.factor";
    public const string ColorOpacity = "ui.color.opacity";
    public const string ColorChoose = "ui.color.choose";
    public const string PickerOpen = "ui.picker.open";
    public const string InputExpand = "ui.input.expand";
    public const string FileChoose = "ui.file.choose";
    public const string SplitterName = "ui.splitter.name";

    /// <summary>The name of a pane's grip, which carries the pane to another place in its pane container.</summary>
    public const string PaneMove = "ui.pane.move";

    /// <summary>A pane's grip where the pane has a title, which <c>{name}</c> holds.</summary>
    public const string PaneGrip = "ui.pane.grip";

    /// <summary>What a screen reader hears as the keyboard lifts a pane, aims it at a place and puts it back.</summary>
    public const string PaneLifted = "ui.pane.lifted";
    public const string PaneTarget = "ui.pane.target";
    public const string PaneBack = "ui.pane.back";

    /// <summary>What a screen reader hears after any keyboard move — a row's, a column's, a node's, a pane's: its place, <c>{index}</c> of <c>{count}</c>.</summary>
    public const string MoveDone = "ui.move.done";
    public const string SplitButtonMore = "ui.split.more";
    public const string ImageChoose = "ui.image.choose";
    public const string ImageChange = "ui.image.change";
    public const string ImageRemove = "ui.image.remove";

    /// <summary>The crop dialog an image input opens on a chosen picture (<c>SetCrop</c>), and a picture it cannot open.</summary>
    public const string ImageCropTitle = "ui.crop.title";
    public const string ImageCropFrame = "ui.crop.frame";
    public const string ImageCropZoom = "ui.crop.zoom";
    public const string ImageCropApply = "ui.crop.apply";
    public const string ImageCropCancel = "ui.crop.cancel";
    public const string ImageUnreadable = "ui.image.unreadable";

    /// <summary>The picture shown full size over the page (<c>ShowImageEffect</c>): its name, its set's arrows and counter.</summary>
    public const string LightboxName = "ui.lightbox.name";
    public const string LightboxPrevious = "ui.lightbox.previous";
    public const string LightboxNext = "ui.lightbox.next";
    public const string LightboxCounter = "ui.lightbox.counter";

    public const string ItemsEmpty = "ui.items.empty";
    public const string CollapseToggle = "ui.collapse.toggle";
    public const string SideOpen = "ui.side.open";

    /// <summary>The name of the left side's landmark, and of its drawer, where its menu has no name of its own.</summary>
    public const string LeftPanel = "ui.side.left";

    /// <summary>The name of the right side's landmark, and of its drawer, where its menu has no name of its own.</summary>
    public const string RightPanel = "ui.side.right";

    /// <summary>The name of an open drawer's own switch, which puts the drawer away there rather than folding its side.</summary>
    public const string SideClose = "ui.side.close";

    /// <summary>The name of a drawer's pin, pressed as the side is pinned: from the medium breakpoint up it then stands in its column.</summary>
    public const string SidePin = "ui.side.pin";

    public const string ThemeSwitch = "ui.theme.switch";

    /// <summary>The theme switcher's field's caption where the author gives none.</summary>
    public const string ThemeField = "ui.theme.field";

    /// <summary>The theme field's three choices: the light theme, the dark one, and the platform's preference.</summary>
    public const string ThemeLight = "ui.theme.light";
    public const string ThemeDark = "ui.theme.dark";
    public const string ThemeSystem = "ui.theme.system";
    public const string LanguageSwitch = "ui.language.switch";
    public const string LanguageCurrent = "ui.language.current";

    /// <summary>The language switcher's field's caption where the author gives none.</summary>
    public const string LanguageField = "ui.language.field";
    public const string NotFoundTitle = "ui.notfound.title";
    public const string NotFoundDescription = "ui.notfound.description";

    /// <summary>The not-found page's tab title.</summary>
    public const string NotFoundPageTitle = "ui.notfound.page";
    public const string ErrorTitle = "ui.error.title";
    public const string ErrorMessage = "ui.error.message";

    /// <summary>The not-found and error pages' way back to the application's root.</summary>
    public const string StatusHome = "ui.status.home";
    public const string CommandRefused = "ui.command.refused";
    public const string CommandBusy = "ui.command.busy";
    public const string CommandRateLimited = "ui.command.rate_limited";
    public const string CommandFailed = "ui.command.failed";
    public const string ValueFormat = "ui.value.format";

    /// <summary>A value past its field's bound, the bound as the field shows it: a number's <c>{max}</c> and <c>{min}</c>, a moment's.</summary>
    public const string ValueAtMost = "ui.value.max";
    public const string ValueAtLeast = "ui.value.min";
    public const string ValueMinLength = "ui.value.length.min";
    public const string ValueMaxLength = "ui.value.length.max";
    public const string ValueRange = "ui.value.range";
    public const string ValueNotAfter = "ui.value.after";
    public const string ValueNotBefore = "ui.value.before";

    /// <summary>A period's end typed nearer the other than its least distance and written back: the earliest end, the latest start it takes.</summary>
    public const string ValueEndTooNear = "ui.value.near.end";
    public const string ValueStartTooNear = "ui.value.near.start";

    /// <summary>A day typed into a field that offers only its marked days, not one of them, and written back.</summary>
    public const string ValueDayNotOffered = "ui.value.unmarked";
    public const string TreeLoading = "ui.tree.loading";
    public const string ConnectionLost = "ui.connection.lost";
    public const string ConnectionReload = "ui.connection.reload";

    /// <summary>The passing notice while the page's connection is coming back, after a grace a short drop never outlasts.</summary>
    public const string ConnectionReconnecting = "ui.connection.reconnecting";

    /// <summary>A press that waited for the page to reconnect past its bound and was dropped unsent.</summary>
    public const string CommandExpired = "ui.command.expired";

    /// <summary>A field's value not sent after a drop, because another writer changed the field meanwhile; the reader's next edit sends it.</summary>
    public const string ValueConflict = "ui.value.conflict";

    /// <summary>The framework's own question before a page holding unsaved work is left (<c>ConfirmLeaveEffect</c>).</summary>
    public const string LeaveTitle = "ui.leave.title";
    public const string LeaveMessage = "ui.leave.message";
    public const string LeaveConfirm = "ui.leave.confirm";
    public const string LeaveStay = "ui.leave.stay";

    /// <summary>An action bar's name, and its "more" that opens the context menu it is a view of (<c>SetActionBar</c>).</summary>
    public const string ActionBarName = "ui.actionbar.name";
    public const string ActionBarMore = "ui.actionbar.more";

    /// <summary>The row atop a list opened from a phone's sheet, back to the list under it: <c>{entry}</c> is the entry it opened from.</summary>
    public const string SheetBack = "ui.sheet.back";

    /// <summary>A tab's close where the tab has a title, which <c>{title}</c> holds.</summary>
    public const string TabsClose = "ui.tabs.close";

    /// <summary>The cross over a shelf's square that names what it takes away: <c>{name}</c>, the picture's or the file's name.</summary>
    public const string ShelfRemove = "ui.shelf.remove";

    /// <summary>A toast's close, named by the toast: <c>{title}</c>, its title, else its message.</summary>
    public const string NotificationClose = "ui.notification.close";

    /// <summary>A spinner's name where it shows no words of its own.</summary>
    public const string SpinnerLoading = "ui.spinner.loading";

    /// <summary>A row's checkbox name for a screen reader, and the checkbox over the rows.</summary>
    public const string TableSelectRow = "ui.table.select.row";
    public const string TableSelectAll = "ui.table.select.all";

    private const string ColorNamePrefix = "ui.color.name.";

    // Before English, which lists them: static initializers run in the order they are written.
    private static readonly FrozenDictionary<ColorName, string> ColorNameKeys = Enum.GetValues<ColorName>()
        .ToFrozenDictionary(static name => name, static name => ColorNamePrefix + SplitName(name.ToString(), '-', lowerFirst: true));

    /// <summary>
    /// The English text by key. A <c>{name}</c> in a value is a placeholder the writer fills.
    /// </summary>
    public static FrozenDictionary<string, string> English { get; } = WithColorNames(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [PickerToday] = "Today",
        [PickerNow] = "Now",
        [PickerClear] = "Clear",
        [PickerDone] = "Done",
        [PickerPreviousMonth] = "Previous month",
        [PickerNextMonth] = "Next month",
        [PickerPreviousYear] = "Previous year",
        [PickerNextYear] = "Next year",
        [PickerPreviousDecade] = "Previous decade",
        [PickerNextDecade] = "Next decade",
        [PickerHours] = "Hours",
        [PickerMinutes] = "Minutes",
        [PickerSeconds] = "Seconds",
        [PickerMeridiem] = "AM/PM",
        [PickerStart] = "Start",
        [PickerEnd] = "End",
        [SliderFrom] = "From",
        [SliderTo] = "To",
        [PickerLetterYear] = "y",
        [PickerLetterMonth] = "M",
        [PickerLetterDay] = "d",
        [PickerLetterHour] = "H",
        [PickerLetterMinute] = "m",
        [PickerLetterSecond] = "s",
        [NotificationOpen] = "Open",
        [NotificationCopied] = "Copied.",
        [MessageDismiss] = "Dismiss",
        [ActionPin] = "Pin",
        [ActionUnpin] = "Unpin",
        [ActionOpen] = "Open",
        [ActionEdit] = "Edit",
        [ActionCopy] = "Copy",
        [ActionDuplicate] = "Duplicate",
        [ActionSave] = "Save",
        [ActionDone] = "Done",
        [ActionCancel] = "Cancel",
        [ActionClose] = "Close",
        [ActionBack] = "Back",
        [ActionNew] = "New",
        [ActionDelete] = "Delete",
        [ActionMore] = "More",
        [ActionRefresh] = "Refresh",
        [ActionSearch] = "Search",
        [ActionFilter] = "Filter",
        [ActionSettings] = "Settings",
        [ActionShare] = "Share",
        [ActionDownload] = "Download",
        [ActionUpload] = "Upload",
        [ActionRename] = "Rename",
        [ActionAdd] = "Add",
        [ActionRemove] = "Remove",
        [ActionSend] = "Send",
        [ActionAttach] = "Attach",
        [ActionMenu] = "Menu",
        [ActionStop] = "Stop",
        [ActionUndo] = "Undo",
        [ActionRedo] = "Redo",
        [ActionSignOut] = "Sign out",
        [TabsMore] = "More tabs",
        [CommandBarMore] = "More commands",
        [SelectClear] = "Clear selection",
        [SelectPlaceholder] = "Select…",
        [SelectRemove] = "Remove {label}",
        [SelectFull] = "No more than {max}.",
        [SearchField] = "Search",
        [InputClear] = "Clear",
        [BreadcrumbsName] = "Breadcrumb",
        [PagerName] = "Pages",
        [PagerFirst] = "First page",
        [PagerPrevious] = "Previous page",
        [PagerNext] = "Next page",
        [PagerLast] = "Last page",
        [PagerPage] = "Page {page}",
        [PagerRange] = "{from}–{to} of {total}",
        [PagerRows] = "{from}–{to}",
        [PagerSize] = "{size} per page",
        [PagerSizes] = "Rows per page",
        [FileUploading] = "Uploading… {percent}%",
        [FileCount] = "{count} files",
        [FileFailed] = "Upload failed.",
        [FileOversized] = "The file is larger than {limit}.",
        [FileLeftOut] = "Left out as larger than {limit}: {names}.",
        [FileNotUploaded] = "Could not upload: {names}.",
        [FileRemove] = "Remove the file",
        [FileSize] = "{size}",
        [ColorPicker] = "Picker",
        [ColorPalette] = "Palette",
        [ColorHex] = "Hex",
        [ColorRed] = "R",
        [ColorGreen] = "G",
        [ColorBlue] = "B",
        [ColorFactor] = "Factor",
        [ColorOpacity] = "Opacity",
        [ColorChoose] = "Choose a colour",
        [PickerOpen] = "Open the picker",
        [FileChoose] = "Choose files",
        [SplitterName] = "Resize",
        [PaneMove] = "Move the panel",
        [PaneGrip] = "Move {name}",
        [PaneLifted] = "Lifted: the arrow keys choose a place, Space or Enter puts the panel there, Escape puts it back",
        [PaneTarget] = "Place {index} of {count}",
        [PaneBack] = "Put back",
        [MoveDone] = "Moved to {index} of {count}",
        [SplitButtonMore] = "More actions",
        [ImageChoose] = "Choose a picture",
        [ImageChange] = "Change the picture",
        [ImageRemove] = "Remove the picture",
        [ImageCropTitle] = "Crop the picture",
        [ImageCropFrame] = "The picture in the frame: drag it or use the arrow keys to move it, the wheel or + and − to zoom",
        [ImageCropZoom] = "Zoom",
        [ImageCropApply] = "Done",
        [ImageCropCancel] = "Cancel",
        [ImageUnreadable] = "The picture could not be opened.",
        [LightboxName] = "Picture",
        [LightboxPrevious] = "Previous picture",
        [LightboxNext] = "Next picture",
        [LightboxCounter] = "{index} of {count}",
        [ItemsEmpty] = "Nothing to show.",
        [InputExpand] = "Expand",
        [CollapseToggle] = "Expand or collapse",
        [SideOpen] = "Open the side panel",
        [LeftPanel] = "Left panel",
        [RightPanel] = "Right panel",
        [SideClose] = "Close the side panel",
        [SidePin] = "Pin the side panel",
        [ThemeSwitch] = "Switch theme",
        [ThemeField] = "Theme",
        [ThemeLight] = "Light",
        [ThemeDark] = "Dark",
        [ThemeSystem] = "System",
        [LanguageSwitch] = "Language: {language} ({code}), switch to {other} ({otherCode})",
        [LanguageCurrent] = "Language: {language} ({code})",
        [LanguageField] = "Language",
        [NotFoundTitle] = "Page not found",
        [NotFoundDescription] = "The page you are looking for does not exist.",
        [NotFoundPageTitle] = "Page not found",
        [ErrorTitle] = "Something went wrong",
        [ErrorMessage] = "Something went wrong. Please try again.",
        [StatusHome] = "Go to the home page",
        [CommandRefused] = "You are not allowed to do that.",
        [CommandBusy] = "That is already running.",
        [CommandRateLimited] = "Too many attempts. Try again shortly.",
        [CommandFailed] = "Something went wrong. Please try again.",
        [ValueFormat] = "The value does not match the expected format.",
        [ValueAtMost] = "At most {max}.",
        [ValueAtLeast] = "At least {min}.",
        [ValueMinLength] = "At least {min} characters.",
        [ValueMaxLength] = "At most {max} characters.",
        [ValueRange] = "Between {min} and {max}.",
        [ValueNotAfter] = "Not after {max}.",
        [ValueNotBefore] = "Not before {min}.",
        [ValueEndTooNear] = "The end no earlier than {min}.",
        [ValueStartTooNear] = "The start no later than {max}.",
        [ValueDayNotOffered] = "That day cannot be chosen.",
        [TreeLoading] = "Loading…",
        [ConnectionLost] = "The connection to the server was lost. Reload the page to go on.",
        [ConnectionReload] = "Reload",
        [ConnectionReconnecting] = "Reconnecting…",
        [CommandExpired] = "The connection was away too long, so that was not done. Try again.",
        [ValueConflict] = "Changed elsewhere meanwhile. Edit to keep yours.",
        [LeaveTitle] = "Leave without saving?",
        [LeaveMessage] = "The changes on this page are not saved and will be lost.",
        [LeaveConfirm] = "Leave",
        [LeaveStay] = "Stay",
        [ActionBarName] = "Actions",
        [ActionBarMore] = "More actions",
        [SheetBack] = "Back from {entry}",
        [TabsClose] = "Close {title}",
        [ShelfRemove] = "Remove {name}",
        [NotificationClose] = "Close {title}",
        [SpinnerLoading] = "Loading",
        [TableSelectRow] = "Select row",
        [TableSelectAll] = "Select all rows"
    }).ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// The key a palette colour's name is shown by — <c>ui.color.name.</c> and the name in kebab case (<c>ui.color.name.iron-fog</c>),
    /// its English the name in words ("Iron fog"); the colour's identifier stays the enum's name.
    /// </summary>
    public static string ColorNameKey(ColorName name)
        => ColorNameKeys.TryGetValue(name, out var key) ? key : ColorNamePrefix + SplitName(name.ToString(), '-', lowerFirst: true);

    private static Dictionary<string, string> WithColorNames(Dictionary<string, string> words)
    {
        foreach (KeyValuePair<ColorName, string> name in ColorNameKeys)
            words[name.Value] = SplitName(name.Key.ToString(), ' ', lowerFirst: false);

        return words;
    }

    /// <summary>A palette name's words, split where a capital starts one and lower-cased after the first: "IronFog" as "Iron fog".</summary>
    private static string SplitName(string name, char separator, bool lowerFirst)
    {
        StringBuilder text = new(name.Length + 4);

        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
                _ = text.Append(separator).Append(char.ToLowerInvariant(name[i]));
            else
                _ = text.Append(i == 0 && lowerFirst ? char.ToLowerInvariant(name[i]) : name[i]);
        }

        return text.ToString();
    }

    /// <summary>The built-in source every translator starts from.</summary>
    /// <remarks>
    /// It answers in English for <em>any</em> language, so a word an application has not translated still reads rather than showing its key.
    /// </remarks>
    public static ITranslationSource Source { get; } = new BuiltInSource();

    /// <summary>
    /// Resolves every key for <paramref name="language"/> through <paramref name="translator"/> — the framework's own and
    /// each package's — what a page hands its client.
    /// </summary>
    public static Dictionary<string, string> Resolve(ITranslator translator, string language, IEnumerable<IUIStringsSource>? packages = null)
    {
        ArgumentNullException.ThrowIfNull(translator);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        Dictionary<string, string> resolved = new(English.Count, StringComparer.Ordinal);

        foreach (var key in English.Keys)
            resolved[key] = translator.Translate(language, key) ?? English[key];

        if (packages is null)
            return resolved;

        foreach (IUIStringsSource package in packages)
        {
            ArgumentNullException.ThrowIfNull(package);

            foreach (KeyValuePair<string, string> word in package.English)
                resolved[word.Key] = translator.Translate(language, word.Key) ?? word.Value;
        }

        return resolved;
    }

    /// <summary>
    /// Every framework and package word with its English, one table: what a translator falls back to.
    /// </summary>
    /// <exception cref="InvalidOperationException">Two packages name one key, or a package names a framework key.</exception>
    public static FrozenDictionary<string, string> List(IEnumerable<IUIStringsSource>? packages = null)
    {
        if (packages is null)
            return English;

        Dictionary<string, string>? words = null;

        foreach (IUIStringsSource package in packages)
        {
            ArgumentNullException.ThrowIfNull(package);

            words ??= new Dictionary<string, string>(English, StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> word in package.English)
            {
                // A package word is its own: two packages naming one key, or a package naming a framework key, is a mistake in the package, not a translation.
                if (!words.TryAdd(word.Key, word.Value))
                    throw new InvalidOperationException($"Client string '{word.Key}' is defined more than once.");
            }
        }

        return words is null ? English : words.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>
    /// Every framework and package word translated into <paramref name="language"/>, one table: what an application that takes the
    /// framework's words in that language gets. Empty where none of them ships it; the English is <see cref="List(IEnumerable{IUIStringsSource}?)"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Two sources translate one key.</exception>
    public static FrozenDictionary<string, string> List(string language, IEnumerable<IUIStringsSource>? packages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        Dictionary<string, string>? words = Translations.TryGetValue(language, out IReadOnlyDictionary<string, string>? core)
            ? new Dictionary<string, string>(core, StringComparer.Ordinal)
            : null;

        if (packages is not null)
        {
            foreach (IUIStringsSource package in packages)
            {
                ArgumentNullException.ThrowIfNull(package);

                if (!package.Translations.TryGetValue(language, out IReadOnlyDictionary<string, string>? shipped))
                    continue;

                words ??= [with(StringComparer.Ordinal)];

                foreach (KeyValuePair<string, string> word in shipped)
                {
                    // As with the English: a package translating another's word, or the framework's, is a mistake in the package.
                    if (!words.TryAdd(word.Key, word.Value))
                        throw new InvalidOperationException($"Client string '{word.Key}' is translated into '{language}' more than once.");
                }
            }
        }

        return words is null ? [] : words.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>
    /// Creates every public <see cref="IUIStringsSource"/> with a parameterless constructor the assemblies declare — a package's
    /// words without the container its registration goes through.
    /// </summary>
    public static IReadOnlyList<IUIStringsSource> Discover(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        List<IUIStringsSource> sources = [];

        foreach (Assembly assembly in assemblies)
        {
            ArgumentNullException.ThrowIfNull(assembly);

            foreach (Type type in assembly.GetExportedTypes().OrderBy(static type => type.FullName, StringComparer.Ordinal))
            {
                if (type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters && typeof(IUIStringsSource).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) is not null)
                    sources.Add((IUIStringsSource)Activator.CreateInstance(type)!);
            }
        }

        return sources;
    }

    /// <summary>
    /// The framework and package keys <paramref name="source"/> has no word for in <paramref name="language"/>, in key order.
    /// </summary>
    public static IReadOnlyList<string> Missing(ITranslationSource source, string language, IEnumerable<IUIStringsSource>? packages = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        List<string> missing = [];

        foreach (var key in List(packages).Keys)
        {
            if (!source.TryTranslate(language, key, out _))
                missing.Add(key);
        }

        missing.Sort(StringComparer.Ordinal);

        return missing;
    }

    private sealed class BuiltInSource : ITranslationSource
    {
        public IReadOnlyList<string> Languages { get; } = ["en"];

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? value)
            => English.TryGetValue(key, out value);

        public IReadOnlyDictionary<string, string>? ListWords(string language)
            => English;
    }
}
