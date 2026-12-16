using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// Verifies the platform-neutral client core (<see cref="UIClientPage"/>) through <see cref="UITestPage"/>: responsive tier resolution,
/// plain-host <c>FilterBy</c>, <c>SortBy</c> and <see cref="UIItemsQuery"/>, windowed-host <c>RequestItemWindowAsync</c>, row-field submit
/// validation and held-value submission, back/forward history navigation, <see cref="UIClientStore"/>, and batched <see cref="UIClientPage.Changed"/> events.
/// </summary>
public sealed class UITestPageClientCoreTests
{
    private const string Route = "/client-core";

    [Fact]
    public async Task ResponsiveTierAndViewportWidthResolveVisibilityAndTypedProperties()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestComponent banner = page.Component("responsive-banner");

        Assert.Equal(UIResponsiveTier.Xxl, page.ResponsiveTier);
        Assert.True(banner.IsVisible);
        Assert.Equal(UILayoutLength.Absolute(480), banner.Get<UILayoutLength>(IVisualComponent.WidthProperty));

        page.SetViewportWidth(500);

        Assert.Equal(UIResponsiveTier.Base, page.ResponsiveTier);
        Assert.False(banner.IsVisible);
        Assert.Equal(UILayoutLength.Absolute(120), banner.Get<UILayoutLength>(IVisualComponent.WidthProperty));

        page.SetViewportWidth(900);

        Assert.Equal(UIResponsiveTier.Md, page.ResponsiveTier);
        Assert.True(banner.IsVisible);
        Assert.Equal(UILayoutLength.Absolute(280), banner.Get<UILayoutLength>(IVisualComponent.WidthProperty));

        page.SetResponsiveTier(UIResponsiveTier.Xl);

