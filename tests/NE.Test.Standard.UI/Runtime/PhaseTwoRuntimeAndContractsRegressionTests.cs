using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

public sealed class PhaseTwoRuntimeAndContractsRegressionTests
{
    private static readonly string[] DuePropertyArray = [nameof(UITestMessageItem.Due)];
    private static readonly UIComparisonOperator[] EqualOperators = [UIComparisonOperator.Equal];

    [Fact]
    public async Task AddThenEqualSizedReplaceAllPreservesCountUpdateAndCollectionMutationsRefreshFixedKeyBindings()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => _ = services.AddTransient<PhaseTwoCollectionController>(),
            application => _ = application.Route<PhaseTwoCollectionView, PhaseTwoCollectionController>("/p2-collections")
        );
        UITestPage page = await app.OpenAsync("/p2-collections", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0m, page.Component("count-label").Value);
        Assert.Equal("Fallback", page.Component("groups-host").Row("g1").Component("pinned-key-label").Title);
        Assert.Equal("Fallback", page.Component("groups-host").Row("g1").Component("pinned-index-label").Title);

        _ = await page.Component("add-then-replace").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1m, page.Component("count-label").Value);
        Assert.Equal("Replaced", page.Component("groups-host").Row("g1").Component("pinned-key-label").Title);
        Assert.Equal("Replaced", page.Component("groups-host").Row("g1").Component("pinned-index-label").Title);

        _ = await page.Component("clear-all").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0m, page.Component("count-label").Value);
        Assert.Equal("Fallback", page.Component("groups-host").Row("g1").Component("pinned-key-label").Title);
        Assert.Equal("Fallback", page.Component("groups-host").Row("g1").Component("pinned-index-label").Title);
    }

    [Fact]
    public async Task WhenPostedRanAsyncInsideCommandTurnOrPostedCallbackFailsImmediatelyWithoutDeadlocking()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => _ = services.AddTransient<PhaseTwoTurnController>(),
            application => _ = application.Route<PhaseTwoTurnView, PhaseTwoTurnController>("/p2-turns")
        );
        UITestPage page = await app.OpenAsync("/p2-turns", cancellationToken: TestContext.Current.CancellationToken);
        PhaseTwoTurnController controller = page.Controller<PhaseTwoTurnController>();

        _ = await page.Component("await-in-command").ClickAsync(TestContext.Current.CancellationToken);
        _ = Assert.IsType<InvalidOperationException>(controller.CommandTurnFailure);

        await controller.Context.Runtime.WhenPostedRanAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        _ = Assert.IsType<InvalidOperationException>(await controller.PostedCallbackFailure.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NotificationsWithUndeclaredActionCommandsArriveWithNullActionAndSystemTag()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => _ = services.AddTransient<PhaseTwoEffectsController>(),
            application => _ = application.Route<PhaseTwoEffectsView, PhaseTwoEffectsController>("/p2-effects")
        );
        UITestPage page = await app.OpenAsync("/p2-effects", cancellationToken: TestContext.Current.CancellationToken);

        _ = await page.Component("bad-notifications").ClickAsync(TestContext.Current.CancellationToken);

        ShowNotificationEffect toast = Assert.Single(page.EffectsOf<ShowNotificationEffect>());
        ShowSystemNotificationEffect system = Assert.Single(page.EffectsOf<ShowSystemNotificationEffect>());

        Assert.Null(toast.Action);
        Assert.Null(system.Action);
        Assert.False(string.IsNullOrEmpty(system.Tag));
    }

    [Fact]
    public async Task MalformedCommandEffectsAreDroppedAndOpenedRenamesAreBounded()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services => _ = services.AddTransient<PhaseTwoEffectsController>(),
            application => _ = application.Route<PhaseTwoEffectsView, PhaseTwoEffectsController>("/p2-effects")
        );
        UITestPage page = await app.OpenAsync("/p2-effects", cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult dropped = await page.Component("malformed-effects").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Empty(dropped.Effects);

        UIClientCommandResult flooded = await page.Component("flood-renames").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal(40, flooded.Effects.OfType<RenameItemEffect>().Count());

        // The first 8 of the 40 opened renames were evicted once the 32-entry bound was reached; r1 is refused while r40 remains open.
        using UITestHost rawHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<PhaseTwoEffectsView, PhaseTwoEffectsController>("/p2-effects"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(rawHost.Host, "/p2-effects", "tab-1");
        UIComponentId floodButton = resolution.CompiledView.Graph.GetRequiredComponentId("flood-renames");
        UIComponentId rowText = resolution.CompiledView.Graph.GetRequiredComponentId("row-title");

        _ = await rawHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest { EventId = resolution.CompiledView.Events.All.Single(candidate => candidate.Address.ComponentId == floodButton).Id },
            TestContext.Current.CancellationToken
        );

        ServerChangeSet evictedRename = await rawHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(rowText, IRenamableComponent.RenamedTitleProperty, ["r1"]), Value = "Evicted" }] },
            TestContext.Current.CancellationToken
        );
        _ = Assert.Single(evictedRename.Updates.OfType<ServerValueUIUpdate>());

        ServerChangeSet keptRename = await rawHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(rowText, IRenamableComponent.RenamedTitleProperty, ["r40"]), Value = "Kept" }] },
            TestContext.Current.CancellationToken
        );
        Assert.Empty(keptRename.Updates.OfType<ServerValueUIUpdate>());
    }

    [Fact]
    public async Task NavigateBackCarriesUnsavedWorkClearAheadAndAvoidsDuplicateSignOutNavigationAndUpdatesSplitStoreSession()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            services =>
            {
                _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
                _ = services.AddSignedInUserSessionStore<UserSessionMemoryStore>();
                _ = services.AddTransient<PhaseTwoLeaveController>();
            },
            application => _ = application
                .Route<PhaseTwoLeaveView, PhaseTwoLeaveController>("/p2-leave")
                .Route<PhaseTwoFallbackView>("/p2-home")
        );
        UITestPage page = await app.OpenAsync("/p2-leave", session => _ = session.SignIn("ann"), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("ann", page.Session.UserId);

        _ = await page.Component("dirty").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.HoldsUnsavedWork);

        UIClientCommandResult savedBack = await page.Component("save-back").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.HoldsUnsavedWork);
        _ = Assert.Single(savedBack.Effects.OfType<NavigateBackEffect>());

        UIClientCommandResult signedOutBack = await page.Component("sign-out-back").ClickAsync(TestContext.Current.CancellationToken);
        _ = Assert.Single(signedOutBack.Effects.OfType<NavigateBackEffect>());
        Assert.Empty(signedOutBack.Effects.OfType<NavigateEffect>());
        Assert.Null(page.Session.UserId);
    }

    [Fact]
    public void ItemContextReadsTypedDictionariesAndReadOnlyValueLists()
    {
        Dictionary<string, string> dict = new(StringComparer.Ordinal) { ["env"] = "prod" };
        FrozenDictionary<string, int> frozen = new Dictionary<string, int>(StringComparer.Ordinal) { ["port"] = 8080 }.ToFrozenDictionary(StringComparer.Ordinal);
        CustomReadOnlyStringMap customMap = new("region", "eu-west");
        CustomReadOnlyIntList customList = new([10, 20, 30]);

        Assert.True(ItemContext.TryReadCollectionItem(dict, "env", out var env) && Equals("prod", env));
        Assert.False(ItemContext.TryReadCollectionItem(dict, "missing", out _));

        Assert.True(ItemContext.TryReadCollectionItem(frozen, "port", out var port) && Equals(8080, port));
        Assert.True(ItemContext.TryReadCollectionItem(customMap, "region", out var region) && Equals("eu-west", region));
        Assert.False(ItemContext.TryReadCollectionItem(customMap, "other", out _));

        Assert.True(ItemContext.TryReadCollectionItem(customList, 1, out var second) && Equals(20, second));
        Assert.False(ItemContext.TryReadCollectionItem(customList, 5, out _));
        Assert.False(ItemContext.TryReadCollectionItem(customList, -1, out _));
    }

    [Fact]
    public async Task WindowedSourceWriteHoldsNormalizedDateToSuppressWriterEcho()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string>(),
                    ["ru"] = new Dictionary<string, string>()
                })
                .Route<PhaseTwoWindowHoldView, PhaseTwoWindowHoldController>("/p2-window-hold")
        );

        RuntimeResolution writer = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/p2-window-hold", "tab-1");
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        UserSessionState? currentSession = await store.TryGetAsync(writer.Handle.Session.SessionId, TestContext.Current.CancellationToken);
        UserSessionState russianSession = currentSession is not null
            ? currentSession with { Language = "ru" }
            : new UserSessionState { SessionId = writer.Handle.Session.SessionId, Language = "ru" };
        await store.SaveAsync(russianSession, TestContext.Current.CancellationToken);
        await testHost.Host.ReachSessionAsync(russianSession, TestContext.Current.CancellationToken);

        UIComponentId listId = writer.CompiledView.Graph.GetRequiredComponentId("due-list");
        UIComponentId dateId = writer.CompiledView.Graph.GetRequiredComponentId("due-input");

        _ = await testHost.Host.RequestItemWindowAsync(
            writer.Handle,
            new UIItemWindowClientRequest { ComponentId = listId, Anchor = UIItemAnchor.Start, Count = 4, Mode = UIItemWindowMode.Replace },
            TestContext.Current.CancellationToken
        );

        _ = await testHost.Host.ProcessChangeSetAsync(
            writer.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(dateId, IInputComponent.ValueProperty, ["m1"]), Value = "14.12.2026" }] },
            TestContext.Current.CancellationToken
        );

        ServerChangeSet flushed = await testHost.Host.FlushAsync(writer.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] echoedToWriter = [.. flushed.For(writer.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>()];

        Assert.DoesNotContain(echoedToWriter, update => update.Address.Component.Id == dateId);

        // Deterministic regression for interleaved _stateLock drain between async TryWriteAsync mutation and HoldWrittenValueNoLock.
        PhaseTwoWindowHoldController controller = Assert.IsType<PhaseTwoWindowHoldController>(writer.Runtime!.Controller);
        controller.Source.SetOnMutated(() => testHost.Host.ProcessChangeSetAsync(writer.Handle, new ClientChangeSet { Updates = [] }, TestContext.Current.CancellationToken));

        _ = await testHost.Host.ProcessChangeSetAsync(
            writer.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(dateId, IInputComponent.ValueProperty, ["m1"]), Value = "16.12.2026" }] },
            TestContext.Current.CancellationToken
        );

        ServerChangeSet interleavedFlush = await testHost.Host.FlushAsync(writer.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] interleavedEcho = [.. interleavedFlush.For(writer.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>()];

        Assert.DoesNotContain(interleavedEcho, update => update.Address.Component.Id == dateId);
    }

    [Fact]
    public void AddressConverterAndQueryContractsEnforceArrayParametersDefaultSafetyAndExact64BitAndWireEquality()
    {
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIComponentAddress>("{\"id\":1,\"dynamicParameters\":\"row-1\"}", UIWireJson.Options));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIComponentAddress>("{\"id\":1,\"dynamicParameters\":{}}", UIWireJson.Options));

        UIItemsQueryTerms terms = new(DuePropertyArray, EqualOperators, DuePropertyArray);
        Assert.False(terms.Allows(default(UIItemFilterTerm)));
        Assert.False(terms.Allows(default(UIItemSortTerm)));

        UIItemFilterTerm firstLarge = new("Id", UIComparisonOperator.Equal, 9_007_199_254_740_992L);
        UIItemFilterTerm secondLarge = new("Id", UIComparisonOperator.Equal, 9_007_199_254_740_993L);
        Assert.NotEqual(firstLarge, secondLarge);

        UIItemsQuery authored = new([new UIItemFilterTerm("Count", UIComparisonOperator.Equal, 42)], [new UIItemSortTerm("Count", UIItemsSortDirection.Descending)], search: "alpha");
        var json = JsonSerializer.Serialize(authored, UIWireJson.Options);
        UIItemsQuery? firstWire = JsonSerializer.Deserialize<UIItemsQuery>(json, UIWireJson.Options);
        UIItemsQuery? secondWire = JsonSerializer.Deserialize<UIItemsQuery>(json, UIWireJson.Options);

        Assert.Equal(authored, firstWire);
        Assert.Equal(firstWire, secondWire);
        Assert.Equal(authored.GetHashCode(), firstWire!.GetHashCode());
    }
}

