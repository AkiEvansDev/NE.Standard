using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// Verifies client-core parity for deferred bound-refusal writes, pushed resync and background command reactions, root-history
/// <see cref="NavigateBackEffect"/> fallbacks, <see cref="InsertTextEffect"/>, <c>ValidationInto</c>, inline <c>RenameAsync</c>,
/// localized phrase and enum search in <see cref="UIItemsQuery"/>, and effect/download log clearing.
/// </summary>
public sealed class UITestPageClientGapTests
{
    private const string Route = "/client-gaps";

    [Fact]
    public async Task WithheldOutOfBoundsValueCommitsWhenServerExpandsBounds()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestClientGapController controller = page.Controller<UITestClientGapController>();
        UIClientComponent amount = page.Component("amount");

        UIClientCommandResult refused = await amount.SetValueAsync(50m, TestContext.Current.CancellationToken);

        Assert.False(refused.Sent);
        Assert.Equal(50m, amount.Value);
        Assert.Equal(10m, controller.Amount);
        Assert.NotNull(amount.ValidationMessage);

        controller.MaxAmount = 100m;
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Null(amount.ValidationMessage);
        Assert.Equal(50m, controller.Amount);
    }

    [Fact]
    public async Task PushedFullResyncAndBackgroundCommandReactionsRunDeterministically()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestClientGapController controller = page.Controller<UITestClientGapController>();

        controller.MutateDetachedAndAskResync("resynced-heading");
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal("resynced-heading", page.Component("unobserved").Title);

        _ = await page.Component("open-dlg").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.IsDialogOpen(UITestClientGapView.DialogKey));

        _ = await page.Component("bg-switch").ClickAsync(TestContext.Current.CancellationToken);
        await controller.BackgroundCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal("ru", page.Language);
        Assert.False(page.IsDialogOpen(UITestClientGapView.DialogKey));
        Assert.Equal(1, controller.DialogCloses);
    }

    [Fact]
    public async Task NavigateBackAtRootNotifiesSameRouteFallbackAndPreservesAddressOnCrossRouteFallback()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync("/client-gaps?id=one&tab=details", cancellationToken: TestContext.Current.CancellationToken);
        UITestClientGapController controller = page.Controller<UITestClientGapController>();

        Assert.Equal("details", controller.ActiveTab);

        _ = await page.Component("back-cross").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("/client-gaps?id=one&tab=details", page.Address);
        Assert.Equal("details", controller.ActiveTab);

        _ = await page.Component("back-redirect").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("/client-gaps?id=one&tab=details", page.Address);
        Assert.Contains(page.EffectsOf<NavigateEffect>(), static e => e.Request.Route == "/client-gaps?id=two&tab=home");

        _ = await page.Component("back-home").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("/client-gaps?id=one&tab=home", page.Address);
        Assert.Equal("home", controller.ActiveTab);
    }

    [Fact]
    public async Task InsertTextEffectAndValidationIntoMirrorBrowserSemantics()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestClientGapController controller = page.Controller<UITestClientGapController>();
        UIClientComponent composer = page.Component("composer");

        _ = await page.Component("insert-hello").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Hello ", composer.Value);
        Assert.Equal("Hello ", controller.Composer);

        _ = await page.Component("snippets").Row("user").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Hello @aki", composer.Value);
        Assert.Equal("Hello @aki", controller.Composer);

        _ = await page.Component("key-snippets").Row("k42").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Hello @akik42", composer.Value);

        _ = await page.Component("insert-overflow").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Hello @akik42", composer.Value);

        UIClientComponent summary = page.Component("summary");
        UIClientComponent codeA = page.Component("code-a");
        UIClientComponent codeB = page.Component("code-b");

        Assert.Null(summary.Title);
        _ = await codeA.SetValueAsync("", TestContext.Current.CancellationToken);
        _ = await codeB.SetValueAsync("", TestContext.Current.CancellationToken);
        UIClientCommandResult submit = await page.Component("submit-codes").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(submit.Sent);
        Assert.Null(codeA.ValidationMessage);
        Assert.Equal(UIValidationSeverity.Error, codeA.ValidationSeverity);
        Assert.Equal("Code A is required.\nCode B is required.", summary.Title);

        _ = await codeA.SetValueAsync("A1", TestContext.Current.CancellationToken);
        _ = await page.Component("submit-codes").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Code B is required.", summary.Title);

        _ = await codeB.SetValueAsync("B2", TestContext.Current.CancellationToken);
        UIClientCommandResult accepted = await page.Component("submit-codes").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(accepted.Succeeded);
        Assert.Null(summary.Title);
    }

    [Fact]
    public async Task RenameAsyncCommitsStandaloneTabsTreeEffectOpenedRowsAndRollsBackRefusal()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestClientGapController controller = page.Controller<UITestClientGapController>();
        UIClientComponent heading = page.Component("heading");

        UIClientCommandResult renamedHeading = await heading.RenameAsync("  Fresh Heading  ", TestContext.Current.CancellationToken);
        Assert.True(renamedHeading.Succeeded);
        Assert.Equal("Fresh Heading", heading.Title);
        Assert.Equal("Fresh Heading", controller.Heading);
        Assert.Equal(1, controller.HeadingRenames);

        controller.CanRenameHeading = false;
        UIClientCommandResult refusedHeading = await heading.RenameAsync("forbidden", TestContext.Current.CancellationToken);
        Assert.False(refusedHeading.Succeeded);
        Assert.Equal("Fresh Heading", heading.Title);
        Assert.Equal("Fresh Heading", controller.Heading);
        Assert.Equal(1, controller.HeadingRenames);

        UIClientRow tabRow = page.Component("tabs").Row("t1");
        UIClientCommandResult renamedTab = await tabRow.RenameAsync("Main Tab", TestContext.Current.CancellationToken);
        Assert.True(renamedTab.Succeeded);
        Assert.Equal("t1:Main Tab", controller.LastTabRename);

        UIClientRow treeRow = page.Component("tree").Row("n1");
        UIClientCommandResult renamedNode = await treeRow.RenameAsync("Docs Folder", TestContext.Current.CancellationToken);
        Assert.True(renamedNode.Succeeded);
        Assert.Equal("n1:Docs Folder", controller.LastTreeRename);

        UIClientRow lockedRow = page.Component("locked-tree").Row("n1");
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => lockedRow.RenameAsync("Blocked", TestContext.Current.CancellationToken));

        _ = await page.Component("open-locked-rename").ClickAsync(TestContext.Current.CancellationToken);
        UIClientCommandResult unlockedRename = await lockedRow.RenameAsync("Unlocked Once", TestContext.Current.CancellationToken);
        Assert.True(unlockedRename.Succeeded);
        Assert.Equal("n1:Unlocked Once", controller.LastLockedTreeRename);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => lockedRow.RenameAsync("Blocked Again", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ItemsQuerySearchMatchesTranslatedPhrasesAndEnumProperties()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UIClientComponent list = page.Component("records");

        _ = await page.Component("switch-ru").ClickAsync(TestContext.Current.CancellationToken);
        Assert.Equal("ru", page.Language);

        _ = await list.SetAsync(IItemsComponent.QueryProperty, new UIItemsQuery([], [], search: "Счета"), TestContext.Current.CancellationToken);
        Assert.Equal(["r1"], list.Rows.Select(static r => r.Key));

        _ = await list.SetAsync(IItemsComponent.QueryProperty, new UIItemsQuery([], [], search: "archived"), TestContext.Current.CancellationToken);
        Assert.Equal(["r2"], list.Rows.Select(static r => r.Key));
    }

    [Fact]
    public async Task ClearEffectsAndClearDownloadsResetRecordedHistory()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        _ = await page.Component("open-dlg").ClickAsync(TestContext.Current.CancellationToken);
        _ = await page.Component("download").ClickAsync(TestContext.Current.CancellationToken);
        Assert.NotEmpty(page.Effects);
        _ = Assert.Single(page.Downloads);

        page.ClearEffects();
        page.ClearDownloads();

        Assert.Empty(page.Effects);
        Assert.Empty(page.Downloads);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            static services => _ = services.AddTransient(static _ => new UITestClientGapController()),
            static application => _ = application
                .ConfigureLocalization(static localization => localization.DefaultLanguage = "en")
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["gap.billing"] = "Billing",
                        ["gap.audit"] = "Audit"
                    },
                    ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["gap.billing"] = "Счета",
                        ["gap.audit"] = "Аудит"
                    }
                })
                .Route<UITestClientGapView, UITestClientGapController>(Route, static route => route.Identity("id"))
        );

    private static Task<UITestPage> OpenAsync(UITestApp app)
        => app.OpenAsync("/client-gaps?id=one", cancellationToken: TestContext.Current.CancellationToken);
}