        Assert.True(banner.IsVisible);
        Assert.Equal(UILayoutLength.Absolute(480), banner.Get<UILayoutLength>(IVisualComponent.WidthProperty));
    }

    [Fact]
    public async Task PlainHostEvaluatesFilterBySortByAndRestoresSourceOrderWhenCleared()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestComponent list = page.Component("catalog");

        Assert.Equal(["p1", "p2", "p3", "p4"], list.Rows.Select(static r => r.Key));

        _ = await page.Component("category-filter").SetValueAsync("compute", TestContext.Current.CancellationToken);

        Assert.Equal(["p1", "p3"], list.Rows.Select(static r => r.Key));

        _ = await page.Component("sort-mode").SetValueAsync("price-asc", TestContext.Current.CancellationToken);

        Assert.Equal(["p3", "p1"], list.Rows.Select(static r => r.Key));

        _ = await page.Component("category-filter").SetValueAsync("", TestContext.Current.CancellationToken);

        Assert.Equal(["p4", "p3", "p2", "p1"], list.Rows.Select(static r => r.Key));

        _ = await page.Component("sort-mode").SetValueAsync("none", TestContext.Current.CancellationToken);

        Assert.Equal(["p1", "p2", "p3", "p4"], list.Rows.Select(static r => r.Key));
    }

    [Fact]
    public async Task PlainHostEvaluatesViewerItemsQueryFiltersSortsAndSearch()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestComponent list = page.Component("catalog");

        UIItemsQuery query = new(
            [new UIItemFilterTerm(nameof(ClientCoreItem.Price), UIComparisonOperator.GreaterOrEqual, 20)],
            [new UIItemSortTerm(nameof(ClientCoreItem.Price), UIItemsSortDirection.Descending)],
            search: "node"
        );

        _ = await list.SetAsync(IItemsComponent.QueryProperty, query, TestContext.Current.CancellationToken);

        Assert.Equal(["p1", "p2", "p3"], list.Rows.Select(static r => r.Key));

        _ = await list.SetAsync(IItemsComponent.QueryProperty, UIItemsQuery.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(["p1", "p2", "p3", "p4"], list.Rows.Select(static r => r.Key));
    }

    [Fact]
    public async Task WindowedHostRequestsItemWindowsInReplaceAndExtendModes()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestComponent windowed = page.Component("windowed-list");

        Assert.Empty(windowed.Rows);

        await windowed.RequestItemWindowAsync(UIItemAnchor.Start, 4, UIItemWindowMode.Replace, TestContext.Current.CancellationToken);

        Assert.Equal(["w0", "w2", "w4", "w6"], windowed.Rows.Select(static r => r.Key));

        await windowed.RequestItemWindowAsync(UIItemAnchor.After("w6"), 2, UIItemWindowMode.Extend, TestContext.Current.CancellationToken);

        Assert.Equal(["w0", "w2", "w4", "w6", "w8", "w10"], windowed.Rows.Select(static r => r.Key));

        await windowed.RequestItemWindowAsync(UIItemAnchor.At(4), 2, UIItemWindowMode.Replace, TestContext.Current.CancellationToken);

        Assert.Equal(["w8", "w10"], windowed.Rows.Select(static r => r.Key));
    }

    [Fact]
    public async Task RowFieldsValidateOnSubmitAndCommitHeldValuesWithTheirForm()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        UITestComponent rows = page.Component("editable-rows");

        _ = await rows.Row("r1").Component("row-title").SetValueAsync("", TestContext.Current.CancellationToken);
        UITestCommandResult refused = await page.Component("save-rows").ClickAsync(TestContext.Current.CancellationToken);

        Assert.False(refused.Sent);
        Assert.False(refused.Succeeded);
        Assert.Equal("Row title is required.", rows.Row("r1").Component("row-title").ValidationMessage);
        Assert.Equal(0, page.Controller<UITestClientCoreController>().RowSaves);

        _ = await rows.Row("r1").Component("row-title").SetValueAsync("Alpha Updated", TestContext.Current.CancellationToken);
        _ = await rows.Row("r2").Component("row-title").SetValueAsync("Beta Updated", TestContext.Current.CancellationToken);

        Assert.Equal("Alpha", page.Controller<UITestClientCoreController>().EditableRows[0].Title);

        UITestCommandResult accepted = await page.Component("save-rows").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(accepted.Sent);
        Assert.True(accepted.Succeeded);
        Assert.Equal(1, page.Controller<UITestClientCoreController>().RowSaves);
        Assert.Equal("Alpha Updated", page.Controller<UITestClientCoreController>().EditableRows[0].Title);
        Assert.Equal("Beta Updated", page.Controller<UITestClientCoreController>().EditableRows[1].Title);
    }

    [Fact]
    public async Task HistoryTracksPushReplaceAndBackForwardNavigationInPlace()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        Assert.Equal("/client-core", page.Address);
        Assert.False(page.CanGoBack);
        Assert.False(page.CanGoForward);

        _ = await page.Component("push-tab-a").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("/client-core?tab=a", page.Address);
        Assert.True(page.CanGoBack);
        Assert.False(page.CanGoForward);

        _ = await page.Component("push-tab-b").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("/client-core?tab=b", page.Address);

        UITestCommandResult back = await page.GoBackAsync(TestContext.Current.CancellationToken);

        Assert.True(back.Succeeded);
        Assert.Equal("/client-core?tab=a", page.Address);
        Assert.Equal("a", page.Controller<UITestClientCoreController>().ActiveTab);
        Assert.True(page.CanGoBack);
        Assert.True(page.CanGoForward);

        UITestCommandResult forward = await page.GoForwardAsync(TestContext.Current.CancellationToken);

        Assert.True(forward.Succeeded);
        Assert.Equal("/client-core?tab=b", page.Address);
        Assert.Equal("b", page.Controller<UITestClientCoreController>().ActiveTab);

        _ = await page.Component("effect-back").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Equal("/client-core?tab=a", page.Address);
        Assert.Equal("a", page.Controller<UITestClientCoreController>().ActiveTab);
    }

    [Fact]
    public async Task ClientStoreReadsWritesAndRemovesComponentPreferences()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);

        Assert.Null(page.Store.Get("catalog", "columns"));

        page.Store.Set("catalog", "columns", "price,title");

        Assert.Equal("price,title", page.Store.Get("catalog", "columns"));
        Assert.Equal("price,title", page.Store.Get(page.Component("catalog").ClientComponentId(), "columns"));

        page.Store.Remove("catalog", "columns");
        Assert.Null(page.Store.Get("catalog", "columns"));
    }

    [Fact]
    public async Task ClientPageChangedRaisesBatchedChangeSets()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await OpenAsync(app);
        List<UIClientPageChange> batches = [];
        page.ClientPage.Changed += batches.Add;

        page.SetResponsiveTier(UIResponsiveTier.Sm);

        UIClientPageChange tierBatch = Assert.Single(batches);
        Assert.True(tierBatch.TierChanged);
        batches.Clear();

        _ = await page.Component("category-filter").SetValueAsync("compute", TestContext.Current.CancellationToken);

        Assert.Contains(batches, static b => b.Properties.Count > 0);
        batches.Clear();

        _ = await page.Component("push-tab-a").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Contains(batches, static b => b.NavigationChanged && b.Effects.Count > 0);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestClientCoreController()),
            application => application.Route<UITestClientCoreView, UITestClientCoreController>(Route)
        );

    private static Task<UITestPage> OpenAsync(UITestApp app)
        => app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
}

