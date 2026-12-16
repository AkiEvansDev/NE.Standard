using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A component that takes its items as values — a chart, a canvas of nodes — draws no rows and has nothing inside an item template
/// for a value to reach, so a change to any property of an item has to arrive as a replace of that item.
/// </summary>
public sealed class UIHostRuntimeItemValuesTests
{
    private const string ValuesRoute = "/runtime-item-values";
    private const string SwappableValuesRoute = "/runtime-swappable-item-values";
    private const string InputValuesRoute = "/runtime-input-item-values";

    [Fact]
    public async Task RuntimeShouldReturnCollectionReplaceWhenAValuesComponentsItemChanges()
    {
        using UITestHost testHost = CreateHost<UITestItemValuesView>(ValuesRoute);
        (RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(testHost, ValuesRoute);

        UITestItem item = new("item-1", "a");

        controller.Items.Add(item);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        item.Title = "b";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Replace, update.Action);
        Assert.Equal(0, update.Items.Single().Index);
        Assert.Equal("item-1", update.Items.Single().Key);
        Assert.Same(item, update.Items.Single().Item);
    }

    /// <summary>
    /// The replace carries where the item stands now, after a row inserted ahead of it and a move, read off the collection's own index
    /// of items rather than a scan of it.
    /// </summary>
    [Fact]
    public async Task AValuesComponentsReplaceReadsTheItemsPlaceOffTheCollectionsIndex()
    {
        using UITestHost testHost = CreateHost<UITestSwappableItemValuesView>(SwappableValuesRoute);
        (RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(testHost, SwappableValuesRoute);
        UITestScanCountingCollection items = [];
        UITestItem third = new("item-3", "c");

        controller.SwappableItems = items;
        items.AddRange([new UITestItem("item-1", "a"), new UITestItem("item-2", "b"), third]);
        items.Insert(0, new UITestItem("item-0", "z"));
        items.Move(3, 1);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        var scans = items.Scans;

        third.Title = "d";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionItemChange replaced = Assert.Single(Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>()).Items);

        Assert.Equal("item-3", replaced.Key);
        Assert.Equal(1, replaced.Index);
        Assert.Equal(scans, items.Scans);
    }

    // A canvas whose value is its own document is an input, not an items component, and takes its nodes as values all the same:
    // the collection is compiled by the property's name, so it needs no template, no view and no query to be bound.
    [Fact]
    public async Task RuntimeShouldReturnCollectionReplaceWhenAnInputTakesItemValues()
    {
        using UITestHost testHost = CreateHost<UITestInputItemValuesView>(InputValuesRoute);
        (RuntimeResolution resolution, UIHostRuntimeScenarioController controller) = await AttachAsync(testHost, InputValuesRoute);

        UITestItem item = new("item-1", "a");

        controller.Items.Add(item);

        ServerChangeSet inserted = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(CollectionUpdateAction.Insert, Assert.Single(inserted.Updates.OfType<ServerCollectionChangeUIUpdate>()).Action);

        item.Title = "b";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerCollectionChangeUIUpdate update = Assert.Single(changes.Updates.OfType<ServerCollectionChangeUIUpdate>());

        Assert.Equal(CollectionUpdateAction.Replace, update.Action);
        Assert.Equal("item-1", update.Items.Single().Key);
    }

    /// <summary>A host serving <typeparamref name="TView"/> at <paramref name="route"/> under the scenario controller.</summary>
    private static UITestHost CreateHost<TView>(string route)
        where TView : IUIView, IUIViewDefinition
        => UITestHostFactory.CreateRuntimeTestHost(application => _ = application.Route<TView, UIHostRuntimeScenarioController>(route));

    private static async Task<(RuntimeResolution Resolution, UIHostRuntimeScenarioController Controller)> AttachAsync(UITestHost testHost, string route)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, route, "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller));
    }
}

/// <summary>A collection that counts its scans through the untyped enumerator, which a lookup of an item's place by a scan takes.</summary>
internal sealed class UITestScanCountingCollection : RecursiveCollection<UITestItem>, IEnumerable
{
    public int Scans { get; private set; }

    IEnumerator IEnumerable.GetEnumerator()
    {
        Scans++;
        return GetEnumerator();
    }
}

/// <summary>A component that takes its bound collection as values, standing in for a chart.</summary>
internal abstract partial class UITestValuesComponent<T>(string? id = null) : ItemsComponentBase<T, IBindableItem>(id), IItemValuesComponent
    where T : UITestValuesComponent<T>, IUIComponentDefinition
{
    /// <inheritdoc/>
    [UIComponentProperty(Contract = typeof(IItemValuesComponent), IsBindable = false, GenerateSetter = false, DefaultValue = false)]
    public bool TakesItemValues => true;
}

internal sealed class UITestValuesComponent(string? id = null) : UITestValuesComponent<UITestValuesComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.items.values";
}

/// <summary>An input that takes a bound collection as values beside its own value, standing in for a graph canvas.</summary>
internal abstract partial class UITestInputValuesComponent<T>(string? id = null) : InputComponentBase<T, string?>(id), IBindableItemsComponent, IItemValuesComponent
    where T : UITestInputValuesComponent<T>, IUIComponentDefinition
{
    private readonly List<IBindableItem> _items = [];

    [UIComponentProperty(Contract = typeof(IItemsComponent), DefaultValue = null, GenerateSetter = false)]
    public IReadOnlyList<IBindableItem>? Items => _items;

    IReadOnlyList<object?> IBindableItemsComponent.Items => _items;

    /// <inheritdoc/>
    [UIComponentProperty(Contract = typeof(IItemValuesComponent), IsBindable = false, GenerateSetter = false, DefaultValue = false)]
    public bool TakesItemValues => true;
}

internal sealed class UITestInputValuesComponent(string? id = null) : UITestInputValuesComponent<UITestInputValuesComponent>(id), IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.input.values";
}

internal sealed class UITestInputItemValuesView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.input-item-values";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new UITestInputValuesComponent("values")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
            );
}

internal sealed class UITestItemValuesView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-values";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new UITestValuesComponent("values")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
            );
}

/// <summary>The values component bound to the collection a test can swap for one of its own.</summary>
internal sealed class UITestSwappableItemValuesView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.swappable-item-values";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new UITestValuesComponent("values")
                .BindItems(nameof(UIHostRuntimeScenarioController.SwappableItems))
            );
}