internal sealed partial class PhaseTwoCollectionGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Nested { get; } = [];
}

internal sealed partial class PhaseTwoCollectionController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Items { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<PhaseTwoCollectionGroup> Groups { get; } = [new PhaseTwoCollectionGroup("g1")];

    [UICommand]
    internal void AddThenReplace()
    {
        Items.Add(new TextItem { Id = "top", Title = "Initial" });
        Items.ReplaceAll([new TextItem { Id = "top", Title = "Replaced" }]);
        Groups[0].Nested.ReplaceAll([new TextItem { Id = "pinned", Title = "Replaced" }]);
    }

    [UICommand]
    internal void ClearAll()
    {
        Items.Clear();
        Groups[0].Nested.Clear();
    }
}

internal sealed class PhaseTwoCollectionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.collections";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new NumberInputComponent("count-label").SetTitle("Count").BindValue("Items.Count", mode: UIBindingMode.OneWay))
            .AddChild(new ItemsViewComponent("items-host").BindItems(nameof(PhaseTwoCollectionController.Items)))
            .AddChild(new ItemsViewComponent("groups-host")
                .BindItems(nameof(PhaseTwoCollectionController.Groups))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent("pinned-key-label").SetTitle("Fallback").BindTitle("Nested[\"pinned\"].Title", UIBindingScope.Relative))
                    .AddChild(new TextComponent("pinned-index-label").SetTitle("Fallback").BindTitle("Nested[0].Title", UIBindingScope.Relative))
                    .AddChild(new ItemsViewComponent("nested-host").BindItems(nameof(PhaseTwoCollectionGroup.Nested), UIBindingScope.Relative))
                )
            )
            .AddChild(new ButtonComponent("add-then-replace").OnClick(nameof(PhaseTwoCollectionController.AddThenReplace)))
            .AddChild(new ButtonComponent("clear-all").OnClick(nameof(PhaseTwoCollectionController.ClearAll)));
}