internal static class UITestComponentExtensions
{
    public static NE.Standard.UI.Abstractions.Identity.UIComponentId ClientComponentId(this UITestComponent component)
        => component.GetType()
            .GetField("_component", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(component) is UIClientComponent clientComponent
            ? clientComponent.Node.ComponentId
            : default;
}

internal sealed partial class ClientCoreItem : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = string.Empty;

    [RecursiveMember]
    public partial string Title { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string Category { get; set; } = string.Empty;

    [RecursiveMember]
    public partial decimal Price { get; set; }
}

internal sealed partial class EditableRowItem : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = string.Empty;

    [RecursiveMember]
    public partial string Title { get; set; } = string.Empty;
}

internal sealed class ClientCoreWindowedSource : UIItemSourceBase<ClientCoreItem>
{
    private readonly ClientCoreItem[] _all =
    [
        new() { Id = "w0", Title = "W0", Category = "win", Price = 10 },
        new() { Id = "w2", Title = "W2", Category = "win", Price = 20 },
        new() { Id = "w4", Title = "W4", Category = "win", Price = 30 },
        new() { Id = "w6", Title = "W6", Category = "win", Price = 40 },
        new() { Id = "w8", Title = "W8", Category = "win", Price = 50 },
        new() { Id = "w10", Title = "W10", Category = "win", Price = 60 }
    ];

    protected override Task<UIItemWindow<ClientCoreItem>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
    {
        var start = request.Anchor.Kind switch
        {
            UIItemAnchorKind.Offset => Math.Clamp(request.Anchor.Offset, 0, _all.Length),
            UIItemAnchorKind.After => FindKeyIndex(_all, request.Anchor.Key) + 1,
            UIItemAnchorKind.Before => Math.Max(0, FindKeyIndex(_all, request.Anchor.Key) - request.Count),
            _ => 0
        };

        ClientCoreItem[] slice = [.. _all.Skip(start).Take(request.Count)];
        return Task.FromResult(new UIItemWindow<ClientCoreItem>(slice)
        {
            Offset = start,
            TotalCount = _all.Length,
            HasMoreBefore = start > 0,
            HasMoreAfter = start + slice.Length < _all.Length
        });
    }

