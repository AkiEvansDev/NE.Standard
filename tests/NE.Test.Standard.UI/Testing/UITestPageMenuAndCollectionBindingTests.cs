using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// Covers content-address resolution in <see cref="UITestApp"/>, collection bindings in <see cref="UIClientPage.ComponentBoundTo"/>, and
/// nested submenu rows in <see cref="UIClientComponent"/> and <see cref="UIClientRow"/>.
/// </summary>
public sealed class UITestPageMenuAndCollectionBindingTests
{
    private const string Route = "/menu-and-collections";

    [Fact]
    public async Task UITestAppProvidesAContentAddressResolverAndLetsConfigureServicesOverrideIt()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/_ne/content/avatars/u-42", page.Component("avatar-url").Title);

        await using UITestApp custom = UITestApp.Create<UITestStartup>(
            services =>
            {
                _ = services.Replace(ServiceDescriptor.Singleton<IUIContentAddressResolver>(new UIContentAddress("/custom-content")));
                _ = services.AddTransient(provider => new UITestMenuAndCollectionsController(provider.GetRequiredService<IUIContentAddressResolver>()));
            },
            application => application.Route<UITestMenuAndCollectionsView, UITestMenuAndCollectionsController>(Route)
        );
        UITestPage customPage = await custom.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/custom-content/avatars/u-42", customPage.Component("avatar-url").Title);
    }

    [Fact]
    public async Task ComponentBoundToFindsBindItemsBindSourceAndSplitButtonMenus()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientComponent list = page.ComponentBoundTo(nameof(UITestMenuAndCollectionsController.Rows));
        UIClientComponent sourced = page.ComponentBoundTo(nameof(UITestMenuAndCollectionsController.Windowed));
        UIClientComponent extras = page.ComponentBoundTo(nameof(UITestMenuAndCollectionsController.Extras));

        Assert.Equal("rows-list", list.Id);
        Assert.Equal(2, list.Rows.Count);
        Assert.Equal("windowed-list", sourced.Id);
        Assert.Equal(page.ComponentNamed("More").Menu.Id, extras.Id);
        Assert.Equal("scenarios", extras.Row("scenarios").Key);
    }

    [Fact]
    public async Task NestedSubmenuRowsAreIndexedAndClickedAfterPostAttachMutations()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientComponent menu = page.ComponentNamed("More").Menu;

        Assert.Empty(menu.Row("scenarios").Rows);

        page.Controller<UITestMenuAndCollectionsController>().LoadScenarios();
        await page.FlushAsync(TestContext.Current.CancellationToken);

        UIClientRow scenarios = menu.Row("scenarios");

        Assert.Equal(2, scenarios.Rows.Count);
        Assert.Equal("scenario-run:alpha", scenarios.Rows[0].Key);

        UIClientCommandResult viaParent = await scenarios.Row("scenario-run:alpha").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(viaParent.Succeeded);
        Assert.Equal("scenario-run:alpha", page.Controller<UITestMenuAndCollectionsController>().LastExtra);

        UIClientCommandResult viaMenu = await menu.Row("scenario-run:beta").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(viaMenu.Succeeded);
        Assert.Equal("scenario-run:beta", page.Controller<UITestMenuAndCollectionsController>().LastExtra);
    }

    [Fact]
    public async Task AmbiguousSubmenuKeysRequireParentRowAndClosedParentsCloseSubentries()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientComponent menu = page.ComponentBoundTo(nameof(UITestMenuAndCollectionsController.Extras));

        InvalidOperationException duplicate = Assert.Throws<InvalidOperationException>(() => menu.Row("shared"));

        Assert.Contains("2 sub-entries 'shared'", duplicate.Message, StringComparison.Ordinal);

        UIClientCommandResult disambiguated = await menu.Row("group-b").Row("shared").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(disambiguated.Succeeded);
        Assert.Equal("shared", page.Controller<UITestMenuAndCollectionsController>().LastExtra);

        UIClientRow disabledChild = menu.Row("disabled-group").Row("disabled-leaf");
        UIClientRow hiddenChild = menu.Row("hidden-group").Row("hidden-leaf");

        Assert.False(disabledChild.Root.IsEnabled);
        Assert.False(hiddenChild.Root.IsVisible);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => disabledChild.ClickAsync(TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => hiddenChild.ClickAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TypedComponentBoundToDottedTemplateKeysAndTypedItemRulesWorkEndToEnd()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("avatar-url", page.Component("root-stack").ComponentBoundTo<UITestMenuAndCollectionsController>(static x => x.AvatarUrl).Id);
        Assert.Equal("rows-list", page.ComponentBoundTo<UITestMenuAndCollectionsController>(static x => x.Rows).Id);
        Assert.Equal("windowed-list", page.ComponentBoundTo<UITestMenuAndCollectionsController>(static x => x.Windowed).Id);

        UIClientComponent variantList = page.ComponentBoundTo<UITestMenuAndCollectionsController>(static x => x.Variants);
        UIClientRow row = variantList.Row("v-1");

        Assert.Equal("info-title", row.ComponentBoundTo<UITestDottedVariantItem>(static x => x.Meta.Label).Id);
        Assert.Equal("Initial", row.ComponentBoundTo<UITestDottedVariantItem>(static x => x.Meta.Label).Title);

        page.Controller<UITestMenuAndCollectionsController>().Variants[0].Meta.Kind = UITestDottedKind.Warning;
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal("warn-title", variantList.Row("v-1").ComponentBoundTo<UITestDottedVariantItem>(static x => x.Meta.Label).Id);

        UITestDottedVariantItem sample = new("v-2", UITestDottedKind.Info, "Sample");

        Assert.Equal("Info", ItemTemplateSelection.ReadKey(sample, "Meta.Kind"));
        Assert.True(ItemTemplateSelection.CouldName(sample, "Meta.Kind", nameof(UITestDottedKind.Warning)));
        Assert.False(ItemTemplateSelection.CouldName(sample, "Meta.Kind", "Unknown"));

        ItemsViewComponent configured = new ItemsViewComponent("configured")
            .AddItemReads<UITestDottedVariantItem>(static x => x.Meta.Kind, static x => x.Meta.Label)
            .FilterBy<UITestDottedVariantItem>(IInputComponent.ValueProperty, static x => x.Meta.Label)
            .FilterBy<UITestDottedVariantItem>("search", IInputComponent.ValueProperty, static x => x.Meta.Label)
            .FilterBy<UITestDottedVariantItem>(new UIPropertyReference("search", IInputComponent.ValueProperty), static x => x.Meta.Label)
            .FilterBy<UITestDottedVariantItem>(static x => x.Meta.Kind, UIComparisonOperator.Equal, nameof(UITestDottedKind.Info))
            .SortBy<UITestDottedVariantItem>(IInputComponent.ValueProperty, static x => x.Meta.Label)
            .SortBy<UITestDottedVariantItem>("search", IInputComponent.ValueProperty, static x => x.Meta.Label)
            .SortBy<UITestDottedVariantItem>(new UIPropertyReference("search", IInputComponent.ValueProperty), static x => x.Meta.Label)
            .SortBy<UITestDottedVariantItem>(static x => x.Meta.Label, UIItemsSortDirection.Descending);

        Assert.Equal(["Meta.Kind", "Meta.Label"], configured.ItemReads!.Paths);
        Assert.Equal(4, configured.ItemsView!.Filters.Length);
        Assert.Equal(4, configured.ItemsView.Sorts.Length);
        Assert.All(configured.ItemsView.Sorts, static sort => Assert.Equal("Meta.Label", sort.ItemProperty));
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(provider => new UITestMenuAndCollectionsController(provider.GetRequiredService<IUIContentAddressResolver>())),
            application => application.Route<UITestMenuAndCollectionsView, UITestMenuAndCollectionsController>(Route)
        );
}

internal sealed class UITestMenuAndCollectionsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.menu-and-collections";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent("root-stack")
            .AddChild(new TextComponent("avatar-url").BindTitle<UITestMenuAndCollectionsController>(static x => x.AvatarUrl).AsContent())
            .AddChild(new ItemsViewComponent("rows-list").BindItems<UITestMenuAndCollectionsController>(static x => x.Rows))
            .AddChild(new ItemsViewComponent("windowed-list").BindSource<UITestMenuAndCollectionsController>(static x => x.Windowed))
            .AddChild(new ItemsViewComponent("variant-list")
                .BindItems<UITestMenuAndCollectionsController>(static x => x.Variants)
                .SetTemplateKeyProperty<UITestDottedVariantItem>(static x => x.Meta.Kind)
                .AddTemplateVariant(nameof(UITestDottedKind.Info), new TextComponent("info-title").BindTitle<UITestDottedVariantItem>(static x => x.Meta.Label, UIBindingScope.Relative).AsContent())
                .AddTemplateVariant(nameof(UITestDottedKind.Warning), new TextComponent("warn-title").BindTitle<UITestDottedVariantItem>(static x => x.Meta.Label, UIBindingScope.Relative).AsContent())
            )
            .AddChild(new SplitButtonComponent("more")
                .SetTitle("More")
                .AsContent()
                .BindItems<UITestMenuAndCollectionsController>(static x => x.Extras)
                .OnItemClickWithItemKey(nameof(UITestMenuAndCollectionsController.PickExtra))
            );
}