internal sealed class PhaseTwoTurnController : UIControllerBase
{
    public Exception? CommandTurnFailure { get; private set; }

    public TaskCompletionSource<Exception?> PostedCallbackFailure { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [UICommand]
    internal async Task AwaitInCommandAsync()
    {
        Context.Runtime.Post(async cancellationToken =>
        {
            try
            {
                await Context.Runtime.WhenPostedRanAsync().ConfigureAwait(false);
                _ = PostedCallbackFailure.TrySetResult(null);
            }
            catch (Exception exception)
            {
                _ = PostedCallbackFailure.TrySetResult(exception);
            }
        });

        try
        {
            await Context.Runtime.WhenPostedRanAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            CommandTurnFailure = exception;
        }
    }
}

internal sealed class PhaseTwoTurnView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.turns";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("await-in-command").OnClick(nameof(PhaseTwoTurnController.AwaitInCommandAsync)));
}

internal sealed partial class PhaseTwoEffectsController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } =
        [.. Enumerable.Range(1, 40).Select(static i => new TextItem { Id = $"r{i}", Title = $"Row {i}" })];

    [UICommand]
    internal static UICommandResult BadNotifications()
        => UICommandResult.Ok(
        [
            new ShowNotificationEffect("Saved") { Action = new UINotificationAction("Undo", "MissingUndoCommand") },
            new ShowSystemNotificationEffect("Alert") { Action = new UINotificationAction("Open", "MissingOpenCommand") }
        ]);

    [UICommand]
    internal static UICommandResult MalformedEffects()
        => UICommandResult.Ok(
        [
            ShowImageEffect.AmongRows("top-image"),
            new FocusEffect("row-title"),
            RenameItemEffect.Of("row-title"),
            CopyToClipboardEffect.ValueOf("row-title"),
            OpenDialogEffect.FromValue("row-title")
        ]);

    [UICommand]
    internal static UICommandResult FloodRenames()
        => UICommandResult.Ok([.. Enumerable.Range(1, 40).Select(static i => RenameItemEffect.Of(new UIComponentReference("row-title", [$"r{i}"])))]);
}