    private static int FindKeyIndex(ClientCoreItem[] items, string? key)
    {
        for (var i = 0; i < items.Length; i++)
        {
            if (string.Equals(items[i].Id, key, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }
}

internal sealed class UITestClientCoreView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.client-core";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent("responsive-banner")
                .SetTitle("Banner")
                .SetVisibility(UIResponsive<UIVisibility>.Create(UIVisibility.Collapsed, md: UIVisibility.Visible))
                .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Absolute(120), md: UILayoutLength.Absolute(280), xl: UILayoutLength.Absolute(480)))
            )
            .AddChild(new TextInputComponent("category-filter")
                .BindValue(nameof(UITestClientCoreController.CategoryFilter))
            )
            .AddChild(new SelectComponent("sort-mode")
                .SetOptions([
                    new OptionItem { Id = "none", Title = "None" },
                    new OptionItem { Id = "price-asc", Title = "Price Asc" }
                ])
                .BindValue(nameof(UITestClientCoreController.SortMode))
            )
            .AddChild(new ItemsViewComponent("catalog")
                .BindItems(nameof(UITestClientCoreController.Catalog))
                .FilterBy("category-filter", IInputComponent.ValueProperty, nameof(ClientCoreItem.Category), UIComparisonOperator.Equal)
                .SortBy("sort-mode", IInputComponent.ValueProperty, nameof(ClientCoreItem.Price), UIItemsSortDirection.Ascending, UIComparisonOperator.Equal, "price-asc")
                .SetTemplate(new TextComponent("item-title").BindTitle(nameof(ClientCoreItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("windowed-list")
                .BindSource(nameof(UITestClientCoreController.WindowedItems))
                .SetWindowSize(4)
                .SetTemplate(new TextComponent("win-title").BindTitle(nameof(ClientCoreItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("editable-rows")
                .BindItems(nameof(UITestClientCoreController.EditableRows))
                .SetTemplate(new TextInputComponent("row-title")
                    .SetFormId("rows-form")
                    .BindValue(nameof(EditableRowItem.Title), UIBindingScope.Relative, UIBindingMode.OnSubmit)
                    .Required("Row title is required.", UIValidationTrigger.Submit)
                )
            )
            .AddChild(new ButtonComponent("save-rows").OnSubmit("rows-form", nameof(UITestClientCoreController.SaveRows)))
            .AddChild(new ButtonComponent("push-tab-a").OnClick(nameof(UITestClientCoreController.PushTabA)))
            .AddChild(new ButtonComponent("push-tab-b").OnClick(nameof(UITestClientCoreController.PushTabB)))
            .AddChild(new ButtonComponent("effect-back").OnClick(nameof(UITestClientCoreController.StepBack)));
}

internal sealed partial class UITestClientCoreController : UIControllerBase
{
    public UITestClientCoreController()
    {
        CategoryFilter = string.Empty;
        SortMode = "none";
        ActiveTab = string.Empty;
    }

    [RecursiveMember]
    public partial string CategoryFilter { get; set; }

    [RecursiveMember]
    public partial string SortMode { get; set; }

    [RecursiveMember]
    public partial string ActiveTab { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<ClientCoreItem> Catalog { get; } =
    [
        new() { Id = "p1", Title = "Edge Node", Category = "compute", Price = 80 },
        new() { Id = "p2", Title = "Vault Node", Category = "storage", Price = 40 },
        new() { Id = "p3", Title = "Core Node", Category = "compute", Price = 20 },
        new() { Id = "p4", Title = "Cache Box", Category = "cache", Price = 10 }
    ];

    [RecursiveMember(false)]
    public ClientCoreWindowedSource WindowedItems { get; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<EditableRowItem> EditableRows { get; } =
    [
        new() { Id = "r1", Title = "Alpha" },
        new() { Id = "r2", Title = "Beta" }
    ];

    public int RowSaves { get; private set; }

    [UICommand]
    internal void SaveRows()
        => RowSaves++;

    [UICommand]
    internal static UICommandResult PushTabA()
        => UICommandResult.Ok([new PushAddressEffect(new Dictionary<string, object?> { ["tab"] = "a" })]);

    [UICommand]
    internal static UICommandResult PushTabB()
        => UICommandResult.Ok([new PushAddressEffect(new Dictionary<string, object?> { ["tab"] = "b" })]);

    [UICommand]
    internal static UICommandResult StepBack()
        => UICommandResult.Ok([new NavigateBackEffect("/client-core")]);

    protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        ActiveTab = navigation.TryGetParameter("tab", out var tab) ? tab : string.Empty;
        return Task.CompletedTask;
    }
}
