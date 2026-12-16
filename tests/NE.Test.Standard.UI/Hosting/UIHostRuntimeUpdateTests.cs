using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeUpdateTests
{
    [Fact]
    public async Task RuntimeShouldReturnRootValueFanOutOnFlush()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Title = "Changed";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        AssertRootTitleFanOut(changes, "Changed");
        _ = Assert.Single(testHost.Updates.Changes);
        Assert.Empty(testHost.Updates.CommandResults);
    }

    [Fact]
    public async Task RuntimeShouldReturnCollectionInsertWithItem()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem item = new("item-1", "Item 1");

        controller.Items.Add(item);

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Insert, update.Action);
        Assert.Equal(0, update.Items.Single().Index);
        Assert.Equal("item-1", update.Items.Single().Key);
        Assert.Same(item, update.Items.Single().Item);
        Assert.Empty(update.Component.DynamicParameters);
    }

    [Fact]
    public async Task RuntimeShouldReturnCollectionRemoveWithOldKey()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem item = new("item-1", "Item 1");

        controller.Items.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.True(controller.Items.Remove(item));

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Remove, update.Action);
        Assert.Equal(0, update.Items.Single().Index);
        Assert.Equal("item-1", update.Items.Single().Key);
        Assert.Null(update.Items.Single().Item);
        Assert.Empty(update.Component.DynamicParameters);
    }

    [Fact]
    public async Task RuntimeShouldReturnCollectionReplaceWhenCollectionItemIsReplaced()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("old", "Old"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestItem replacement = new("new", "New");

        controller.Items[0] = replacement;

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate collection = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Replace, collection.Action);
        Assert.Equal("old", collection.Items.Single().OldKey);
        Assert.Equal("new", collection.Items.Single().Key);
        Assert.Same(replacement, collection.Items.Single().Item);
    }

    /// <summary>Assigning a new instance is a <c>Set</c>, not a <c>Reset</c>: nothing inside the old collection was touched.</summary>
    [Fact]
    public async Task RuntimeShouldResetAndReinsertWhenCollectionInstanceIsSwapped()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-swappable-items", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.SwappableItems.Add(new UITestItem("old", "Old"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UITestItem replacement = new("new", "New");

        controller.SwappableItems = [replacement];

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate[] updates = [.. changes.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        Assert.Equal(CollectionUpdateAction.Reset, updates[0].Action);
        Assert.Empty(updates[0].Items);

        Assert.Equal(CollectionUpdateAction.Insert, updates[1].Action);
        Assert.Equal("new", updates[1].Items.Single().Key);
        Assert.Same(replacement, updates[1].Items.Single().Item);
    }

    /// <summary>An emptied collection still resets, so the host does not keep the items it had.</summary>
    [Fact]
    public async Task RuntimeShouldResetWhenCollectionInstanceIsSwappedForAnEmptyOne()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-swappable-items", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.SwappableItems.Add(new UITestItem("old", "Old"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.SwappableItems = [];

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Reset, update.Action);
        Assert.Empty(update.Items);
    }

    [Fact]
    public async Task RuntimeShouldReturnCollectionReplaceWhenItemTemplateKeyPropertyChanges()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-template-key-items", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem item = new("item-1", "a");

        controller.Items.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        item.Title = "b";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Replace, update.Action);
        Assert.Equal(0, update.Items.Single().Index);
        Assert.Equal("item-1", update.Items.Single().Key);
        Assert.Equal("item-1", update.Items.Single().OldKey);
        Assert.Same(item, update.Items.Single().Item);
    }

    [Fact]
    public async Task RuntimeShouldNotReturnCollectionReplaceWhenChangedItemPropertyIsNotTemplateKey()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem item = new("item-1", "Item 1");

        controller.Items.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        item.Title = "Changed";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(changes.Updates, update => update is ServerCollectionChangeUIUpdate);
        _ = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());
    }

    /// <summary>A row's title pushed from an item marked content says so, as the first paint did; an ordinary row's does not.</summary>
    [Fact]
    public async Task AnItemValueUpdateShouldCarryTheItemsContentMark()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        UITestItem name = new("utf-8", "UTF-8") { IsContent = true };
        UITestItem word = new("plain", "Plain text");

        controller.Items.Add(name);
        controller.Items.Add(word);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        name.Title = "UTF-16";
        word.Title = "Rich text";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] updates = [.. changes.Updates.OfType<ServerValueUIUpdate>()];

        Assert.True(Assert.Single(updates, static update => Equals(update.Value, "UTF-16")).Content);
        Assert.False(Assert.Single(updates, static update => Equals(update.Value, "Rich text")).Content);
    }

    [Fact]
    public async Task ANestedItemUnderAContentRowShouldNotCarryTheContentMark()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-variant-collection-items", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        // The row's words are content; the entry nested in it is an ordinary item, asked on its own as the first paint asks it.
        UITestVariantItem row = new("row-1", "a") { IsContent = true };
        UITestItem entry = new("entry", "Plain text");
        UITestItem name = new("name", "UTF-8") { IsContent = true };

        row.AItems.Add(entry);
        row.AItems.Add(name);
        controller.VariantItems.Add(row);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        entry.Title = "Rich text";
        name.Title = "UTF-16";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] updates = [.. changes.Updates.OfType<ServerValueUIUpdate>()];

        Assert.False(Assert.Single(updates, static update => Equals(update.Value, "Rich text")).Content);
        Assert.True(Assert.Single(updates, static update => Equals(update.Value, "UTF-16")).Content);
    }

    [Fact]
    public async Task RuntimeShouldCompactItemValueUpdateWhenCollectionItemIsReplaced()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("old", "Old"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items[0].Title = "ChangedBeforeReplace";

        UITestItem replacement = new("new", "New");

        controller.Items[0] = replacement;

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        _ = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.DoesNotContain(
            changes.Updates.OfType<ServerValueUIUpdate>(),
            update => ContainsDynamicParameter(update.Address.Component.DynamicParameters, "old") || ContainsDynamicParameter(update.Address.Component.DynamicParameters, 0)
        );
    }

    [Fact]
    public async Task RuntimeShouldResetAndReinsertWhenCollectionIsCleared()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("item-1", "Item 1"));
        controller.Items.Add(new UITestItem("item-2", "Item 2"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Items.Clear();
        controller.Items.Add(new UITestItem("item-3", "Item 3"));

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // A cleared collection resets and re-inserts; value updates for an item that is gone must not travel.
        Assert.Contains(changes.Updates.OfType<ServerCollectionChangeUIUpdate>(), update => update.Action == CollectionUpdateAction.Reset);
        Assert.Contains(changes.Updates.OfType<ServerCollectionChangeUIUpdate>(), update => update.Action == CollectionUpdateAction.Insert);
        Assert.DoesNotContain(changes.Updates.OfType<ServerValueUIUpdate>(), update => ContainsDynamicParameter(update.Address.Component.DynamicParameters, "item-3"));
    }

    [Fact]
    public async Task RuntimeShouldKeepRootValueUpdateWhenCollectionIsCleared()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("item-1", "Item 1"));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        controller.Title = "RootChanged";
        controller.Items.Clear();

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        AssertRootTitleFanOut(changes, "RootChanged");
    }

    [Fact]
    public async Task RuntimeShouldBuildInitialRootValueFanOutFromBindingIds()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        Assert.NotNull(resolution.Runtime);

        controller.Title = "InitialChanged";

        UIBindingId[] bindingIds =
        [
            .. resolution.Runtime.View.Bindings.All
                .Where(binding =>
                    binding.Kind == CompiledUIBindingKind.ComponentProperty &&
                    resolution.Runtime.View.Sources.GetRequired(binding.SourceId).Kind == CompiledUIBindingSourceKind.Controller &&
                    resolution.Runtime.View.Templates.GetRequired(binding.TemplateId).Template == nameof(UIHostRuntimeScenarioController.Title))
                .Select(binding => binding.Id)
        ];

        ServerChangeSet changes = await resolution.Runtime.BuildInitialChangeSetAsync(bindingIds, TestContext.Current.CancellationToken);

        AssertRootTitleFanOut(changes, "InitialChanged");
    }

    [Fact]
    public async Task RuntimeShouldBuildNoCollectionChangesFromDynamicItemBindingId()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        Assert.NotNull(resolution.Runtime);

        UITestItem item = new("item-1", "Item 1");
        controller.Items.Add(item);

        CompiledUIBinding itemBinding = resolution.Runtime.View.Bindings.All.First(binding =>
            binding.Kind == CompiledUIBindingKind.ComponentProperty &&
            binding.Parameters.Any(parameter => parameter.Kind == CompiledUIBindingParameterKind.Dynamic) &&
            resolution.Runtime.View.Sources.GetRequired(binding.SourceId).Kind == CompiledUIBindingSourceKind.Controller &&
            resolution.Runtime.View.Templates.GetRequired(binding.TemplateId).Template == $"{nameof(UIHostRuntimeScenarioController.Items)}[].{nameof(UITestItem.Title)}");

        ServerChangeSet changes = await resolution.Runtime.BuildInitialChangeSetAsync(
            [itemBinding.Id],
            TestContext.Current.CancellationToken
        );

        // The initial change set carries values only; the attach fetches collection items separately.
        Assert.Empty(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        ServerChangeSet pendingChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate pendingCollectionUpdate = Assert.Single(pendingChanges.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Insert, pendingCollectionUpdate.Action);
        Assert.Same(item, pendingCollectionUpdate.Items.Single().Item);
    }

    [Fact]
    public async Task RuntimeShouldDeduplicateInitialBindingPaths()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        Assert.NotNull(resolution.Runtime);

        controller.Title = "InitialChanged";

        UIBindingId titleBindingId = GetRootTitleBindingId(resolution);

        ServerChangeSet changes = await resolution.Runtime.BuildInitialChangeSetAsync(
            [titleBindingId, titleBindingId],
            TestContext.Current.CancellationToken
        );

        AssertRootTitleFanOut(changes, "InitialChanged");
    }

    [Fact]
    public async Task RuntimeShouldPreservePendingFullResyncWhenBuildingInitialChangeSet()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        Assert.NotNull(resolution.Runtime);

        resolution.Runtime.RequestFullResync();
        controller.Title = "InitialChanged";

        UIBindingId titleBindingId = GetRootTitleBindingId(resolution);

        ServerChangeSet initialChanges = await resolution.Runtime.BuildInitialChangeSetAsync(
            [titleBindingId],
            TestContext.Current.CancellationToken
        );

        AssertRootTitleFanOut(initialChanges, "InitialChanged");

        ServerChangeSet pendingChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        _ = Assert.Single(pendingChanges.Updates.OfType<ServerFullResyncUIUpdate>());
    }

    [Fact]
    public async Task RuntimeShouldSkipInitialOneWayToSourceBindingIds()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            services => _ = services.AddTransient(_ => new UIHostRuntimeScenarioController()),
            application => _ = application.Route<UITestInitialOneWayToSourceView, UIHostRuntimeScenarioController>("/initial-one-way-to-source")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/initial-one-way-to-source", "tab-1");

        Assert.NotNull(resolution.Runtime);

        ServerChangeSet changes = await resolution.Runtime.BuildInitialChangeSetAsync(
            GetAllBindingIds(resolution),
            TestContext.Current.CancellationToken
        );

        Assert.Empty(changes.Updates);
    }

    [Fact]
    public async Task InitialChangeSetShouldCarryTheComponentsOwnValueForANullBinding()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            services => _ = services.AddTransient(_ => new UIHostRuntimeScenarioController()),
            application => _ = application.Route<UITestBoundDefaultView, UIHostRuntimeScenarioController>("/bound-default")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/bound-default", "tab-1");

        Assert.NotNull(resolution.Runtime);

        ServerChangeSet changes = await resolution.Runtime.BuildInitialChangeSetAsync(
            GetAllBindingIds(resolution),
            TestContext.Current.CancellationToken
        );

        ServerValueUIUpdate[] updates = [.. changes.Updates.OfType<ServerValueUIUpdate>()];

        Assert.Equal("Authored", Assert.Single(updates, update => update.Address.Property == TextComponent.TitleProperty).Value);
        Assert.Equal(UITextAlignment.Start, Assert.Single(updates, update => update.Address.Property == TextComponent.TextAlignmentProperty).Value);
    }

    [Fact]
    public async Task RuntimeShouldReturnOnlyFullResyncWhenRequested()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        Assert.NotNull(resolution.Runtime);

        resolution.Runtime.RequestFullResync();

        controller.Title = "Changed";
        controller.Items.Add(new UITestItem("item-1", "Item 1"));

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerUIUpdate update = Assert.Single(changes.Updates);

        _ = Assert.IsType<ServerFullResyncUIUpdate>(update);
    }

    [Fact]
    public async Task RuntimeShouldResolveResolvableValueBeforeReturningValueUpdate()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.RuntimeItemsView = new UIItemsView(
            filters:
            [
                new UIItemsFilter(
                    new UIPropertyReference("runtime-search-input", IInputComponent.ValueProperty),
                    nameof(UITestItem.Title),
                    UIComparisonOperator.Like
                )
            ],
            sorts:
            [
                new UIItemsSort(
                    new UIPropertyReference("runtime-sort-toggle", IVisualComponent.VisibilityProperty),
                    nameof(UITestItem.Title),
                    UIItemsSortDirection.Descending,
                    UIComparisonOperator.Equal,
                    true
                )
            ]
        );

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate update = Assert.Single(
            changes.Updates.OfType<ServerValueUIUpdate>(),
            update => update.Address.Property == IItemsComponent.ItemsViewProperty
        );

        CompiledUIItemsView itemsView = Assert.IsType<CompiledUIItemsView>(update.Value);

        CompiledUIItemsFilter filter = Assert.Single(itemsView.Filters);

        Assert.Equal(nameof(UITestItem.Title), filter.ItemProperty);
        Assert.Equal(UIComparisonOperator.Like, filter.Operator);
        Assert.Equal(IInputComponent.ValueProperty, filter.Source.Source!.Value.Property);
        Assert.False(filter.Source.Source.Value.Component.Id.IsEmpty);
        Assert.Empty(filter.Source.Source.Value.Component.DynamicParameters);

        CompiledUIItemsSort sort = Assert.Single(itemsView.Sorts);

        Assert.Equal(nameof(UITestItem.Title), sort.ItemProperty);
        Assert.Equal(UIItemsSortDirection.Descending, sort.Direction);
        Assert.Equal(IVisualComponent.VisibilityProperty, sort.Source.Source!.Value.Property);
        Assert.False(sort.Source.Source.Value.Component.Id.IsEmpty);
        Assert.Empty(sort.Source.Source.Value.Component.DynamicParameters);
    }

    [Fact]
    public async Task RuntimeShouldPreserveDynamicParametersWhenResolvingResolvableValue()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.RuntimeItemsView = new UIItemsView(
            filters:
            [
                new UIItemsFilter(
                    new UIPropertyReference(
                        "runtime-search-input",
                        IInputComponent.ValueProperty,
                        ["item-1"]
                    ),
                    nameof(UITestItem.Title)
                )
            ],
            sorts:
            [
                new UIItemsSort(
                    new UIPropertyReference(
                        "runtime-sort-toggle",
                        IVisualComponent.VisibilityProperty,
                        [0]
                    ),
                    nameof(UITestItem.Title)
                )
            ]
        );

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate update = Assert.Single(
            changes.Updates.OfType<ServerValueUIUpdate>(),
            update => update.Address.Property == IItemsComponent.ItemsViewProperty
        );

        CompiledUIItemsView itemsView = Assert.IsType<CompiledUIItemsView>(update.Value);

        CompiledUIItemsFilter filter = Assert.Single(itemsView.Filters);
        Assert.Equal(["item-1"], filter.Source.Source!.Value.Component.DynamicParameters);

        CompiledUIItemsSort sort = Assert.Single(itemsView.Sorts);
        Assert.Equal([0], sort.Source.Source!.Value.Component.DynamicParameters);
    }

    [Fact]
    public async Task RuntimeShouldResolveCustomResolvableValueBeforeReturningValueUpdate()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.RuntimeResolvableValue = new CustomResolvableValue("ResolvedCustomValue");

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate update = Assert.Single(
            changes.Updates.OfType<ServerValueUIUpdate>(),
            update => update.Address.Property == IInputComponent.ValueProperty
        );

        Assert.Equal("ResolvedCustomValue", update.Value);
    }

    /// <summary>A value whose reference fails to resolve is dropped, not sent raw; in Development the page's console is told why.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RuntimeShouldDropAValueWhoseResolutionFails(bool development)
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => services.AddSingleton(new UIPlatformDefaults { ReportsToPage = development }));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ThrowingResolvableValue value = new();

        controller.RuntimeResolvableValue = value;

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(changes.Updates.OfType<ServerValueUIUpdate>(), update => update.Value is IUIResolvableValue);

        // Queued as the value was dropped, and sent on its own: the flush, with nothing left to send, waited for nothing.
        if (development)
            _ = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(development ? 1 : 0, testHost.Updates.CommandResults.Count(static sent => sent.Result.Command.Effects.Any(static effect => effect is DevelopmentReportEffect)));
    }

    private static UIBindingId GetRootTitleBindingId(RuntimeResolution resolution)
    {
        Assert.NotNull(resolution.Runtime);

        return resolution.Runtime.View.Bindings.All.First(binding =>
            binding.Kind == CompiledUIBindingKind.ComponentProperty &&
            resolution.Runtime.View.Sources.GetRequired(binding.SourceId).Kind == CompiledUIBindingSourceKind.Controller &&
            resolution.Runtime.View.Templates.GetRequired(binding.TemplateId).Template == nameof(UIHostRuntimeScenarioController.Title)
        ).Id;
    }

    private static UIBindingId[] GetAllBindingIds(RuntimeResolution resolution)
    {
        Assert.NotNull(resolution.Runtime);

        return [.. resolution.Runtime.View.Bindings.All.Select(binding => binding.Id)];
    }

    private static void AssertRootTitleFanOut(ServerChangeSet changes, object? value)
    {
        ServerValueUIUpdate[] updates = [.. changes.Updates.OfType<ServerValueUIUpdate>()];

        Assert.Equal(2, updates.Length);
        Assert.All(updates, update => Assert.Equal(value, update.Value));

        Assert.Contains(updates, update => update.Address.Property == TextComponent.TitleProperty);
        Assert.Contains(updates, update => update.Address.Property == IInputComponent.ValueProperty);
    }

    private static bool ContainsDynamicParameter(object?[] dynamicParameters, object expected)
    {
        for (var i = 0; i < dynamicParameters.Length; i++)
        {
            if (Equals(dynamicParameters[i], expected))
                return true;
        }

        return false;
    }
}
