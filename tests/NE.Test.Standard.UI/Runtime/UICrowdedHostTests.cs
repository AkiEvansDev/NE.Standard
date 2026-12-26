using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A row withdrawn from a host holding more queued updates than its list whole would cost sends the list whole instead — a reset and
/// its rows, read once — and the round's later changes to it are not read again; a host holding few, or fewer than its rows, goes a row
/// at a time, as ever.
/// </summary>
public sealed class UICrowdedHostTests
{
    [Fact]
    public async Task RowsRemovedFromAHostCrowdedWithUpdatesSendItsListWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.Items)
            item.Title += " changed";

        for (var i = 0; i < 100; i++)
            controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] lists = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], lists.Select(static update => update.Action));
        Assert.Equal(500, lists[1].Items.Length);
        Assert.Equal("item-100", lists[1].Items[0].Key);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => update.Address.Component.DynamicParameters.Length > 0);
    }

    /// <summary>
    /// A long list hundreds of whose rows changed still goes a row at a time: its list whole would cost more than what is queued for it,
    /// and draw every row anew under the reader.
    /// </summary>
    [Fact]
    public async Task ARowRemovedFromALongListHoldingFewerUpdatesThanRowsGoesAsARemove()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 2000).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.Items.Take(600))
            item.Title += " changed";

        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        UITestHostFactory.AssertContainsValueUpdate(sent, "Item 599 changed");
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "Item 0 changed"));
    }

    [Fact]
    public async Task ARowRemovedFromAHostHoldingFewUpdatesGoesAsARemove()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 10).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items[0].Title = "Gone soon";
        controller.Items[1].Title = "Stays";
        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "Gone soon"));
        UITestHostFactory.AssertContainsValueUpdate(sent, "Stays");
    }

    [Fact]
    public async Task AnItemAddedAndRemovedInOneRoundKeepsItsCapturedItemOnInsert()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem transient = new("transient-1", "Transient");
        controller.Items.Add(transient);
        _ = controller.Items.Remove("transient-1");

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] lists = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.All(lists.Where(static u => u.Action == CollectionUpdateAction.Insert).SelectMany(static u => u.Items), static change => Assert.NotNull(change.Item));
    }

    [Fact]
    public async Task TwoThousandRowWritesAndIndividualRemovalsCollapseToSingleReset()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 2000).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.Items)
            item.Title += " changed";

        while (controller.Items.Count > 0)
            controller.Items.RemoveAt(controller.Items.Count - 1);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate reset = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Reset, reset.Action);
        Assert.DoesNotContain(sent.Updates.OfType<ServerValueUIUpdate>(), static update => update.Address.Component.DynamicParameters.Length > 0);
    }

    [Fact]
    public async Task ManyUnboundRowWritesWithASingleRemovalDoNotSendListWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 400).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        for (var round = 0; round < 2; round++)
        {
            foreach (UITestItem item in controller.Items)
                item.UnboundNote = $"note-{round}";
        }

        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
    }

    [Fact]
    public async Task RemovalBeforeManyRowWritesDoesNotSendListWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<DualFieldItemsView, UIHostRuntimeScenarioController>("/crowded-dual-fields")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-dual-fields", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 100).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // Removal happens first when 0 row updates sit in the queue; the 594 writes after it must go in place without resetting the host.
        controller.Items.RemoveAt(0);

        foreach (UITestItem item in controller.Items)
        {
            item.Title += " edited";
            item.Detail = "detail-1";
        }

        for (var extra = 0; extra < 400; extra++)
            controller.Title = $"header-{extra}";

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        UITestHostFactory.AssertContainsValueUpdate(sent, "Item 99 edited");
    }

    [Fact]
    public async Task OneWayToSourceRowWritesWithRemovalDoNotSendListWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<OneWayToSourceItemsView, UIHostRuntimeScenarioController>("/crowded-oneway-source")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-oneway-source", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 300).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        for (var round = 0; round < 2; round++)
        {
            foreach (UITestItem item in controller.Items)
                item.Detail = $"write-only-{round}";
        }

        controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate remove = Assert.Single(sent.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, remove.Action);
        Assert.Equal("item-0", Assert.Single(remove.Items).Key);
        Assert.Empty(sent.Updates.OfType<ServerValueUIUpdate>());
    }

    [Fact]
    public async Task TwoHostsOnOneCollectionSendOnlyTheCrowdedHostWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<TwoHostsItemsView, UIHostRuntimeScenarioController>("/crowded-two-hosts")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-two-hosts", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"item-{i}", $"Item {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // Only Detail changes (bound exclusively inside detail-host, not summary-host), then 100 rows leave.
        foreach (UITestItem item in controller.Items)
            item.Detail = $"detail-{item.Id}";

        for (var i = 0; i < 100; i++)
            controller.Items.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        UIComponentId summaryHostId = resolution.CompiledView.Graph.GetRequiredComponentId("summary-host");
        UIComponentId detailHostId = resolution.CompiledView.Graph.GetRequiredComponentId("detail-host");

        ServerCollectionChangeUIUpdate[] summaryUpdates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(u => u.Component.Id.Equals(summaryHostId))];
        ServerCollectionChangeUIUpdate[] detailUpdates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(u => u.Component.Id.Equals(detailHostId))];

        Assert.Equal(100, summaryUpdates.Length);
        Assert.All(summaryUpdates, static u => Assert.Equal(CollectionUpdateAction.Remove, u.Action));
        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], detailUpdates.Select(static u => u.Action));
        Assert.Equal(500, detailUpdates[1].Items.Length);
    }

    [Fact]
    public async Task ExternalComponentBindingFixedRowReceivesValueUpdateWhenListCollapsesWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<PinnedFirstRowItemsView, UIHostRuntimeScenarioController>("/crowded-pinned-first")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-pinned-first", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestVariantItem parent = new("row-1", "Row 1");
        parent.AItems.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"nested-{i}", $"Nested {i}"))]);
        controller.VariantItems.Add(parent);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in parent.AItems)
            item.Title += " updated";

        for (var i = 599; i >= 100; i--)
            parent.AItems.RemoveAt(i);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        UIComponentId pinnedId = resolution.CompiledView.Graph.GetRequiredComponentId("pinned-first");

        ServerValueUIUpdate pinned = Assert.Single(sent.Updates.OfType<ServerValueUIUpdate>(), u => u.Address.Component.Id.Equals(pinnedId));
        Assert.Equal("Nested 0 updated", pinned.Value);
    }

    [Fact]
    public async Task BulkResetFollowedByCollectionPropertySwapDeliversSwappedItems()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-swappable-items", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.SwappableItems.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"old-{i}", $"Old {i}"))]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem item in controller.SwappableItems)
            item.Title += " stale";

        controller.SwappableItems.Clear();
        controller.SwappableItems = [new UITestItem("swapped-1", "Swapped 1")];

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] lists = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], lists.Select(static u => u.Action));
        Assert.Equal("swapped-1", Assert.Single(lists[1].Items).Key);
    }

    [Fact]
    public async Task BulkChangesOnNestedCollectionSharedAcrossWornAndUnwornVariantsDeliverOnlyToStampedHost()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<SharedNestedVariantItemsView, UIHostRuntimeScenarioController>("/crowded-shared-variant")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-shared-variant", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestVariantItem parent = new("row-a", "a");
        parent.AItems.AddRange([.. Enumerable.Range(0, 600).Select(static i => new UITestItem($"nested-{i}", $"Nested {i}"))]);
        controller.VariantItems.Add(parent);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        foreach (UITestItem nested in parent.AItems)
            nested.Title += " changed";

        for (var i = 0; i < 100; i++)
            parent.AItems.RemoveAt(0);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        UIComponentId wornHostId = resolution.CompiledView.Graph.GetRequiredComponentId("variant-a-host");
        UIComponentId unwornHostId = resolution.CompiledView.Graph.GetRequiredComponentId("variant-b-host");

        Assert.DoesNotContain(sent.Updates.OfType<ServerCollectionChangeUIUpdate>(), u => u.Component.Id.Equals(unwornHostId));
        ServerCollectionChangeUIUpdate[] wornUpdates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(u => u.Component.Id.Equals(wornHostId))];
        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], wornUpdates.Select(static u => u.Action));
        Assert.Equal(500, wornUpdates[1].Items.Length);
    }

    [Fact]
    public async Task RootScopedInnerHostInsideOuterTemplateSuppressesChildValueUpdatesWhenWhole()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<RootScopedInnerHostView, UIHostRuntimeScenarioController>("/crowded-root-inner")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-root-inner", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.VariantItems.Add(new UITestVariantItem("outer-1", "Outer 1"));
        controller.SwappableItems.AddRange([new UITestItem("shared-1", "One"), new UITestItem("shared-2", "Two")]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestItem fresh = new("shared-1", "Initial");
        controller.SwappableItems = [fresh];
        fresh.Title = "Final";

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        UIComponentId innerHostId = resolution.CompiledView.Graph.GetRequiredComponentId("root-inner-host");

        ServerCollectionChangeUIUpdate[] listUpdates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(u => u.Component.Id.Equals(innerHostId))];
        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], listUpdates.Select(static u => u.Action));
        Assert.Empty(sent.Updates.OfType<ServerValueUIUpdate>());
    }

    [Fact]
    public async Task UnboundRowReplacesCoalescePerRowKeyDuringBulkCompactionInsteadOfFalselyCrowding()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            configureApplication: static app => _ = app.Route<UnboundSortedItemsView, UIHostRuntimeScenarioController>("/crowded-unbound-sort")
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/crowded-unbound-sort", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.AddRange([.. Enumerable.Range(0, 200).Select(static i => new UITestItem($"r-{i}", $"Title {i}") { Detail = $"Detail {i}", UnboundNote = $"Note {i}" })]);
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // 190 rows * 3 unbound sort-rule properties + 1 Remove = 571 changes (> 512), but only 190 distinct row Replaces (<= 512).
        for (var i = 0; i < 190; i++)
        {
            UITestItem row = controller.Items[i];
            row.Title = $"Title {i} v2";
            row.Detail = $"Detail {i} v2";
            row.UnboundNote = $"Note {i} v2";
        }

        controller.Items.RemoveAt(199);

        ServerChangeSet sent = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate[] updates = [.. sent.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.DoesNotContain(updates, static u => u.Action == CollectionUpdateAction.Reset);
        Assert.Contains(updates, static u => u.Action == CollectionUpdateAction.Remove);
        Assert.Equal(190, updates.Count(static u => u.Action == CollectionUpdateAction.Replace));
    }

    private sealed class DualFieldItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.dual-fields";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().BindTitle(nameof(UIHostRuntimeScenarioController.Title)))
                .AddChild(new ItemsViewComponent()
                    .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                    .SetTemplate(new StackPanelComponent()
                        .AddChild(new TextComponent().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                        .AddChild(new TextComponent().BindTitle(nameof(UITestItem.Detail), UIBindingScope.Relative))
                    )
                );
    }

    private sealed class OneWayToSourceItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.oneway-source";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ItemsViewComponent()
                    .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                    .SetTemplate(new StackPanelComponent()
                        .AddChild(new TextComponent().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                        .AddChild(new TextInputComponent().BindValue(nameof(UITestItem.Detail), UIBindingScope.Relative, UIBindingMode.OneWayToSource))
                    )
                );
    }

    private sealed class TwoHostsItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.two-hosts";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ItemsViewComponent("summary-host")
                    .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                    .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                )
                .AddChild(new ItemsViewComponent("detail-host")
                    .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                    .SetTemplate(new StackPanelComponent()
                        .AddChild(new TextComponent().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                        .AddChild(new TextComponent().BindTitle(nameof(UITestItem.Detail), UIBindingScope.Relative))
                    )
                );
    }

    private sealed class PinnedFirstRowItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.pinned-first";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ItemsViewComponent()
                    .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                    .SetTemplate(new ContainerComponent()
                        .AddChild(new TextComponent("pinned-first").BindTitle("AItems[\"nested-0\"].Title", UIBindingScope.Relative))
                        .AddChild(new ItemsViewComponent("nested-host")
                            .BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative)
                            .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                        )
                    )
                );
    }

    private sealed class SharedNestedVariantItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.shared-variant";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ItemsViewComponent()
                    .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                    .SetTemplateKeyProperty(nameof(UITestVariantItem.Title))
                    .SetFallbackTemplateKey("a")
                    .AddTemplateVariant("a", new ItemsViewComponent("variant-a-host")
                        .BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative)
                        .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                    )
                    .AddTemplateVariant("b", new ItemsViewComponent("variant-b-host")
                        .BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative)
                        .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                    )
                );
    }

    private sealed class RootScopedInnerHostView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.root-inner";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new ItemsViewComponent("outer-host")
                    .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                    .SetTemplate(new ItemsViewComponent("root-inner-host")
                        .BindItems(nameof(UIHostRuntimeScenarioController.SwappableItems), UIBindingScope.Root)
                        .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                    )
                );
    }

    private sealed class UnboundSortedItemsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.crowded.unbound-sort";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextInputComponent("search-input"))
                .AddChild(new ItemsViewComponent("sorted-host")
                    .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                    .FilterBy("search-input", IInputComponent.ValueProperty, nameof(UITestItem.Title))
                    .FilterBy("search-input", IInputComponent.ValueProperty, nameof(UITestItem.Detail))
                    .FilterBy("search-input", IInputComponent.ValueProperty, nameof(UITestItem.UnboundNote))
                    .SetTemplate(new DefaultTextTemplate().SetTitle("Static"))
                );
    }
}
