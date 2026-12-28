using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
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
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>Pins <see cref="UITestPage"/> OnSubmit refusal handling, fixed-index and row-relative binding lookup, and <see cref="UIClientRow.ChooseAsync"/>.</summary>
public sealed class UITestPageRegressionTests
{
    private const string Route = "/test-page-regressions";

    [Fact]
    public async Task OnSubmitCommandStopsWhenServerGateOrValidationRefusesHeldValueAndDiscardClearsRefusal()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UITestPageRegressionController controller = page.Controller<UITestPageRegressionController>();
        UIClientComponent tier = page.Component("tier");
        UIClientComponent due = page.Component("due");

        UIClientCommandResult staged = await tier.SetValueAsync("gold", TestContext.Current.CancellationToken);
        Assert.True(staged.Succeeded);

        controller.Tiers.RemoveAt(1);

        UIClientCommandResult gateSubmit = await page.Component("save-order").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(gateSubmit.Succeeded);
        Assert.Equal(0, controller.SavedOrders);
        Assert.Equal("free", controller.SelectedTier);
        Assert.Equal("free", tier.Value);

        UIClientCommandResult badDate = await due.SetValueAsync("31.02.2026", TestContext.Current.CancellationToken);
        Assert.True(badDate.Succeeded);

        UIClientCommandResult validationSubmit = await page.Component("save-order").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(validationSubmit.Succeeded);
        Assert.Equal(0, controller.SavedOrders);
        Assert.NotNull(due.ValidationMessage);

        UIClientCommandResult reset = await page.Component("reset-order").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(reset.Succeeded);
        Assert.Null(due.ValidationMessage);
    }

    [Fact]
    public async Task ComponentBoundToDisambiguatesFixedIndicesRowRelativeBindingsActiveCompositeVariantsAndMenuKinds()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientRow listRow = page.Component("scoped-rows").Row("r1");
        Assert.Equal("row-title", listRow.ComponentBoundTo(nameof(UITestTaggedRowItem.Title)).Id);
        Assert.Equal("fixed-zero", listRow.ComponentBoundTo<UITestTaggedRowItem>(static x => x.Tags[0].Title).Id);
        Assert.Equal("fixed-one", listRow.ComponentBoundTo<UITestTaggedRowItem>(static x => x.Tags[1].Title).Id);

        UIClientComponent settings = page.Component("settings");
        Assert.Equal("text-editor", settings.Row("host").ComponentBoundTo(nameof(KeyValueActionItem.EditValue)).Id);
        Assert.Equal("num-editor", settings.Row("port").ComponentBoundTo(nameof(KeyValueActionItem.EditValue)).Id);

        UIClientComponent menu = page.Component("menu");
        Assert.True(menu.Row("run").Root.IsEnabled);
        Assert.False(menu.Row("section").Root.IsEnabled);
        Assert.False(menu.Row("divider").Root.IsEnabled);
    }

    [Fact]
    public async Task RowChooseAsyncWritesSelectAndMultiSelectValuesAndStopsWhenChoiceWriteIsRefused()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UITestPageRegressionController controller = page.Controller<UITestPageRegressionController>();

        UIClientCommandResult singleChoice = await page.Component("single-select").Row("b").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(singleChoice.Succeeded);
        Assert.Equal("b", controller.SingleChoice);

        UIClientCommandResult multiChoice = await page.Component("multi-select").Row("b").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(multiChoice.Succeeded);
        Assert.Equal(["a", "b"], controller.MultiChoice);

        UIClientCommandResult untoggledMultiChoice = await page.Component("multi-select").Row("a").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(untoggledMultiChoice.Succeeded);
        Assert.Equal(["b"], controller.MultiChoice);

        UIClientCommandResult manyListChoice = await page.Component("many-selectable-rows").Row("open").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(manyListChoice.Succeeded);
        Assert.Equal(["open"], controller.ChosenRows);

        UIClientCommandResult untoggledManyListChoice = await page.Component("many-selectable-rows").Row("open").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(untoggledManyListChoice.Succeeded);
        Assert.Empty(controller.ChosenRows);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("selectable-rows").Row("locked").ChooseAsync(TestContext.Current.CancellationToken));
        Assert.Empty(controller.ClickedRows);
        Assert.Equal("open", controller.ChosenRow);

        UIClientRow staleRow = page.Component("selectable-rows").Row("stale");
        _ = controller.SelectableRows.Remove("stale");

        UIClientCommandResult refusedChoice = await staleRow.ChooseAsync(TestContext.Current.CancellationToken);
        Assert.False(refusedChoice.Succeeded);
        Assert.Empty(controller.ClickedRows);
        Assert.Equal("open", controller.ChosenRow);

        UIClientCommandResult clickOnlyChoice = await page.Component("click-only-rows").Row("locked").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(clickOnlyChoice.Succeeded);
        Assert.Equal(["locked"], controller.ClickedRows);
    }

    [Fact]
    public async Task RangeSliderAcceptsCompanionStartAndEndUpdatesInSingleChangeSet()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UITestPageRegressionController controller = page.Controller<UITestPageRegressionController>();
        UIClientComponent band = page.Component("band");

        _ = await band.SetValueAsync(30m, TestContext.Current.CancellationToken);
        _ = await band.SetAsync(IPeriodInputComponent.EndValueProperty, 40m, TestContext.Current.CancellationToken);

        UIClientCommandResult saved = await page.Component("save-band").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(saved.Succeeded);
        Assert.Equal((30m, 40m), (controller.BandStart, controller.BandEnd));
    }

    [Fact]
    public async Task MenuFooterRowsResolveAndDrawerClosesOnlyOnLeafItemChoices()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UITestPageRegressionController controller = page.Controller<UITestPageRegressionController>();
        UIClientComponent nav = page.Component("drawer-menu");

        Assert.Equal(["run", "section", "divider", "pin-check", "account", "prefs"], [.. System.Linq.Enumerable.Select(nav.Rows, static r => r.Key)]);

        page.SetViewportWidth(480);
        _ = await page.OpenDrawerAsync(UISide.Left, TestContext.Current.CancellationToken);
        Assert.True(page.IsDrawerOpen(UISide.Left));

        // Check items and submenu group headers keep the drawer open.
        _ = await nav.Row("pin-check").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.IsDrawerOpen(UISide.Left));

        _ = await nav.Row("account").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(page.IsDrawerOpen(UISide.Left));

        // A leaf item inside Footer (or under a Footer submenu) dispatches OnItemClick and closes the drawer.
        _ = await nav.Row("profile").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.IsDrawerOpen(UISide.Left));
        Assert.Contains("profile", controller.ClickedRows);

        _ = await page.OpenDrawerAsync(UISide.Left, TestContext.Current.CancellationToken);
        _ = await nav.Row("prefs").ClickAsync(TestContext.Current.CancellationToken);
        Assert.False(page.IsDrawerOpen(UISide.Left));
        Assert.Contains("prefs", controller.ClickedRows);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            static services => services.AddTransient(static _ => new UITestPageRegressionController()),
            static application => application.Route<UITestPageRegressionView, UITestPageRegressionController>(Route)
        );
}