internal sealed partial class UITestMenuAndCollectionsController(IUIContentAddressResolver addresses) : UIControllerBase
{
    private readonly MenuItem _scenarios = new() { Id = "scenarios", Title = "Scenarios" };

    [RecursiveMember]
    public partial string AvatarUrl { get; set; } = addresses.AddressOf("avatars/u-42");

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Rows { get; } = [new("r-1", "One"), new("r-2", "Two")];

    [RecursiveMember(false)]
    public UITestMessageItemSource Windowed { get; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<UITestDottedVariantItem> Variants { get; } = [new("v-1", UITestDottedKind.Info, "Initial")];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> Extras { get; } = [];

    public string? LastExtra { get; private set; }

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        Extras.Add(_scenarios);

        MenuItem groupA = new() { Id = "group-a", Title = "Group A" };
        groupA.Items.Add(new MenuItem { Id = "shared", Title = "Shared A" });
        Extras.Add(groupA);

        MenuItem groupB = new() { Id = "group-b", Title = "Group B" };
        groupB.Items.Add(new MenuItem { Id = "shared", Title = "Shared B" });
        Extras.Add(groupB);

        MenuItem disabledGroup = new() { Id = "disabled-group", Title = "Disabled", Enabled = false };
        disabledGroup.Items.Add(new MenuItem { Id = "disabled-leaf", Title = "Disabled leaf" });
        Extras.Add(disabledGroup);

        MenuItem hiddenGroup = new() { Id = "hidden-group", Title = "Hidden", Visibility = UIVisibility.Collapsed };
        hiddenGroup.Items.Add(new MenuItem { Id = "hidden-leaf", Title = "Hidden leaf" });
        Extras.Add(hiddenGroup);

        return Task.CompletedTask;
    }

    internal void LoadScenarios()
    {
        _scenarios.Items.Add(new MenuItem { Id = "scenario-run:alpha", Title = "Alpha" });
        _scenarios.Items.Add(new MenuItem { Id = "scenario-run:beta", Title = "Beta" });
    }

    [UICommand]
    internal void PickExtra(string id)
        => LastExtra = id;
}

internal enum UITestDottedKind
{
    Info,
    Warning
}

internal sealed partial class UITestDottedMeta : RecursiveObservable
{
    [RecursiveMember]
    public partial UITestDottedKind Kind { get; set; }

    [RecursiveMember]
    public partial string Label { get; set; } = string.Empty;
}

internal sealed partial class UITestDottedVariantItem : RecursiveObservable, IBindableItem
{
    public UITestDottedVariantItem(string id, UITestDottedKind kind, string label)
    {
        Id = id;
        Meta = new UITestDottedMeta { Kind = kind, Label = label };
    }

    [RecursiveMember(false)]
    public string Id { get; }

    [RecursiveMember]
    public partial UITestDottedMeta Meta { get; set; }
}