internal sealed class PhaseTwoEffectsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.effects";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ImageComponent("top-image").SetSource("/img/top.png"))
            .AddChild(new ItemsViewComponent("rows")
                .BindItems(nameof(PhaseTwoEffectsController.Rows))
                .SetTemplate(new TextComponent("row-title")
                    .SetRenamable(false)
                    .BindTitle(nameof(TextItem.Title), UIBindingScope.Relative)
                    .Bind(IRenamableComponent.RenamedTitleProperty, nameof(TextItem.Title), UIBindingScope.Relative, UIBindingMode.TwoWay)
                )
            )
            .AddChild(new ButtonComponent("bad-notifications").OnClick(nameof(PhaseTwoEffectsController.BadNotifications)))
            .AddChild(new ButtonComponent("malformed-effects").OnClick(nameof(PhaseTwoEffectsController.MalformedEffects)))
            .AddChild(new ButtonComponent("flood-renames").OnClick(nameof(PhaseTwoEffectsController.FloodRenames)));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "d1", Content = new TextComponent().SetTitle("Dialog") }];
}

internal sealed class PhaseTwoLeaveController : UIControllerBase
{
    [UICommand]
    internal void MarkDirty()
        => HoldsUnsavedWork = true;

    [UICommand]
    internal UICommandResult SaveAndBack()
    {
        HoldsUnsavedWork = false;
        return UICommandResult.Ok([new NavigateBackEffect("/p2-home")]);
    }