internal enum ClientGapRecordStatus
{
    Active,
    Archived
}

internal sealed partial class ClientGapRecordItem(string id, UIPhrase label, ClientGapRecordStatus status) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember(false)]
    public UIPhrase Label { get; } = label;

    [RecursiveMember(false)]
    public ClientGapRecordStatus Status { get; } = status;
}

internal sealed class UITestClientGapView : UIViewBase, IUIViewDefinition
{
    internal const string DialogKey = "gap-dlg";

    public static string ViewKey => "test.client-gaps";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new NumberInputComponent("amount")
                .SetMin(0)
                .Bind(IBoundedInputComponent.MaxProperty, nameof(UITestClientGapController.MaxAmount))
                .BindValue(nameof(UITestClientGapController.Amount))
            )
            .AddChild(new TextComponent("unobserved").BindTitle(nameof(UITestClientGapController.UnobservedHeading)))
            .AddChild(new TextComponent("heading")
                .Bind(TextComponent.RenamableProperty, nameof(UITestClientGapController.CanRenameHeading))
                .BindTitle(nameof(UITestClientGapController.Heading))
                .BindRenamedTitle(nameof(UITestClientGapController.Heading))
                .OnRename(nameof(UITestClientGapController.RecordHeadingRename))
            )
            .AddChild(new ButtonComponent("open-dlg").InteractOn(EventNames.Click, new OpenDialogEffect(DialogKey)))
            .AddChild(new ButtonComponent("bg-switch").OnClick(nameof(UITestClientGapController.RunBackgroundSwitchAsync)))
            .AddChild(new ButtonComponent("switch-ru").InteractOn(EventNames.Click, new SetLanguageEffect("ru")))
            .AddChild(new ButtonComponent("back-cross").InteractOn(EventNames.Click, new NavigateBackEffect("/other-route")))
            .AddChild(new ButtonComponent("back-redirect").InteractOn(EventNames.Click, new NavigateBackEffect("/client-gaps?id=two&tab=home")))
            .AddChild(new ButtonComponent("back-home").InteractOn(EventNames.Click, new NavigateBackEffect("/client-gaps?id=one&tab=home")))
            .AddChild(new TextInputComponent("composer")
                .SetMaxLength(20)
                .BindValue(nameof(UITestClientGapController.Composer))
            )
            .AddChild(new ButtonComponent("insert-hello").InteractOn(EventNames.Click, InsertTextEffect.Literal("composer", "Hello ")))
            .AddChild(new ButtonComponent("insert-overflow").InteractOn(EventNames.Click, InsertTextEffect.Literal("composer", "0123456789012345")))
            .AddChild(new ItemsViewComponent("snippets")
                .BindItems(nameof(UITestClientGapController.Snippets))
                .SetTemplate(new ButtonComponent("pick-snippet")
                    .BindTitle(nameof(MenuItem.Title), UIBindingScope.Relative)
                    .InteractOn(EventNames.Click, InsertTextEffect.CurrentItemValue("composer"))
                )
            )
            .AddChild(new ItemsViewComponent("key-snippets")
                .BindItems(nameof(UITestClientGapController.KeySnippets))
                .SetTemplate(new ButtonComponent("pick-key")
                    .BindTitle(nameof(MenuItem.Title), UIBindingScope.Relative)
                    .InteractOn(EventNames.Click, InsertTextEffect.CurrentItemKey("composer"))
                )
            )
            .AddChild(new TextComponent("summary"))
            .AddChild(new TextInputComponent("code-a")
                .SetFormId("codes")
                .BindValue(nameof(UITestClientGapController.CodeA), mode: UIBindingMode.OnSubmit)
                .Required("Code A is required.", UIValidationTrigger.Submit)
                .ValidationInto("summary", ITextBaseComponent.TitleProperty)
            )
            .AddChild(new TextInputComponent("code-b")
                .SetFormId("codes")
                .BindValue(nameof(UITestClientGapController.CodeB), mode: UIBindingMode.OnSubmit)
                .Required("Code B is required.", UIValidationTrigger.Submit)
                .ValidationInto("summary", ITextBaseComponent.TitleProperty)
            )
            .AddChild(new ButtonComponent("submit-codes").OnSubmit("codes", nameof(UITestClientGapController.SubmitCodes)))
            .AddChild(new TabsViewComponent("tabs")
                .BindItems(nameof(UITestClientGapController.Tabs))
                .SetTabMenuEntries(UITabMenuEntries.Rename)
                .OnItemRenameWithItemKey(nameof(UITestClientGapController.RenameTab))
            )
            .AddChild(new TreeComponent("tree")
                .BindItems(nameof(UITestClientGapController.Nodes))
                .SetRenamable(true)
                .OnItemRenameWithItemKey(nameof(UITestClientGapController.RenameNode))
            )
            .AddChild(new TreeComponent("locked-tree")
                .BindItems(nameof(UITestClientGapController.LockedNodes))
                .SetRenamable(false)
                .OnItemRenameWithItemKey(nameof(UITestClientGapController.RenameLockedNode))
            )
            .AddChild(new ButtonComponent("open-locked-rename").InteractOn(EventNames.Click, new RenameItemEffect("locked-tree", "n1")))
            .AddChild(new ItemsViewComponent("records")
                .BindItems(nameof(UITestClientGapController.Records))
                .SetTemplate(new TextComponent("record-label").BindTitle(nameof(ClientGapRecordItem.Label), UIBindingScope.Relative))
            )
            .AddChild(new ButtonComponent("download").OnClick(nameof(UITestClientGapController.DownloadAsync)));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        =>
        [
            new UIDialog
            {
                Key = DialogKey,
                Content = new ContainerComponent().On(EventNames.Close, nameof(UITestClientGapController.OnDialogClosed))
            }
        ];
}

