using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestNestedQueryGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Rows { get; } = [new TextItem { Id = "r1", Title = "Alpha" }, new TextItem { Id = "r2", Title = "Beta" }];

    [RecursiveMember]
    public partial UIItemsView View { get; set; } = new UIItemsView(sorts: [new UIItemsSort(nameof(TextItem.Title), UIItemsSortDirection.Ascending)]);

    [RecursiveMember]
    public partial UIItemsQuery? Query { get; set; }
}

internal sealed partial class UITestWindowGateController : UIControllerBase
{
    [RecursiveMember(false)]
    public UITestMessageItemSource Messages { get; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<UITestNestedQueryGroup> Groups { get; } = [new UITestNestedQueryGroup("g1")];

    [RecursiveMember]
    public partial UIVisibility Shown { get; set; } = UIVisibility.Visible;

    [RecursiveMember]
    public partial bool Enabled { get; set; } = true;

    [RecursiveMember]
    public partial bool Loading { get; set; }

    [RecursiveMember]
    public partial string Filter { get; set; } = "";

    [RecursiveMember]
    public partial UIItemsQuery? Query { get; set; }
}

/// <summary>
/// A windowed list whose visibility, enablement and loading the controller holds, filtered by a bound field and sorted by title, with
/// the viewer's query bound.
/// </summary>
internal sealed class UITestWindowGateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.window-gates";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("window-filter").BindValue(nameof(UITestWindowGateController.Filter)))
            .AddChild(new ItemsViewComponent("window-list")
                .BindSource(nameof(UITestWindowGateController.Messages))
                .Bind(IVisualComponent.VisibilityProperty, nameof(UITestWindowGateController.Shown))
                .Bind(IVisualComponent.EnabledProperty, nameof(UITestWindowGateController.Enabled))
                .Bind(IVisualComponent.LoadingProperty, nameof(UITestWindowGateController.Loading))
                .Bind(IItemsComponent.QueryProperty, nameof(UITestWindowGateController.Query), mode: UIBindingMode.TwoWay)
                .FilterBy("window-filter", IInputComponent.ValueProperty, nameof(UITestMessageItem.Title))
                .SortBy(nameof(UITestMessageItem.Title))
                .SetTemplate(new TextInputComponent("window-title").BindValue(nameof(UITestMessageItem.Title), UIBindingScope.Relative, UIBindingMode.TwoWay))
            )
            .AddChild(new ItemsViewComponent("nested-query-groups")
                .BindItems(nameof(UITestWindowGateController.Groups))
                .SetTemplate(new TableComponent("nested-table")
                    .BindItems(nameof(UITestNestedQueryGroup.Rows), UIBindingScope.Relative)
                    .Bind(IItemsComponent.ItemsViewProperty, nameof(UITestNestedQueryGroup.View), UIBindingScope.Relative)
                    .Bind(IItemsComponent.QueryProperty, nameof(UITestNestedQueryGroup.Query), UIBindingScope.Relative, UIBindingMode.TwoWay)
                    .AddColumn("Title", new TextComponent().BindTitle(nameof(TextItem.Title), UIBindingScope.Relative), key: "title")
                )
            );
}

/// <summary>
/// A window of a host the server knows hidden is not read; one disabled or loading is still shown, and read. The query the page writes
/// is held to the terms the host offers — its rules' properties and operators, and what a package names — and never runs a regular
/// expression; one the controller sets is its own. A read that fails is shown to the page that asked.
/// </summary>
public sealed class UIItemWindowGateTests
{
    [Fact]
    public async Task AWindowOfAHiddenHostIsNotRead()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        controller.Shown = UIVisibility.Collapsed;

        _ = await RequestWindowAsync(testHost, resolution);

        Assert.Equal(0, controller.Messages.Requests);

        controller.Shown = UIVisibility.Visible;

        _ = await RequestWindowAsync(testHost, resolution);

