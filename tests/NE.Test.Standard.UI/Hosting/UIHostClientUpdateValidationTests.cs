using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostClientUpdateValidationTests
{
    [Fact]
    public async Task ProcessChangeSetAsyncShouldApplyValidTwoWayInputUpdate()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIBinding inputBinding = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            ChangeSet(inputBinding.Address, [], "FromClient"),
            TestContext.Current.CancellationToken
        );

        Assert.Equal("FromClient", controller.Title);
        Assert.True(changes.IsEmpty);
        Assert.Empty(testHost.Updates.Changes);
        Assert.Empty(testHost.Updates.CommandResults);
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldHandleWriteToOneWayBinding()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIBinding titleBinding = GetOneWayTitleBinding(resolution.CompiledView);

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            ChangeSet(titleBinding.Address, [], "InvalidWrite"),
            TestContext.Current.CancellationToken
        );

        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessChangeSetFromUI", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        Assert.True(changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldHandleMissingBindingAddress()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            ChangeSet(new UIPropertyAddress(new UIComponentId(999_999), "Value"), [], "InvalidWrite"),
            TestContext.Current.CancellationToken
        );

        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessChangeSetFromUI", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        Assert.True(changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldHandleInvalidDynamicParameterCount()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIBinding itemTitleBinding = GetItemTemplateTitleBinding(resolution.CompiledView);

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            ChangeSet(itemTitleBinding.Address, [], "InvalidWrite"),
            TestContext.Current.CancellationToken
        );

        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessChangeSetFromUI", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        Assert.True(changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldFallbackToEmptyChangesWhenRuntimeExceptionHandlerThrows()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIBinding titleBinding = GetOneWayTitleBinding(resolution.CompiledView);

        controller.ThrowFromRuntimeExceptionHandler = true;

        ServerChangeSet changes = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            ChangeSet(titleBinding.Address, [], "InvalidWrite"),
            TestContext.Current.CancellationToken
        );

        Assert.True(changes.IsEmpty);
        Assert.Empty(testHost.Updates.Changes);

        // The writer is still told: the default failure notification, as a failed command shows it.
        (_, UICommandExecutionResult pushed) = Assert.Single(testHost.Updates.CommandResults);
        _ = Assert.IsType<ShowNotificationEffect>(Assert.Single(pushed.Command.Effects));
    }

    private static ClientChangeSet ChangeSet(UIPropertyAddress address, object?[] dynamicParameters, object? value)
        => new()
        {
            Updates =
            [
                new ClientValueUIUpdate
                {
                    Address = new UIPropertyAddress(address.Component.Id, address.Property, dynamicParameters),
                    Value = value
                }
            ]
        };

    private static CompiledUIBinding GetOneWayTitleBinding(CompiledView view)
    {
        CompiledUIBinding[] bindings =
        [
            .. view.Bindings.All.Where(binding =>
            {
                if (binding.Kind != CompiledUIBindingKind.ComponentProperty)
                    return false;

                if (binding.Address.Property != TextComponent.TitleProperty)
                    return false;

                if (binding.Mode != UIBindingMode.OneWay)
                    return false;

                if (binding.DynamicParameterComponentIds.Length != 0)
                    return false;

                CompiledUIBindingSource source = view.Sources.GetRequired(binding.SourceId);

                if (source.Kind != CompiledUIBindingSourceKind.Controller)
                    return false;

                CompiledUIBindingTemplate template = view.Templates.GetRequired(binding.TemplateId);

                return template.Template == nameof(UIHostRuntimeScenarioController.Title);
            })
        ];

        return Assert.Single(bindings);
    }

    private static CompiledUIBinding GetItemTemplateTitleBinding(CompiledView view)
    {
        CompiledUIBinding[] bindings =
        [
            .. view.Bindings.All.Where(binding =>
                binding.Kind == CompiledUIBindingKind.ComponentProperty &&
                binding.Address.Property == TextComponent.TitleProperty &&
                binding.DynamicParameterComponentIds.Length == 1 &&
                // The row's own title, not the list's group header, whose optional binding is a Title as well.
                !binding.Optional)
        ];

        return Assert.Single(bindings);
    }
}