internal sealed partial class UITestClientGapController : UIControllerBase
{
    [RecursiveMember]
    public partial decimal? Amount { get; set; } = 10m;

    [RecursiveMember]
    public partial decimal? MaxAmount { get; set; } = 40m;

    [RecursiveMember(false)]
    public string UnobservedHeading { get; private set; } = "Initial Unobserved";

    [RecursiveMember]
    public partial bool CanRenameHeading { get; set; } = true;

    [RecursiveMember]
    public partial string Heading { get; set; } = "Initial Heading";

    public int HeadingRenames { get; private set; }

    public int DialogCloses { get; private set; }

    public string? ActiveTab { get; private set; }

    [RecursiveMember]
    public partial string Composer { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string CodeA { get; set; } = "A";

    [RecursiveMember]
    public partial string CodeB { get; set; } = "B";

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Snippets { get; } = [new MenuItem { Id = "user", Title = "User", Value = UIPhrase.Text("@aki") }];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> KeySnippets { get; } = [new MenuItem { Id = "k42", Title = "Key 42" }];

    [RecursiveMember(false)]
    public RecursiveCollection<TabItem> Tabs { get; } = [new TabItem { Id = "t1", Title = "First" }];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> Nodes { get; } = [new TreeNode { Id = "n1", Title = "Folder" }];

    [RecursiveMember(false)]
    public RecursiveCollection<TreeNode> LockedNodes { get; } = [new TreeNode { Id = "n1", Title = "Locked" }];

    [RecursiveMember(false)]
    public RecursiveCollection<ClientGapRecordItem> Records { get; } =
    [
        new("r1", UIPhrase.Of("gap.billing"), ClientGapRecordStatus.Active),
        new("r2", UIPhrase.Of("gap.audit"), ClientGapRecordStatus.Archived)
    ];

    public string? LastTabRename { get; private set; }

    public string? LastTreeRename { get; private set; }

    public string? LastLockedTreeRename { get; private set; }

    public TaskCompletionSource BackgroundCompleted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        if (navigation.Parameters is not null && navigation.Parameters.TryGetValue("tab", out var raw) && raw is string tab)
            ActiveTab = tab;

        return Task.CompletedTask;
    }

