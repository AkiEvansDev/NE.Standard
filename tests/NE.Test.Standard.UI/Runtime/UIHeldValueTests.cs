using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A tab that writes a value is not sent that value back; every other binding of the property, and every other tab, still is.
/// </summary>
public sealed partial class UIHeldValueTests
{
    [Fact]
    public async Task WriterIsNotSentItsOwnValueBack()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] values = [.. flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>()];

        Assert.DoesNotContain(values, update => IsAddress(update, input.Address));
        Assert.Contains(values, update => update.Address.Property == TextComponent.TitleProperty && Equals(update.Value, "FromClient"));
    }

    [Fact]
    public async Task LaterValueFromTheControllerReachesTheWriter()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        controller.Title = "FromServer";

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Contains(flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address) && Equals(update.Value, "FromServer"));
    }

    [Fact]
    public async Task TheFlushSendsTheValueToEveryTabButTheWriter()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate echo = Assert.Single(flushed.Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address));

        Assert.Equal(resolution.Handle.Instance.Id, echo.ExceptInstanceId);
        Assert.DoesNotContain(flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address));
    }

    [Fact]
    public async Task OtherInstancesReceiveTheWholeChangeSet()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UITestUpdateSink sink = new();
        UIPropertyAddress address = new(new UIComponentId(1), "Value");
        ServerChangeSet changes = new()
        {
            Updates =
            [
                new ServerValueUIUpdate { Address = address, Value = "held", ExceptInstanceId = "writer" },
                new ServerValueUIUpdate { Address = new(new UIComponentId(2), "Title"), Value = "held" }
            ]
        };

        await UIChangeDelivery.SendAsync(sink, resolution.Runtime!, resolution.Handle, ["writer", "reader-1", "reader-2"], changes, Timeout.InfiniteTimeSpan, TestContext.Current.CancellationToken);

        (IReadOnlyCollection<string> writerIds, ServerChangeSet writerChanges) = Assert.Single(sink.Deliveries, sent => sent.InstanceIds.Contains("writer"));
        (IReadOnlyCollection<string> readerIds, ServerChangeSet readerChanges) = Assert.Single(sink.Deliveries, sent => sent.InstanceIds.Contains("reader-1"));

        Assert.Equal(["writer"], writerIds);
        _ = Assert.Single(writerChanges.Updates);
        Assert.Equal(["reader-1", "reader-2"], readerIds);
        Assert.Same(changes, readerChanges);
    }

    [Fact]
    public void ChangeSetWithNothingWithheldIsTheSameInstance()
    {
        ServerChangeSet changes = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = "x" }] };

        Assert.Same(changes, changes.For("any"));
        Assert.False(changes.HasExceptions);
    }

    private static readonly object?[] WireRolePair = ["db", "api"];
    private static readonly string[] TypedRolePair = ["db", "api"];
    private static readonly object?[] WireChosenKeys = ["a", "b"];

    [Fact]
    public async Task SequenceAndItemsQueryWritesAreNotEchoedBackToTheWriter()
    {
        UIItemsQuery firstQuery = new(
            [new UIItemFilterTerm("Role", UIComparisonOperator.In, WireRolePair)],
            [new UIItemSortTerm("Price", UIItemsSortDirection.Ascending)],
            "standard"
        );
        UIItemsQuery secondQuery = new(
            [new UIItemFilterTerm("Role", UIComparisonOperator.In, TypedRolePair)],
            [new UIItemSortTerm("Price", UIItemsSortDirection.Ascending)],
            " standard "
        );

        Assert.Equal(firstQuery, secondQuery);
        Assert.Equal(firstQuery.GetHashCode(), secondQuery.GetHashCode());

        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.Route<HeldSequenceView, HeldSequenceController>("/held-sequences"));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/held-sequences", "tab-seq");
        UIComponentId itemsId = resolution.CompiledView.Graph.GetRequiredComponentId("held-items");
        UIPropertyAddress selectedAddress = new(itemsId, ISelectableItemsComponent.SelectedKeysProperty);
        UIPropertyAddress queryAddress = new(itemsId, IItemsComponent.QueryProperty);

        Dictionary<string, object?> wireQuery = new()
        {
            ["filters"] = new object?[]
            {
                new Dictionary<string, object?>
                {
                    ["itemProperty"] = nameof(UITestItem.Title),
                    ["operator"] = nameof(UIComparisonOperator.LikeIgnoreCase),
                    ["value"] = "Alpha"
                }
            },
            ["sorts"] = new object?[]
            {
                new Dictionary<string, object?>
                {
                    ["itemProperty"] = nameof(UITestItem.Title),
                    ["direction"] = "Ascending"
                }
            }
        };

        _ = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate { Address = selectedAddress, Value = WireChosenKeys },
                    new ClientValueUIUpdate { Address = queryAddress, Value = wireQuery }
                ]
            },
            TestContext.Current.CancellationToken
        );

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] writerValues = [.. flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>()];

        Assert.Contains(flushed.Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, selectedAddress) && update.ExceptInstanceId == resolution.Handle.Instance.Id);
        Assert.Contains(flushed.Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, queryAddress) && update.ExceptInstanceId == resolution.Handle.Instance.Id);
        Assert.DoesNotContain(writerValues, update => IsAddress(update, selectedAddress));
        Assert.DoesNotContain(writerValues, update => IsAddress(update, queryAddress));
    }

    private static bool IsAddress(ServerValueUIUpdate update, UIPropertyAddress address)
        => update.Address.Component.Id.Equals(address.Component.Id) && update.Address.Property.Equals(address.Property);

    private static ClientChangeSet ChangeSet(UIPropertyAddress address, object? value)
        => new() { Updates = [new ClientValueUIUpdate { Address = address, Value = value }] };

    private sealed class HeldSequenceView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.held-sequences";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextInputComponent("held-filter").BindValue(nameof(HeldSequenceController.Filter)))
                .AddChild(new ItemsViewComponent("held-items")
                    .BindItems(nameof(HeldSequenceController.Items))
                    .SetSelectionMode(UISelectionMode.Many)
                    .BindSelectedKeys(nameof(HeldSequenceController.Tags), mode: UIBindingMode.TwoWay)
                    .Bind(IItemsComponent.QueryProperty, nameof(HeldSequenceController.Query), mode: UIBindingMode.TwoWay)
                    .FilterBy("held-filter", IInputComponent.ValueProperty, nameof(UITestItem.Title))
                    .SortBy(nameof(UITestItem.Title))
                    .SetTemplate(new TextComponent().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                );
    }

    internal sealed partial class HeldSequenceController : UIControllerBase
    {
        [RecursiveMember(false)]
        public NE.Standard.UI.Abstractions.Recursive.RecursiveCollection<UITestItem> Items { get; } = [new UITestItem("a", "Alpha"), new UITestItem("b", "Beta")];

        [RecursiveMember]
        public partial string Filter { get; set; } = "";

        [RecursiveMember]
        public partial string[] Tags { get; set; } = [];

        [RecursiveMember]
        public partial UIItemsQuery Query { get; set; } = UIItemsQuery.Empty;
    }
}
