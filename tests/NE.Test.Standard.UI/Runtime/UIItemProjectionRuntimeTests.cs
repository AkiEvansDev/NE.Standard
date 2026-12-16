using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>Who a row belongs to, read by a sort and nothing else.</summary>
internal sealed partial class UITestRuleOwner : RecursiveObservable
{
    [RecursiveMember]
    public partial string Name { get; set; } = "";
}

/// <summary>A row its host's rules read in part: a status the filter reads, an owner's name the sort reads, a rank the query reads.</summary>
internal sealed partial class UITestRuleItem(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; } = id;

    [RecursiveMember]
    public partial string Status { get; set; } = "open";

    [RecursiveMember]
    public partial int Rank { get; set; }

    [RecursiveMember]
    public partial UITestRuleOwner Owner { get; set; } = new();

    [RecursiveMember]
    public partial string Note { get; set; } = "";
}

internal sealed partial class UITestRuleController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestRuleItem> Rows { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestRuleItem> Ranked { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestRuleItem> Cased { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestRuleItem> Bound { get; } = [];

    [RecursiveMember]
    public partial UIItemsView? BoundView { get; set; } = new([new UIItemsFilter(nameof(UITestRuleItem.Status), UIComparisonOperator.Equal, "open")]);
}

/// <summary>
/// A host filtering by a status and sorting by an owner's name, its rows showing a note; another under a static query on rank; one
/// filtering by the status named in lower case; one whose items view is bound.
/// </summary>
internal sealed class UITestRuleReadsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.rule-reads";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("rule-rows")
                .BindItems(nameof(UITestRuleController.Rows))
                .FilterBy(nameof(UITestRuleItem.Status), UIComparisonOperator.Equal, "open")
                .SortBy($"{nameof(UITestRuleItem.Owner)}.{nameof(UITestRuleOwner.Name)}")
                .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestRuleItem.Note), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("rule-ranked") { Query = new UIItemsQuery([new UIItemFilterTerm(nameof(UITestRuleItem.Rank), UIComparisonOperator.Greater, 1)], []) }
                .BindItems(nameof(UITestRuleController.Ranked))
                .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestRuleItem.Note), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("rule-cased")
                .BindItems(nameof(UITestRuleController.Cased))
                .FilterBy("status", UIComparisonOperator.Equal, "open")
                .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestRuleItem.Note), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("rule-bound")
                .BindItems(nameof(UITestRuleController.Bound))
                .BindItemsView(nameof(UITestRuleController.BoundView))
                .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestRuleItem.Note), UIBindingScope.Relative))
            );
}

