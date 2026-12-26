using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Files;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A small enum a command argument can target, so an undefined ordinal has something to be refused against.</summary>
internal enum UITestPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

internal sealed partial class UITestItem : RecursiveObservable, IBindableItem, IContentItem
{
    public UITestItem() { }

    public UITestItem(string id, string title)
    {
        Id = id;
        Title = title;
    }

    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary>Whether the item's words are content, which a push of its title must carry to the page.</summary>
    public bool IsContent { get; init; }

    [RecursiveMember]
    public partial string Title { get; set; } = "";

    [RecursiveMember]
    public partial string Detail { get; set; } = "";

    [RecursiveMember]
    public partial string UnboundNote { get; set; } = "";
}

/// <summary>A row with two nested collections, one per template variant, so only the worn variant's is stamped.</summary>
internal sealed partial class UITestVariantItem(string id, string title) : RecursiveObservable, IBindableItem, IContentItem
{
    public string Id { get; init; } = id;

    /// <summary>Whether the row's own words are content; its nested items answer for themselves.</summary>
    public bool IsContent { get; init; }

    [RecursiveMember]
    public partial string Title { get; set; } = title;

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> AItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> BItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Menu { get; } = [];
}

/// <summary>A tree node with a menu of its own: the entries travel with the item.</summary>
internal sealed partial class UITestActionNode : TreeNode
{
    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Actions { get; } = [];
}

internal sealed partial class UITestController : UIControllerBase
{
    private readonly TaskCompletionSource _backgroundStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _releaseBackground = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _secondBackgroundStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _releaseSecondBackground = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    [RecursiveMember]
    public partial UITestItem CurrentItem { get; set; } = new("current", "Current");

    /// <summary>Bound, not literal, so a test can drive it to an ordinal <see cref="UITestPriority"/> does not define.</summary>
    [RecursiveMember]
    public partial int PriorityOrdinal { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Items { get; } = [];

    public bool Initialized { get; private set; }
    public int ClickCount { get; private set; }
    public int AnonymousClickCount { get; private set; }
    public string? LastArgument { get; private set; }

    /// <summary>The connection a command ran for — what a runtime shared by several tabs has to get right.</summary>
    public string? LastInvokerInstanceId { get; private set; }

    public bool RuntimeExceptionHandled { get; private set; }
    public string? RuntimeExceptionOperation { get; private set; }
    internal bool ThrowFromRuntimeExceptionHandler { get; set; }
    internal bool RequestFullResyncOnRuntimeException { get; set; }
    internal UICommandResult? RuntimeExceptionCommandResult { get; set; }

    public Task BackgroundStarted => _backgroundStarted.Task;
    public Task SecondBackgroundStarted => _secondBackgroundStarted.Task;

    /// <summary>What <c>Context.Handle</c> read at entry and again after resuming from the await — a concurrency test compares.</summary>
    public string? FirstBackgroundHandleIdBefore { get; private set; }
    public string? FirstBackgroundHandleIdAfter { get; private set; }
    public string? SecondBackgroundHandleIdBefore { get; private set; }
    public string? SecondBackgroundHandleIdAfter { get; private set; }

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        Initialized = true;
        return Task.CompletedTask;
    }

    [UICommand]
    internal void Click()
    {
        ClickCount++;
        LastInvokerInstanceId = Context.Handle.Instance.Id;
    }

    /// <summary>The argument is bound to <see cref="PriorityOrdinal"/>, so an out-of-range ordinal reaches the invoker at runtime.</summary>
    [UICommand]
    internal void SetPriority(UITestPriority priority)
        => LastPriority = priority;

    public UITestPriority? LastPriority { get; private set; }

    [UICommand]
    internal void SetTitleFromCommand()
        => Title = "FromCommand";

    [UICommand]
    internal void SetTitleFromCurrentItem(UITestItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        LastArgument = item.Id;
        Title = item.Title;
    }

    /// <summary>Takes two keys the event named itself, by their places in its chain rather than by any item scope.</summary>
    [UICommand]
    internal void SetTitleFromEventKeys(string first, string second)
        => Title = $"{first}+{second}";

    [UICommand]
    internal UICommandResult NavigateToError()
        => UICommandResult.Ok(
        [
            new NavigateEffect(new UINavigationRequest
            {
                Route = "/error"
            })
        ]);