    internal void MutateDetachedAndAskResync(string nextHeading)
    {
        UnobservedHeading = nextHeading;
        Context.Runtime.RequestFullResync();
    }

    [UICommand]
    internal void RecordHeadingRename()
        => HeadingRenames++;

    [UICommand]
    internal void OnDialogClosed()
        => DialogCloses++;

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    internal async Task<UICommandResult> RunBackgroundSwitchAsync(CancellationToken cancellationToken)
    {
        await Task.Yield();
        _ = cancellationToken;
        _ = BackgroundCompleted.TrySetResult();

        return UICommandResult.Ok([new SetLanguageEffect("ru"), new CloseDialogEffect(UITestClientGapView.DialogKey) { RaisesClose = true }]);
    }

    [UICommand]
    internal void SubmitCodes()
    { }

    [UICommand]
    internal void RenameTab(string id)
        => LastTabRename = $"{id}:{Tabs.First(t => t.Id == id).Title?.Key}";

    [UICommand]
    internal void RenameNode(string id)
        => LastTreeRename = $"{id}:{Nodes.First(n => n.Id == id).Title?.Key}";

    [UICommand]
    internal void RenameLockedNode(string id)
        => LastLockedTreeRename = $"{id}:{LockedNodes.First(n => n.Id == id).Title?.Key}";

    [UICommand]
    internal async Task DownloadAsync(CancellationToken cancellationToken)
    {
        var payload = Encoding.UTF8.GetBytes("gap-report");
        _ = await Context.Downloads.DownloadAsync(Context.Handle, "gap.txt", "text/plain", payload, cancellationToken).ConfigureAwait(false);
    }
}