/// <summary>
/// A row goes to its host kept to what the host reads, and a list nested in it that nothing of the row reads is not in it: the
/// nested host, bound to it relatively, still gets the list as its own updates.
/// </summary>
public sealed class UIItemProjectionRuntimeTests
{
    [Fact]
    public async Task AnInsertedRowCarriesItsHostsProjectionAndItsNestedListGoesToTheNestedHost()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);
        UITestVariantItem row = new("row-1", "a");

        row.AItems.Add(new UITestItem("child", "Child"));
        controller.VariantItems.Add(row);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] inserts = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(static update => update.Action == CollectionUpdateAction.Insert)];

        ServerCollectionItemChange outer = Assert.Single(Assert.Single(inserts, static update => update.Component.DynamicParameters.Length == 0).Items);
        UIItemProjection projection = Assert.IsType<UIItemProjection>(outer.Projection);

        Assert.False(projection.IsWhole);
        Assert.Contains("Title", projection.Paths);
        Assert.DoesNotContain("AItems", projection.Paths);
        Assert.DoesNotContain("BItems", projection.Paths);

        ServerCollectionItemChange nested = Assert.Single(Assert.Single(inserts, static update => update.Component.DynamicParameters is ["row-1"]).Items);

        Assert.Equal("child", nested.Key);
        Assert.False(Assert.IsType<UIItemProjection>(nested.Projection).IsWhole);
    }

    /// <summary>A property only the filter reads reaches the page with nothing else: the row is sent again, and the page filters it anew.</summary>
    [Fact]
    public async Task AChangeToAPropertyOnlyAFilterReadsSendsTheRowAgain()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Rows.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Status = "closed";

        AssertReplaced(await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken), resolution, "rule-rows", row);
    }

    /// <summary>A sort reading a property of a property: the inner one changing sends the row again too.</summary>
    [Fact]
    public async Task AChangeInsideAPropertyASortReadsSendsTheRowAgain()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Rows.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Owner.Name = "Zed";

        AssertReplaced(await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken), resolution, "rule-rows", row);
    }

    [Fact]
    public async Task AChangeToAPropertyAStaticQueryReadsSendsTheRowAgain()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Ranked.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Rank = 5;

        AssertReplaced(await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken), resolution, "rule-ranked", row);
    }

    /// <summary>A rule naming the property in another case reads it all the same, as the page and the item's writer match names.</summary>
    [Fact]
    public async Task AChangeToAPropertyARuleNamesInAnotherCaseSendsTheRowAgain()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Cased.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Status = "closed";

        AssertReplaced(await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken), resolution, "rule-cased", row);
    }

    /// <summary>A bound items view is read as it stands when a row changes: a property its filter reads sends the row again.</summary>
    [Fact]
    public async Task AChangeToAPropertyABoundItemsViewReadsSendsTheRowAgain()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Bound.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Status = "closed";

        AssertReplaced(await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken), resolution, "rule-bound", row);

        row.Rank = 3;

        Assert.DoesNotContain((await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken)).Updates, static update => update is ServerCollectionChangeUIUpdate);
    }

    /// <summary>A property the row binds reaches the page's rules as its value does: no row is sent again, and none is redrawn.</summary>
    [Fact]
    public async Task AChangeToAPropertyNoRuleReadsSendsOnlyItsValue()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem row = new("row-1");

        controller.Rows.Add(row);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        row.Note = "Noted";

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(sent.Updates, static update => update is ServerCollectionChangeUIUpdate);
        UITestHostFactory.AssertContainsValueUpdate(sent, "Noted");
    }

    [Fact]
    public async Task SeveralRuleChangesAndRemovalCoalesceSingleRowReplaces()
    {
        (UITestHost testHost, RuntimeResolution resolution, UITestRuleController controller) = await AttachRulesAsync();
        using UITestHost host = testHost;
        UITestRuleItem first = new("row-1");
        UITestRuleItem second = new("row-2");

        controller.Rows.Add(first);
        controller.Rows.Add(second);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        first.Status = "closed";
        first.Owner.Name = "Zed";
        second.Status = "closed";
        _ = controller.Rows.Remove(second.Id);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] changes = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        ServerCollectionChangeUIUpdate replace = Assert.Single(changes, static update => update.Action == CollectionUpdateAction.Replace);
        Assert.Equal("row-1", Assert.Single(replace.Items).Key);

        ServerCollectionChangeUIUpdate remove = Assert.Single(changes, static update => update.Action == CollectionUpdateAction.Remove);
        Assert.Equal("row-2", Assert.Single(remove.Items).Key);
    }

    private static async Task<(UITestHost TestHost, RuntimeResolution Resolution, UITestRuleController Controller)> AttachRulesAsync()
    {
        UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UITestRuleController()),
            configureApplication: static application => _ = application.Route<UITestRuleReadsView, UITestRuleController>("/rule-reads")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/rule-reads", "tab-1").ConfigureAwait(false);

        return (testHost, resolution, Assert.IsType<UITestRuleController>(resolution.Runtime!.Controller));
    }

    private static void AssertReplaced(ServerChangeSet sent, RuntimeResolution resolution, string hostId, UITestRuleItem row)
    {
        ServerCollectionChangeUIUpdate replace = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Replace, replace.Action);
        Assert.Equal(resolution.CompiledView.Graph.GetRequiredComponentId(hostId), replace.Component.Id);
        Assert.Same(row, Assert.Single(replace.Items).Item);
    }
}