internal sealed partial class UITestTaggedRowItem(string id, string title) : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Title { get; set; } = title;

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Tags { get; } = [new("t0", "Zero"), new("t1", "One")];
}

internal sealed partial class UITestPageRegressionController : UIControllerBase
{
    [RecursiveMember]
    public partial string Title { get; set; } = "Page Heading";

    [RecursiveMember(false)]
    public RecursiveCollection<OptionItem> Tiers { get; } =
    [
        new OptionItem { Id = "free", Title = "Free" },
        new OptionItem { Id = "gold", Title = "Gold" }
    ];

    [RecursiveMember]
    public partial string SelectedTier { get; set; } = "free";

    [RecursiveMember]
    public partial DateOnly? DueDate { get; set; }

    public int SavedOrders { get; private set; }

    [RecursiveMember(false)]
    public RecursiveCollection<UITestTaggedRowItem> ScopedRows { get; } = [new("r1", "Row One")];

    [RecursiveMember(false)]
    public RecursiveCollection<KeyValueActionItem> Settings { get; } =
    [
        new KeyValueActionItem { Id = "host", Key = new TextItem { Title = "Host" }, Value = new TextItem { Title = "localhost" }, ShowInput = true, EditValue = "localhost" },
        new KeyValueActionItem { Id = "port", Key = new TextItem { Title = "Port" }, Value = new TextItem { Title = "20" }, ShowInput = true, InputTemplate = "number", EditValue = 20m }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> MenuEntries { get; } =
    [
        new MenuItem { Id = "run", Title = "Run" },
        new MenuItem { Id = "section", Title = "Header", Kind = UIMenuItemKind.Header },
        new MenuItem { Id = "divider", Kind = UIMenuItemKind.Separator }
    ];

    [RecursiveMember]
    public partial string SingleChoice { get; set; } = "a";

    [RecursiveMember]
    public partial string[] MultiChoice { get; set; } = ["a"];

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> SelectableRows { get; } =
    [
        new TextItem { Id = "open", Title = "Open", CanSelect = true },
        new TextItem { Id = "stale", Title = "Stale", CanSelect = true },
        new TextItem { Id = "locked", Title = "Locked", CanSelect = false }
    ];

    [RecursiveMember]
    public partial string ChosenRow { get; set; } = "open";

    [RecursiveMember]
    public partial string[] ChosenRows { get; set; } = [];

    [RecursiveMember]
    public partial decimal BandStart { get; set; } = 10m;

    [RecursiveMember]
    public partial decimal BandEnd { get; set; } = 20m;

    public List<string> ClickedRows { get; } = [];

    [UICommand]
    internal void SaveOrder()
        => SavedOrders++;

    [UICommand]
    internal UICommandResult ResetOrder()
        => UICommandResult.Ok([new DiscardFormEffect("order")]);

    [UICommand]
    internal void SaveSetting(string id)
        => _ = id;

    [UICommand]
    internal void RowClicked(string id)
        => ClickedRows.Add(id);
}

internal sealed class UITestPageRegressionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.page-regressions";

