using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A two-way binding inside an item template, whose write is addressed by that item's key.</summary>
public sealed class UIHostItemValueTests
{
    [Fact]
    public async Task ItemValueUpdateShouldWriteToTheAddressedItem()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-value", "tab-1");

        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        controller.Items.Add(new UITestItem
        {
            Id = "item-2",
            Title = "Second"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIBinding binding = Assert.Single(
            resolution.CompiledView.Bindings.All,
            candidate => candidate.Kind == CompiledUIBindingKind.ComponentProperty &&
                candidate.Address.Property == IInputComponent.ValueProperty &&
                candidate.Mode == UIBindingMode.TwoWay
        );

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(binding.Address.Component.Id, binding.Address.Property, ["item-2"]),
                        Value = "Renamed"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("First", controller.Items[0].Title);
        Assert.Equal("Renamed", controller.Items[1].Title);
        Assert.NotNull(changes);
    }

    /// <summary>A row's field bound in the default scope writes the one controller value, sent with the row it stands in.</summary>
    [Fact]
    public async Task RootBoundFieldInARowShouldWriteTheControllerValue()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-row-shared-value", "tab-1");

        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Items.Add(new UITestItem { Id = "item-1", Title = "First" });
        controller.Items.Add(new UITestItem { Id = "item-2", Title = "Second" });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIBinding binding = Assert.Single(
            resolution.CompiledView.Bindings.All,
            candidate => candidate.Kind == CompiledUIBindingKind.ComponentProperty && candidate.Address.Property == IInputComponent.ValueProperty
        );

        Assert.Equal(UIBindingMode.TwoWay, binding.Mode);

        _ = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(binding.Address.Component.Id, binding.Address.Property, ["item-2"]),
                        Value = "Shared"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Shared", controller.Title);
        Assert.Equal("Second", controller.Items[1].Title);

        // Every row's field reads the one value, so the writer's other rows hear it too: it is not held back as a field's own echo is.
        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Contains(flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => update.Address.Component.Id == binding.Address.Component.Id && Equals(update.Value, "Shared"));
    }

    /// <summary>A tab writes its caption and position back, and a one-way binding would drop both silently.</summary>
    [Fact]
    public async Task TabsViewShouldBindItsWritableValuesTwoWay()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-tabs-view", "tab-1");

        AssertTwoWay(resolution, TabItemComponent.RenamedTitleProperty);
        AssertTwoWay(resolution, TabItemComponent.OrderProperty);
    }

    private static void AssertTwoWay(RuntimeResolution resolution, UIProperty property)
    {
        CompiledUIBinding binding = Assert.Single(
            resolution.CompiledView.Bindings.All,
            candidate => candidate.Kind == CompiledUIBindingKind.ComponentProperty && candidate.Address.Property == property
        );

        Assert.Equal(UIBindingMode.TwoWay, binding.Mode);
    }
}