        Assert.Equal(1, controller.Messages.Requests);
    }

    /// <summary>A disabled or loading host is shown, with its rows: only hidden stops the read.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AWindowOfADisabledOrLoadingHostIsRead(bool enabled, bool loading)
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        controller.Enabled = enabled;
        controller.Loading = loading;

        _ = await RequestWindowAsync(testHost, resolution);

        Assert.Equal(1, controller.Messages.Requests);
    }

    [Fact]
    public async Task AViewersTermTheHostOffersReachesTheSource()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        _ = await WriteQueryAsync(testHost, resolution, Filter(nameof(UITestMessageItem.Title), UIComparisonOperator.LikeIgnoreCase), Sort(nameof(UITestMessageItem.Title)));

        Assert.Equal(UIComparisonOperator.LikeIgnoreCase, Assert.Single(controller.Query!.Filters).Operator);

        _ = await RequestWindowAsync(testHost, resolution);

        Assert.Equal(UIComparisonOperator.LikeIgnoreCase, Assert.Single(controller.Messages.LastRequest!.Query.Filters).Operator);
    }

    [Theory]
    [InlineData(nameof(UITestMessageItem.Due), UIComparisonOperator.Equal)]
    [InlineData(nameof(UITestMessageItem.Title), UIComparisonOperator.Equal)]
    [InlineData(nameof(UITestMessageItem.Title), UIComparisonOperator.Regex)]
    public async Task AViewersFilterTheHostDoesNotOfferIsRefused(string property, UIComparisonOperator @operator)
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteQueryAsync(testHost, resolution, Filter(property, @operator), sort: null);

        AssertRefused(resolution, controller, answer);
    }

    [Fact]
    public async Task AViewersSortTheHostDoesNotOfferIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteQueryAsync(testHost, resolution, filter: null, Sort(nameof(UITestMessageItem.Due)));

        AssertRefused(resolution, controller, answer);
    }

    /// <summary>A query the controller sets is the author's own: its window is read, whatever terms it names.</summary>
    [Fact]
    public async Task AQueryTheControllerSetsIsNeverRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        controller.Query = new UIItemsQuery([new UIItemFilterTerm(nameof(UITestMessageItem.Due), UIComparisonOperator.Equal, "x")], [new UIItemSortTerm(nameof(UITestMessageItem.Due), UIItemsSortDirection.Ascending)]);

        _ = await RequestWindowAsync(testHost, resolution);

        Assert.Equal(nameof(UITestMessageItem.Due), Assert.Single(controller.Messages.LastRequest!.Query.Filters).ItemProperty);
    }

    /// <summary>An unoffered term the controller placed on Query may be preserved alongside the viewer's own terms, never dropped or altered by the page.</summary>
    [Fact]
    public async Task AControllersUnofferedTermMayBeKeptByTheViewerButNeverDroppedOrAltered()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);
        UIComponentId list = resolution.CompiledView.Graph.GetRequiredComponentId("window-list");
        UIItemsQuery seeded = new(
            [new UIItemFilterTerm(nameof(UITestMessageItem.Due), UIComparisonOperator.Equal, 42)],
            [new UIItemSortTerm(nameof(UITestMessageItem.Due), UIItemsSortDirection.Ascending)]
        );

        controller.Query = seeded;

        // Dropping the controller's unoffered filter — by writing only an offered one, an empty query, or null — is refused.
        ServerChangeSet dropped = await WriteRawQueryAsync(testHost, resolution, [Filter(nameof(UITestMessageItem.Title), UIComparisonOperator.LikeIgnoreCase)], []);
        Assert.Same(seeded, controller.Query);
        Assert.Contains(dropped.Updates, update => update is ServerValueUIUpdate value && value.Address.Component.Id == list && value.Address.Property == IItemsComponent.QueryProperty);

        ServerChangeSet cleared = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(list, IItemsComponent.QueryProperty), Value = null }] },
            TestContext.Current.CancellationToken
        );
        Assert.Same(seeded, controller.Query);
        Assert.Contains(cleared.Updates, update => update is ServerValueUIUpdate value && value.Address.Component.Id == list && value.Address.Property == IItemsComponent.QueryProperty);

        // Altering the controller's unoffered filter value is refused.
        Dictionary<string, object?> alteredDue = new() { ["itemProperty"] = nameof(UITestMessageItem.Due), ["operator"] = nameof(UIComparisonOperator.Equal), ["value"] = 99 };
        _ = await WriteRawQueryAsync(testHost, resolution, [alteredDue], []);
        Assert.Same(seeded, controller.Query);

        // Keeping the controller's unoffered filter intact (even as round-tripped double 42.0) while adding an offered filter and keeping or replacing the sort succeeds.
        Dictionary<string, object?> keptDue = new() { ["itemProperty"] = nameof(UITestMessageItem.Due), ["operator"] = nameof(UIComparisonOperator.Equal), ["value"] = 42.0 };
        Dictionary<string, object?> keptSort = new() { ["itemProperty"] = nameof(UITestMessageItem.Due), ["direction"] = nameof(UIItemsSortDirection.Ascending) };
        _ = await WriteRawQueryAsync(testHost, resolution, [keptDue, Filter(nameof(UITestMessageItem.Title), UIComparisonOperator.LikeIgnoreCase)], [keptSort]);

        Assert.Equal(2, controller.Query.Filters.Length);
        Assert.Equal(nameof(UITestMessageItem.Due), Assert.Single(controller.Query.Sorts).ItemProperty);
    }

    [Fact]
    public async Task AControllersSearchCannotBeClearedWhenSearchIsNotOfferedAndNestedRowTablesAcceptOfferedSorts()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);
        UIComponentId list = resolution.CompiledView.Graph.GetRequiredComponentId("window-list");
        UIComponentId nestedTable = resolution.CompiledView.Graph.GetRequiredComponentId("nested-table");
        UIItemsQuery lockedSearch = new([], [], search: "tenant-a");

        controller.Query = lockedSearch;

        // Writing an empty query (Search: null) or null when AllowSearch is false must be refused rather than wiping Search.
        ServerChangeSet emptyQuery = await WriteRawQueryAsync(testHost, resolution, [], []);
        Assert.Same(lockedSearch, controller.Query);
        Assert.Contains(emptyQuery.Updates, update => update is ServerValueUIUpdate value && value.Address.Component.Id == list && value.Address.Property == IItemsComponent.QueryProperty);

        // Keeping the controller's Search intact while adding an offered sort succeeds.
        ServerChangeSet keptSearch = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(list, IItemsComponent.QueryProperty),
                        Value = new Dictionary<string, object?> { ["filters"] = Array.Empty<object?>(), ["sorts"] = new object?[] { Sort(nameof(UITestMessageItem.Title)) }, ["search"] = "tenant-a" }
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        Assert.Empty(keptSearch.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal("tenant-a", controller.Query!.Search);
        Assert.Equal(nameof(UITestMessageItem.Title), Assert.Single(controller.Query.Sorts).ItemProperty);

        // A table nested inside an ItemsView row with Relative-bound ItemsView and Query accepts its offered sort and refuses an unoffered one.
        ServerChangeSet nestedOffered = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(nestedTable, IItemsComponent.QueryProperty, ["g1"]),
                        Value = new Dictionary<string, object?> { ["filters"] = Array.Empty<object?>(), ["sorts"] = new object?[] { Sort(nameof(TextItem.Title)) } }
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        Assert.Empty(nestedOffered.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal(nameof(TextItem.Title), Assert.Single(controller.Groups[0].Query!.Sorts).ItemProperty);

        ServerChangeSet nestedUnoffered = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(nestedTable, IItemsComponent.QueryProperty, ["g1"]),
                        Value = new Dictionary<string, object?> { ["filters"] = Array.Empty<object?>(), ["sorts"] = new object?[] { Sort(nameof(TextItem.Description)) } }
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        _ = Assert.Single(nestedUnoffered.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal(nameof(TextItem.Title), Assert.Single(controller.Groups[0].Query!.Sorts).ItemProperty);
    }

    /// <summary>What a package offers is taken as offered, but a regular expression never is.</summary>
    [Fact]
    public void APackagesTermsAllowWhatTheyNameButNoRegularExpression()
    {
        UIItemsQueryTerms terms = new([nameof(UITestMessageItem.Due)], [UIComparisonOperator.GreaterOrEqual, UIComparisonOperator.Regex], [nameof(UITestMessageItem.Due)]);

        Assert.True(terms.Allows(new UIItemFilterTerm(nameof(UITestMessageItem.Due), UIComparisonOperator.GreaterOrEqual, "2026-01-01")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(UITestMessageItem.Due), UIComparisonOperator.Regex, ".*")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(UITestMessageItem.Title), UIComparisonOperator.GreaterOrEqual, "a")));
        Assert.False(terms.AllowSearch);
        Assert.True(terms.Allows(new UIItemSortTerm(nameof(UITestMessageItem.Due), UIItemsSortDirection.Ascending)));
        Assert.False(terms.Allows(new UIItemSortTerm(nameof(UITestMessageItem.Title), UIItemsSortDirection.Ascending)));
        Assert.True(new UIItemsQueryTerms([], [], allowSearch: true).AllowSearch);
    }

    [Fact]
    public async Task AReadThatFailsIsShownToThePageThatAskedForIt()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestWindowGateController controller) = await AttachAsync(testHost);

        controller.Messages.BeforeRead = static () => throw new InvalidOperationException("The store is down.");

        _ = await RequestWindowAsync(testHost, resolution);

        (_, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults, sent => sent.Handle.Instance.Id == resolution.Handle.Instance.Id);

        _ = Assert.IsType<ShowNotificationEffect>(Assert.Single(pushed.Command.Effects));
    }

    /// <summary>A refused query never reaches the controller, and the page is answered with the value the server holds.</summary>
    private static void AssertRefused(RuntimeResolution resolution, UITestWindowGateController controller, ServerChangeSet answer)
    {
        UIComponentId list = resolution.CompiledView.Graph.GetRequiredComponentId("window-list");

        Assert.Null(controller.Query);
        Assert.Contains(answer.Updates, update => update is ServerValueUIUpdate value && value.Address.Component.Id == list && value.Address.Property == IItemsComponent.QueryProperty);
    }

    /// <summary>A filter term as the page's items-query reader sends it.</summary>
    private static Dictionary<string, object?> Filter(string property, UIComparisonOperator @operator)
        => new() { ["itemProperty"] = property, ["operator"] = @operator.ToString(), ["value"] = "x" };

    private static Dictionary<string, object?> Sort(string property)
        => new() { ["itemProperty"] = property, ["direction"] = nameof(UIItemsSortDirection.Ascending) };

    /// <summary>The page's write of the host's query, as the wire carries it.</summary>
    private static Task<ServerChangeSet> WriteQueryAsync(UITestHost testHost, RuntimeResolution resolution, Dictionary<string, object?>? filter, Dictionary<string, object?>? sort)
        => WriteRawQueryAsync(testHost, resolution, filter is null ? [] : [filter], sort is null ? [] : [sort]);

    private static Task<ServerChangeSet> WriteRawQueryAsync(UITestHost testHost, RuntimeResolution resolution, object?[] filters, object?[] sorts)
    {
        return testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId("window-list"), IItemsComponent.QueryProperty),
                        Value = new Dictionary<string, object?> { ["filters"] = filters, ["sorts"] = sorts }
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestWindowGateView, UITestWindowGateController>("/window-gates"));

    private static async Task<(RuntimeResolution Resolution, UITestWindowGateController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/window-gates", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestWindowGateController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> RequestWindowAsync(UITestHost testHost, RuntimeResolution resolution)
        => testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("window-list"),
                Anchor = UIItemAnchor.Start,
                Count = 5,
                Mode = UIItemWindowMode.Replace
            },
            TestContext.Current.CancellationToken
        );
}