    [UICommand]
    [UIAllowAnonymous]
    internal void AnonymousClick()
        => AnonymousClickCount++;

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal async Task BackgroundWork(CancellationToken cancellationToken)
    {
        FirstBackgroundHandleIdBefore = Context.Handle.Instance.Id;
        _backgroundStarted.SetResult();

        await _releaseBackground.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        // Read again after resuming: a second command's invocation may have run concurrently in between.
        FirstBackgroundHandleIdAfter = Context.Handle.Instance.Id;
        Title = "BackgroundDone";
    }

    /// <summary>A second, independently-gated background command — lets a test hold two invocations in flight at once.</summary>
    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal async Task SecondBackgroundWork(CancellationToken cancellationToken)
    {
        SecondBackgroundHandleIdBefore = Context.Handle.Instance.Id;
        _secondBackgroundStarted.SetResult();

        await _releaseSecondBackground.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        SecondBackgroundHandleIdAfter = Context.Handle.Instance.Id;
    }

    [UICommand]
    internal void ThrowingCommand()
        => throw new InvalidOperationException("Command failed.");

    [UICommand]
    internal async Task ShowDialog(CancellationToken cancellationToken)
        => _ = await Context.Dialogs.ShowAsync(Context.Handle, "test-dialog", cancellationToken).ConfigureAwait(false);

    [UICommand]
    internal void CancelledCommand(CancellationToken cancellationToken)
        => cancellationToken.ThrowIfCancellationRequested();

    public void ReleaseBackground()
        => _releaseBackground.SetResult();

    public void ReleaseSecondBackground()
        => _releaseSecondBackground.SetResult();

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (ThrowFromRuntimeExceptionHandler)
            throw new InvalidOperationException("Runtime exception handler failed.");

        RuntimeExceptionHandled = true;
        RuntimeExceptionOperation = context.Operation;
        Title = "RuntimeError";

        RuntimeExceptionResult result = RequestFullResyncOnRuntimeException
            ? RuntimeExceptionResult.FullResync(RuntimeExceptionCommandResult)
            : RuntimeExceptionCommandResult is null
                ? RuntimeExceptionResult.Empty
                : RuntimeExceptionResult.CommandResult(RuntimeExceptionCommandResult);

        return Task.FromResult(result);
    }
}

internal sealed class ThrowingResolvableValue : IUIResolvableValue
{
    public object Resolve(IUIReferenceResolver resolver)
        => throw new InvalidOperationException("Resolve failed.");
}

internal sealed class CustomResolvableValue : IUIResolvableValue
{
    private readonly object _value;

    public CustomResolvableValue(object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        _value = value;
    }

    public object Resolve(IUIReferenceResolver resolver)
        => _value;
}