    [UICommand]
    internal async Task<UICommandResult> SignOutAndBackAsync(CancellationToken cancellationToken)
    {
        await Context.SignOutAsync(cancellationToken).ConfigureAwait(false);
        return UICommandResult.Ok([new NavigateBackEffect("/p2-home")]);
    }
}

internal sealed class PhaseTwoLeaveView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.leave";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("dirty").OnClick(nameof(PhaseTwoLeaveController.MarkDirty)))
            .AddChild(new ButtonComponent("save-back").OnClick(nameof(PhaseTwoLeaveController.SaveAndBack)))
            .AddChild(new ButtonComponent("sign-out-back").OnClick(nameof(PhaseTwoLeaveController.SignOutAndBackAsync)));
}

internal sealed class PhaseTwoFallbackView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.home";

    protected override IVisualComponent CreateContent()
        => new TextComponent().SetTitle("Home");
}

internal sealed class DueWindowSource : UIItemSourceBase<UITestMessageItem>
{
    private readonly List<UITestMessageItem> _items = [new UITestMessageItem("m1", "First") { Due = new DateOnly(2026, 12, 1) }];
    private Func<Task>? _onMutatedAsync;

    internal void SetOnMutated(Func<Task> callback)
        => _onMutatedAsync = callback;

    protected override Task<UIItemWindow<UITestMessageItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
        => Task.FromResult(new UIItemWindow<UITestMessageItem>([.. _items]) { Offset = 0, TotalCount = _items.Count });

    protected override async Task<bool> TryWriteAsync(UITestMessageItem item, string itemProperty, object? value, CancellationToken cancellationToken)
    {
        if (!string.Equals(itemProperty, nameof(UITestMessageItem.Due), StringComparison.Ordinal)
            || !RecursiveValueCoercion.TryCoerce(value, typeof(DateOnly?), out var coerced))
        {
            return false;
        }

        item.Due = coerced as DateOnly?;

        if (_onMutatedAsync is { } onMutated)
            await onMutated().ConfigureAwait(false);

        return true;
    }
}

internal sealed partial class PhaseTwoWindowHoldController : UIControllerBase
{
    [RecursiveMember(false)]
    public DueWindowSource Source { get; } = new();
}

internal sealed class PhaseTwoWindowHoldView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.p2.window-hold";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("due-list")
            .BindSource(nameof(PhaseTwoWindowHoldController.Source))
            .SetTemplate(new DateInputComponent("due-input")
                .SetFormat("dd.MM.yyyy")
                .SetCulture("ru-RU")
                .BindValue(nameof(UITestMessageItem.Due), UIBindingScope.Relative, UIBindingMode.TwoWay)
            );
}

internal sealed class CustomReadOnlyStringMap(string key, string value) : IReadOnlyDictionary<string, string>
{
    public string this[string candidate]
        => TryGetValue(candidate, out var found) ? found : throw new KeyNotFoundException();

    public IEnumerable<string> Keys => [key];

    public IEnumerable<string> Values => [value];

    public int Count => 1;

    public bool ContainsKey(string candidate)
        => string.Equals(candidate, key, StringComparison.Ordinal);

    public bool TryGetValue(string candidate, [MaybeNullWhen(false)] out string found)
    {
        if (ContainsKey(candidate))
        {
            found = value;
            return true;
        }

        found = null;
        return false;
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
    {
        yield return new KeyValuePair<string, string>(key, value);
    }

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}

internal sealed class CustomReadOnlyIntList(int[] items) : IReadOnlyList<int>
{
    public int this[int index] => items[index];

    public int Count => items.Length;

    public IEnumerator<int> GetEnumerator()
        => ((IEnumerable<int>)items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
        => items.GetEnumerator();
}