    public override UIViewOptions Options => new() { SideDrawers = UISideDrawers.BelowMd };

    protected override IVisualComponent CreateLeftSide()
        => new MenuComponent("drawer-menu")
            .BindItems(nameof(UITestPageRegressionController.MenuEntries))
            .OnItemClickWithItemKey(nameof(UITestPageRegressionController.RowClicked))
            .AddFooterItems(
                new MenuItem { Id = "pin-check", Title = "Pin", Kind = UIMenuItemKind.Check },
                new MenuItem
                {
                    Id = "account",
                    Title = "Account",
                    Items = { new MenuItem { Id = "profile", Title = "Profile" } }
                },
                new MenuItem { Id = "prefs", Title = "Preferences" }
            );

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new SelectComponent("tier")
                .SetFormId("order")
                .BindOptions(nameof(UITestPageRegressionController.Tiers))
                .BindValue(nameof(UITestPageRegressionController.SelectedTier), mode: UIBindingMode.OnSubmit)
            )
            .AddChild(new DateInputComponent("due")
                .SetFormId("order")
                .SetFormat("dd.MM.yyyy")
                .SetCulture("ru-RU")
                .BindValue(nameof(UITestPageRegressionController.DueDate), mode: UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent("save-order")
                .SetTitle("Save")
                .SetSubmitFormId("order")
                .OnClick(nameof(UITestPageRegressionController.SaveOrder))
            )
            .AddChild(new ButtonComponent("reset-order")
                .SetTitle("Reset")
                .OnClick(nameof(UITestPageRegressionController.ResetOrder))
            )
            .AddChild(new ItemsViewComponent("scoped-rows")
                .BindItems(nameof(UITestPageRegressionController.ScopedRows))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent("root-heading").BindTitle(nameof(UITestPageRegressionController.Title)))
                    .AddChild(new TextComponent("row-title").BindTitle(nameof(UITestTaggedRowItem.Title), UIBindingScope.Relative))
                    .AddChild(new TextComponent("fixed-zero").BindTitle("Tags[0].Title", UIBindingScope.Relative))
                    .AddChild(new TextComponent("fixed-one").BindTitle("Tags[1].Title", UIBindingScope.Relative))
                )
            )
            .AddChild(new KeyValueActionComponent("settings")
                .BindItems(nameof(UITestPageRegressionController.Settings))
                .SetValueInputTemplate(new TextInputComponent("text-editor"))
                .AddValueInputTemplate("number", new NumberInputComponent("num-editor").SetMin(10))
                .EnableEditing(nameof(UITestPageRegressionController.SaveSetting))
            )
            .AddChild(new MenuComponent("menu").BindItems(nameof(UITestPageRegressionController.MenuEntries)))
            .AddChild(new SelectComponent("single-select")
                .SetOptions([new OptionItem { Id = "a", Title = "Alpha" }, new OptionItem { Id = "b", Title = "Beta" }])
                .BindValue(nameof(UITestPageRegressionController.SingleChoice), mode: UIBindingMode.TwoWay)
            )
            .AddChild(new MultiSelectComponent("multi-select")
                .SetOptions([new OptionItem { Id = "a", Title = "Alpha" }, new OptionItem { Id = "b", Title = "Beta" }])
                .BindValue(nameof(UITestPageRegressionController.MultiChoice), mode: UIBindingMode.TwoWay)
            )
            .AddChild(new ItemsViewComponent("selectable-rows")
                .SetSelectionMode(UISelectionMode.One)
                .BindItems(nameof(UITestPageRegressionController.SelectableRows))
                .BindSelectedKey(nameof(UITestPageRegressionController.ChosenRow), mode: UIBindingMode.TwoWay)
                .OnItemClick(nameof(UITestPageRegressionController.RowClicked), UIAction.ArgCurrentItemKey("id"))
                .SetTemplate(new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("many-selectable-rows")
                .SetSelectionMode(UISelectionMode.Many)
                .BindItems(nameof(UITestPageRegressionController.SelectableRows))
                .BindSelectedKeys(nameof(UITestPageRegressionController.ChosenRows), mode: UIBindingMode.TwoWay)
                .SetTemplate(new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("click-only-rows")
                .SetSelectionMode(UISelectionMode.None)
                .BindItems(nameof(UITestPageRegressionController.SelectableRows))
                .OnItemClick(nameof(UITestPageRegressionController.RowClicked), UIAction.ArgCurrentItemKey("id"))
                .SetTemplate(new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new SliderComponent("band")
                .SetFormId("band-form")
                .SetIsRange()
                .SetMin(0)
                .SetMax(100)
                .BindValue(nameof(UITestPageRegressionController.BandStart), mode: UIBindingMode.OnSubmit)
                .BindEndValue(nameof(UITestPageRegressionController.BandEnd), mode: UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent("save-band")
                .SetTitle("Save Band")
                .SetSubmitFormId("band-form")
                .OnClick(nameof(UITestPageRegressionController.SaveOrder))
            );
}