internal sealed partial class UIHostRuntimeScenarioController : UIControllerBase
{
    private readonly TaskCompletionSource _backgroundStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _releaseBackground = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Items { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestVariantItem> VariantItems { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestActionNode> Nodes { get; } = [];

    /// <summary>A collection a test can assign a whole new instance to — the <c>Set</c> path, not <c>Reset</c>.</summary>
    [RecursiveMember]
    public partial RecursiveCollection<UITestItem> SwappableItems { get; set; } = [];

    [RecursiveMember(false)]
    public UITestMessageItemSource Messages { get; } = new();

    [RecursiveMember(false)]
    public UITestFeedSource Feed { get; } = new();

    /// <summary>What a group header's press last handed over: the group it heads and the item it is drawn from.</summary>
    public (string? Group, string Anchor)? LastGroupPress { get; private set; }

    /// <summary>What the windowed host's filter reads; empty by default, so the rule is inactive.</summary>
    [RecursiveMember]
    public partial string MessageFilter { get; set; } = "";

    [RecursiveMember]
    public partial string LastUploadFileName { get; set; } = "";

    [RecursiveMember]
    public partial DateOnly? ShipDate { get; set; }

    /// <summary>Left null on purpose — what a binding carries when the controller holds nothing.</summary>
    [RecursiveMember]
    public partial string? UnsetTitle { get; set; }

    /// <summary>The same, onto a property whose only default is the registered one.</summary>
    [RecursiveMember]
    public partial UITextAlignment? UnsetTextAlignment { get; set; }

    [RecursiveMember]
    public partial UIItemsView? RuntimeItemsView { get; set; }

    [RecursiveMember]
    public partial IUIResolvableValue? RuntimeResolvableValue { get; set; }

    public bool Initialized { get; private set; }
    public bool RuntimeExceptionHandled { get; private set; }
    public string? LastRuntimeExceptionOperation { get; private set; }

    public Exception? LastRuntimeException { get; private set; }

    internal bool ThrowFromRuntimeExceptionHandler { get; set; }
    internal bool RequestFullResyncOnRuntimeException { get; set; }
    internal UICommandResult? RuntimeExceptionCommandResult { get; set; }

    public Task BackgroundStarted => _backgroundStarted.Task;

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        Initialized = true;
        return Task.CompletedTask;
    }

    [UICommand]
    internal void SetTitleFromCommand()
        => Title = "FromCommand";

    /// <summary>Writes a distinct <see cref="Title"/> every time, so a concurrency test can tell two updates apart.</summary>
    [UICommand]
    internal void BumpTitle()
        => Title = $"bump-{++BumpCount}";

    public int BumpCount { get; private set; }

    [UICommand]
    internal void SetTitleFromCurrentItem(UITestItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        Title = item.Title;
    }

    /// <summary>Takes both scopes a click in a nested static items view sits in: the enclosing row and the entry's key.</summary>
    [UICommand]
    internal void SetTitleFromNestedEntry(string row, string entry)
        => Title = $"{row}/{entry}";

    /// <summary>Takes all three scopes a click three items views deep sits in: the outer row's key, the middle entry's title, the inner entry's key.</summary>
    [UICommand]
    internal void SetTitleFromDeepEntry(string row, string middle, string entry)
        => Title = $"{row}/{middle}/{entry}";

    /// <summary>Takes two keys the event named itself, by their places in its chain rather than by any item scope.</summary>
    [UICommand]
    internal void SetTitleFromEventKeys(string first, string second)
        => Title = $"{first}+{second}";

    /// <summary>A windowed feed's group header pressed.</summary>
    [UICommand]
    internal void OpenGroup(string? group, string anchor)
        => LastGroupPress = (group, anchor);

    /// <summary>Turns the feed's first message to the other variant and gives it another menu, in one command.</summary>
    [UICommand]
    internal void FlipFeedItem()
    {
        UITestFeedItem item = Feed.Items[0];

        item.Kind = "b";
        item.Menu.Clear();
        item.Menu.Add(new MenuItem { Id = "unpin", Title = "Unpin" });
    }

    /// <summary>An author-declared list's group header pressed.</summary>
    [UICommand]
    internal void OpenStaticGroup(string? group, string anchor)
        => LastGroupPress = (group, anchor);

    /// <summary>Moves a row to the index its drop gave, as an application's move command does.</summary>
    [UICommand]
    internal void MoveVariantItem(string id, int index)
        => VariantItems.Move(VariantItems.IndexOf(VariantItems.First(item => item.Id == id)), index);

    /// <summary>Moves a row of a row's own list: the outer row by the event's first key, the inner one by its own.</summary>
    [UICommand]
    internal void MoveChild(string row, string id, int index)
    {
        RecursiveCollection<UITestItem> children = VariantItems.First(item => item.Id == row).AItems;

        children.Move(children.IndexOf(children.First(item => item.Id == id)), index);
    }

    /// <summary>Three rows added one by one, as a controller's loop does.</summary>
    [UICommand]
    internal void AddThreeItems()
    {
        for (var i = 1; i <= 3; i++)
            Items.Add(new UITestItem($"added-{i}", $"Added {i}"));
    }

    [UICommand]
    internal void MoveItem(string id, int index)
        => Items.Move(Items.IndexOf(Items.First(item => item.Id == id)), index);

    /// <summary>Items of the card kind dropped on the view's target: what the drop said, written into the title.</summary>
    [UICommand]
    internal void TakeCards(UIDrop drop)
        => Title = $"{drop.Kind}:{drop.Source}:{string.Join(",", drop.Keys)}@{drop.Index?.ToString(CultureInfo.InvariantCulture) ?? "-"}:{drop.Folder ?? "-"}:{drop.Effect}";

    /// <summary>The move of a list that registered it before setting its template.</summary>
    [UICommand]
    internal void MoveItemNamedFirst(string id, int index)
        => MoveItem(id, index);

    /// <summary>Takes only the row's key, resolved (and refused) against a bound — not static — collection.</summary>
    [UICommand]
    internal void SelectItemByKey(string key)
        => SelectedItemKey = key;

    public string? SelectedItemKey { get; private set; }

    /// <summary>A windowed row's Enter: the row's key and the title its field wrote through the source, as the command finds it.</summary>
    [UICommand]
    internal void EnterOnMessage(string key)
        => EnteredMessage = $"{key}: {Messages.Items.Single(item => item.Id == key).Title}";

    public string? EnteredMessage { get; private set; }

    /// <summary>A windowed row's Escape: the row's key, the title its source still holds.</summary>
    [UICommand]
    internal void CancelOnMessage(string key)
        => CancelledMessage = $"{key}: {Messages.Items.Single(item => item.Id == key).Title}";

    public string? CancelledMessage { get; private set; }

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal async Task BackgroundWork(CancellationToken cancellationToken)
    {
        // Tried, not set: a test may run it again once the first run let go.
        _ = _backgroundStarted.TrySetResult();

        await _releaseBackground.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        Title = "BackgroundDone";
    }

    /// <summary>Fails after its first await, when an invoke carrying a request id has already been answered.</summary>
    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal static async Task BackgroundFailure(CancellationToken cancellationToken)
    {
        await Task.Delay(1, cancellationToken).ConfigureAwait(false);

        throw new InvalidOperationException("Background command failed.");
    }

    [UICommand]
    internal void ThrowingCommand()
        => throw new InvalidOperationException("Command failed.");

    [UICommand]
    internal async Task ShowDetailsDialog(CancellationToken cancellationToken)
        => _ = await Context.Dialogs
            .ShowAsync(Context.Handle, "details", cancellationToken)
            .ConfigureAwait(false);

    [UICommand]
    internal async Task DownloadReport(CancellationToken cancellationToken)
    {
        var content = Encoding.UTF8.GetBytes("report");

        _ = await Context.Downloads
            .DownloadAsync(Context.Handle, "report.txt", "text/plain", content, cancellationToken)
            .ConfigureAwait(false);
    }

    [UICommand]
    internal async Task ReadUploadSelection(CancellationToken cancellationToken)
    {
        UIUploadSelection selection = await Context.Uploads
            .GetSelectionAsync(Context.Handle, "default", cancellationToken)
            .ConfigureAwait(false);

        LastUploadFileName = selection.Files.Length == 0
            ? ""
            : selection.Files[0].FileName;
    }

    [UICommand]
    internal UICommandResult NavigateToError()
        => UICommandResult.Ok([
            new NavigateEffect(new UINavigationRequest
            {
                Route = "/error"
            })
        ]);

    /// <summary>A command the analyzers ask to be made static, so discovery must not look at instance methods only.</summary>
    [UICommand]
    internal static UICommandResult ReportFromStaticCommand()
        => UICommandResult.Ok([new ShowNotificationEffect("From a static command.")]);

    [UICommand]
    internal UICommandResult ReturnResolvableEffects()
        => UICommandResult.Ok(
        [
            new FocusEffect("runtime-search-input", "item-1"),
            new ScrollToEffect("runtime-items", ScrollToBehavior.Smooth, ScrollToBlock.Center, "item-2")
        ]);

    [UICommand]
    internal UICommandResult ReturnUnresolvableEffect()
        => UICommandResult.Ok(
        [
            new FocusEffect("missing-component")
        ]);

    public void ReleaseBackground()
        => _releaseBackground.SetResult();

    public override Task<RuntimeExceptionResult> HandleRuntimeExceptionAsync(RuntimeExceptionContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        cancellationToken.ThrowIfCancellationRequested();

        if (ThrowFromRuntimeExceptionHandler)
            throw new InvalidOperationException("Runtime exception handler failed.");

        RuntimeExceptionHandled = true;
        LastRuntimeExceptionOperation = context.Operation;
        LastRuntimeException = context.Exception;
        Title = "RuntimeError";

        RuntimeExceptionResult result = RequestFullResyncOnRuntimeException
            ? RuntimeExceptionResult.FullResync(RuntimeExceptionCommandResult)
            : RuntimeExceptionCommandResult is null
                ? RuntimeExceptionResult.CommandResult(UICommandResult.Fail("Handled runtime error."))
                : RuntimeExceptionResult.CommandResult(RuntimeExceptionCommandResult);

        return Task.FromResult(result);
    }
}
